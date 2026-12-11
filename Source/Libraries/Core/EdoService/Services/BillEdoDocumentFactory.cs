using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Controllers;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Domain.Orders;
using Vodovoz.Domain.Orders.OrdersWithoutShipment;

namespace EdoService.Library.Services
{
	/// <summary>
	/// Формирует ЭДО документ счета (<see cref="BillEdoDocument"/>) по заявке
	/// Заменяет снимок счета, который раньше хранился в заявке
	/// </summary>
	public interface IBillEdoDocumentFactory
	{
		/// <summary>
		/// Формирует данные счета без PDF
		/// Используется для сравнения при переотправке
		/// </summary>
		BillEdoDocument CreateMetadata(IUnitOfWork uow, InformalEdoRequest request);

		/// <summary>
		/// Формирует ЭДО документ счета и сохраняет PDF в файловое хранилище
		/// </summary>
		Task<BillEdoDocument> CreateAsync(
			IUnitOfWork uow,
			InformalEdoRequest request,
			byte[] pdf,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Проверяет, изменились ли отправляемые данные счета
		/// </summary>
		bool HasChanges(BillEdoDocument saved, BillEdoDocument current);
	}

	/// <inheritdoc />
	public class BillEdoDocumentFactory : IBillEdoDocumentFactory
	{
		private readonly ICounterpartyEdoAccountEntityController _edoAccountController;
		private readonly IBillEdoDocumentFileStorageService _fileStorageService;

		public BillEdoDocumentFactory(
			ICounterpartyEdoAccountEntityController edoAccountController,
			IBillEdoDocumentFileStorageService fileStorageService)
		{
			_edoAccountController = edoAccountController ?? throw new ArgumentNullException(nameof(edoAccountController));
			_fileStorageService = fileStorageService ?? throw new ArgumentNullException(nameof(fileStorageService));
		}

		public BillEdoDocument CreateMetadata(IUnitOfWork uow, InformalEdoRequest request)
		{
			if(uow == null)
			{
				throw new ArgumentNullException(nameof(uow));
			}
			if(request?.SourceDocumentId == null || request.SourceDocumentId <= 0)
			{
				throw new InvalidOperationException($"У заявки счета №{request?.Id} не указан исходный документ");
			}

			var sourceDocumentId = request.SourceDocumentId.Value;

			var billDocument = new BillEdoDocument
			{
				CreationTime = DateTime.Now,
				SourceDocumentId = sourceDocumentId,
				OrderId = request.Order?.Id,
				BillNumber = sourceDocumentId.ToString()
			};

			switch(request)
			{
				case BillWithoutShipmentForDebtEdoRequest _:
					FillFromWithoutShipment(
						billDocument,
						sourceDocumentId,
						uow.GetById<OrderWithoutShipmentForDebt>(sourceDocumentId),
						bill => bill.DebtSum,
						bill => bill.CreateDate);
					break;
				case BillWithoutShipmentForAdvancePaymentEdoRequest _:
					FillFromWithoutShipment(
						billDocument,
						sourceDocumentId,
						uow.GetById<OrderWithoutShipmentForAdvancePayment>(sourceDocumentId),
						bill => bill.OrderWithoutDeliveryForAdvancePaymentItems.Sum(x => x.Sum),
						bill => bill.CreateDate);
					break;
				case BillWithoutShipmentForPaymentEdoRequest _:
					FillFromWithoutShipment(
						billDocument,
						sourceDocumentId,
						uow.GetById<OrderWithoutShipmentForPayment>(sourceDocumentId),
						bill => bill.OrderWithoutDeliveryForPaymentItems.Sum(x => x.Order.OrderSum),
						bill => bill.CreateDate);
					break;
				default:
					FillFromOrder(uow, billDocument, request);
					break;
			}

			return billDocument;
		}

		public async Task<BillEdoDocument> CreateAsync(
			IUnitOfWork uow,
			InformalEdoRequest request,
			byte[] pdf,
			CancellationToken cancellationToken = default)
		{
			if(pdf == null || pdf.Length == 0)
			{
				throw new ArgumentException("PDF счета пустой", nameof(pdf));
			}

			var billDocument = CreateMetadata(uow, request);
			billDocument.FileId = Guid.NewGuid();

			await _fileStorageService.SaveAsync(billDocument.FileId, pdf, cancellationToken);

			return billDocument;
		}

