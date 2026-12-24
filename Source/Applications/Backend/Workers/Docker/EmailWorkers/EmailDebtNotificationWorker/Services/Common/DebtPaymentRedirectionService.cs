using BitrixApi.Library.Services;
using DateTimeHelpers;
using Mailjet.Api.Abstractions;
using QS.DomainModel.UoW;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Vodovoz.Core.Data.Repositories.Document;
using Vodovoz.Domain.Client;
using Vodovoz.Domain.Orders;
using Vodovoz.Domain.Organizations;
using Vodovoz.EntityRepositories.Orders;
using Vodovoz.EntityRepositories.Organizations;
using Vodovoz.Settings.Organizations;

namespace EmailDebtNotificationWorker.Services.Common
{
	/// <summary>
	/// Оплата задолженности перед Веселым Водовозом в пользу Аква Лайн
	/// </summary>
	public class DebtPaymentRedirectionService
	{
		private const int _documentsPerLine = 20;

		private static readonly CultureInfo _culture = CultureInfo.GetCultureInfo("ru-RU");

		private readonly IOrganizationSettings _organizationSettings;
		private readonly IOrganizationRepository _organizationRepository;
		private readonly IOrderRepository _orderRepository;
		private readonly IDocumentOrganizationCounterRepository _documentOrganizationCounterRepository;
		private readonly IEmailAttachmentsCreateService _emailAttachmentsCreateService;

		/// <summary>
		/// Создание сервиса
		/// </summary>
		/// <param name="organizationSettings">Настройки организаций</param>
		/// <param name="organizationRepository">Репозиторий организаций</param>
		/// <param name="orderRepository">Репозиторий заказов</param>
		/// <param name="documentOrganizationCounterRepository">Репозиторий номеров документов</param>
		/// <param name="emailAttachmentsCreateService">Сервис создания вложений</param>
		public DebtPaymentRedirectionService(
			IOrganizationSettings organizationSettings,
			IOrganizationRepository organizationRepository,
			IOrderRepository orderRepository,
			IDocumentOrganizationCounterRepository documentOrganizationCounterRepository,
			IEmailAttachmentsCreateService emailAttachmentsCreateService)
		{
			_organizationSettings = organizationSettings ?? throw new ArgumentNullException(nameof(organizationSettings));
			_organizationRepository = organizationRepository ?? throw new ArgumentNullException(nameof(organizationRepository));
			_orderRepository = orderRepository ?? throw new ArgumentNullException(nameof(orderRepository));
			_documentOrganizationCounterRepository = documentOrganizationCounterRepository
				?? throw new ArgumentNullException(nameof(documentOrganizationCounterRepository));
			_emailAttachmentsCreateService = emailAttachmentsCreateService
				?? throw new ArgumentNullException(nameof(emailAttachmentsCreateService));
		}

		/// <summary>
		/// Наступила ли дата включения Аква Лайн в рассылки
		/// </summary>
		/// <returns>true - дата наступила</returns>
		public bool IsAquaLineActive() => DateTime.UtcNow.ToMoscowDateTime() >= _organizationSettings.AquaLineStartDate;

		/// <summary>
		/// Нужно ли просить клиента оплатить задолженность в пользу Аква Лайн
		/// </summary>
		/// <param name="debtOrganizationId">Id организации, перед которой задолженность</param>
		/// <returns>true - оплата в пользу Аква Лайн</returns>
		public bool IsPaymentRedirected(int debtOrganizationId) =>
			IsAquaLineActive() && debtOrganizationId == _organizationSettings.VodovozOrganizationId;

		/// <summary>
		/// Получить Аква Лайн
		/// </summary>
		/// <param name="uow">UnitOfWork</param>
		/// <returns>Организация</returns>
		public Organization GetAquaLine(IUnitOfWork uow) => GetOrganization(uow, _organizationSettings.AquaLineOrganizationId);