		public bool HasChanges(BillEdoDocument saved, BillEdoDocument current)
		{
			if(saved == null || current == null)
			{
				return true;
			}

			return saved.BillNumber != current.BillNumber
				|| saved.DocumentDate != current.DocumentDate
				|| saved.Sum != current.Sum
				|| saved.OrganizationInn != current.OrganizationInn
				|| saved.OrganizationKpp != current.OrganizationKpp
				|| saved.OrganizationFullName != current.OrganizationFullName
				|| saved.OrganizationTaxcomEdoAccountId != current.OrganizationTaxcomEdoAccountId
				|| saved.CounterpartyInn != current.CounterpartyInn
				|| saved.CounterpartyKpp != current.CounterpartyKpp
				|| saved.CounterpartyFullName != current.CounterpartyFullName
				|| saved.CounterpartyTaxcomEdoAccountId != current.CounterpartyTaxcomEdoAccountId;
		}

		private void FillFromOrder(IUnitOfWork uow, BillEdoDocument billDocument, InformalEdoRequest request)
		{
			if(request.Order == null)
			{
				throw new InvalidOperationException($"У заявки счета №{request.Id} не указан заказ");
			}

			var order = uow.GetById<Order>(request.Order.Id);
			if(order == null)
			{
				throw new InvalidOperationException($"Заказ №{request.Order.Id} не найден");
			}

			var document = order.OrderDocuments.FirstOrDefault(x => x.Id == billDocument.SourceDocumentId);
			if(document == null)
			{
				throw new InvalidOperationException(
					$"В заказе №{order.Id} не найден документ №{billDocument.SourceDocumentId}");
			}

			var number = order.DeliveryDate >= new DateTime(2026, 1, 1)
				? document.DocumentOrganizationCounter?.DocumentNumber ?? order.Id.ToString()
				: order.Id.ToString();

			billDocument.OrderId = order.Id;
			billDocument.BillNumber = number;
			billDocument.DocumentDate = document.DocumentDate ?? order.DeliveryDate ?? DateTime.Now;
			billDocument.Sum = order.OrderSum;
			billDocument.FileName = $"Счёт №{number} от {billDocument.DocumentDate:dd.MM.yyyy}.pdf";

			FillParticipants(billDocument, order.Client, order.Contract.Organization);
		}

		private void FillFromWithoutShipment<TBill>(
			BillEdoDocument billDocument,
			int billId,
			TBill bill,
			Func<TBill, decimal> sumSelector,
			Func<TBill, DateTime?> dateSelector)
			where TBill : OrderWithoutShipmentBase
		{
			if(bill == null)
			{
				throw new InvalidOperationException($"Счет без отгрузки №{billDocument.SourceDocumentId} не найден");
			}

			billDocument.OrderId = null;
			billDocument.BillNumber = $"Ф-{billId}";
			billDocument.DocumentDate = dateSelector(bill) ?? DateTime.Now;
			billDocument.Sum = sumSelector(bill);
			billDocument.FileName = $"Счёт №{billDocument.BillNumber} от {billDocument.DocumentDate:dd.MM.yyyy}.pdf";

			FillParticipants(billDocument, bill.Client, bill.Organization);
		}

		private void FillParticipants(
			BillEdoDocument billDocument,
			Vodovoz.Domain.Client.Counterparty counterparty,
			Vodovoz.Domain.Organizations.Organization organization)
		{
			if(organization == null)
			{
				throw new InvalidOperationException("У счета не указана организация");
			}

			var organizationEdoAccountId = organization.TaxcomEdoSettings?.EdoAccount;
			if(string.IsNullOrWhiteSpace(organizationEdoAccountId))
			{
				throw new InvalidOperationException(
					$"У организации счета №{organization.Id} отсутствует кабинет Такском");
			}

			var counterpartyAccount = _edoAccountController
				.GetDefaultCounterpartyEdoAccountByOrganizationId(counterparty, organization.Id);

			if(counterpartyAccount == null
				|| counterpartyAccount.ConsentForEdoStatus != Vodovoz.Core.Domain.Clients.ConsentForEdoStatus.Agree
				|| string.IsNullOrWhiteSpace(counterpartyAccount.PersonalAccountIdInEdo))
			{
				throw new InvalidOperationException(
					"У клиента отсутствует согласие на ЭДО или номер кабинета по организации счета");
			}

			billDocument.OrganizationInn = organization.INN;
			billDocument.OrganizationKpp = organization.KPP;
			billDocument.OrganizationFullName = organization.FullName;
			billDocument.OrganizationTaxcomEdoAccountId = organizationEdoAccountId;

			billDocument.CounterpartyInn = counterparty?.INN;
			billDocument.CounterpartyKpp = counterparty?.KPP;
			billDocument.CounterpartyFullName = counterparty?.FullName;
			billDocument.CounterpartyTaxcomEdoAccountId = counterpartyAccount.PersonalAccountIdInEdo;
		}
	}
}