		/// <summary>
		/// Создать вложение с уведомлением о перечислении денежных средств
		/// </summary>
		/// <param name="uow">UnitOfWork</param>
		/// <param name="client">Клиент</param>
		/// <param name="orderIds">Id заказов с задолженностью</param>
		/// <param name="debtSum">Сумма задолженности</param>
		/// <param name="useSpecialContract">Указывать ли особый договор клиента, если он заполнен</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Вложения с файлами</returns>
		public async Task<IEnumerable<EmailAttachment>> CreateNoticeAttachmentsAsync(
			IUnitOfWork uow,
			Counterparty client,
			IEnumerable<int> orderIds,
			decimal debtSum,
			bool useSpecialContract,
			CancellationToken cancellationToken)
		{
			var ids = orderIds.ToArray();
			var orders = _orderRepository.GetOrders(uow, ids);
			var documentNumbers = await _documentOrganizationCounterRepository.GetDocumentNumbersByOrderIds(uow, ids, cancellationToken);

			var organization = GetOrganization(uow, _organizationSettings.VodovozOrganizationId);
			var organizationVersion = organization.ActiveOrganizationVersion
				?? throw new InvalidOperationException($"У организации {organization.Id} нет действующей версии");

			var aquaLine = GetAquaLine(uow);
			var payeeAccount = aquaLine.DefaultAccount
				?? throw new InvalidOperationException($"У организации {aquaLine.Id} нет основного расчётного счёта");

			return _emailAttachmentsCreateService.CreateDebtTransferNoticeAttachments(
				organization.Id,
				organizationVersion.Id,
				client.Id,
				payeeAccount.Id,
				DateTime.UtcNow.ToMoscowDateTime(),
				GetDebtLines(client, orders, documentNumbers, debtSum, useSpecialContract));
		}

		private Organization GetOrganization(IUnitOfWork uow, int organizationId) =>
			_organizationRepository.GetOrganizationById(uow, organizationId)
				?? throw new InvalidOperationException($"Организация {organizationId} не найдена");

		private static IEnumerable<string> GetDebtLines(
			Counterparty client,
			IEnumerable<Order> orders,
			IReadOnlyDictionary<int, string> documentNumbers,
			decimal debtSum,
			bool useSpecialContract)
		{
			var isSpecialContract = useSpecialContract
				&& client.UseSpecialDocFields
				&& !string.IsNullOrWhiteSpace(client.SpecialContractNumber);

			var documents = new List<string>();

			var ordersByContracts = orders
				.OrderBy(x => x.DeliveryDate)
				.GroupBy(x => isSpecialContract
					? GetContractTitle(client.SpecialContractNumber, client.SpecialContractDate)
					: GetContractTitle(x.Contract.Number, x.Contract.IssueDate));

			foreach(var contractOrders in ordersByContracts)
			{
				var ordersByUpd = contractOrders.ToLookup(x => !string.IsNullOrWhiteSpace(documentNumbers.GetValueOrDefault(x.Id)));

				var contractDocuments = ordersByUpd[true]
					.Select((x, index) => $"{(index == 0 ? "УПД " : "")}№ {documentNumbers[x.Id]} от {x.DeliveryDate:dd.MM.yyyy}")
					.Concat(ordersByUpd[false].Select(x => $"заказ № {x.Id} от {x.DeliveryDate:dd.MM.yyyy}"))
					.ToList();

				contractDocuments[0] = $"по договору {contractOrders.Key}, {contractDocuments[0]}";

				documents.AddRange(contractDocuments.SkipLast(1).Select(x => $"{x},"));
				documents.Add($"{contractDocuments.Last()};");
			}

			documents[0] = $"в размере: {debtSum.ToString("N2", _culture)} рублей {documents[0]}";
			documents[^1] = $"{documents[^1].TrimEnd(';')}.";

			// Форма переносит на новую страницу только целые строки
			return documents
				.Select((document, index) => (document, index))
				.GroupBy(x => x.index / _documentsPerLine, x => x.document)
				.Select(x => string.Join(" ", x));
		}

		private static string GetContractTitle(string number, DateTime? date) =>
			date.HasValue ? $"№ {number} от {date:dd.MM.yyyy} г." : $"№ {number}";
	}
}
