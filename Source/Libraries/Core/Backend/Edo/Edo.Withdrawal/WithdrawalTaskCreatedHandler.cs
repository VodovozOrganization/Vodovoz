using Edo.Common;
using Edo.Problems;
using Edo.Problems.Custom.Sources.Withdrawal;
using Microsoft.Extensions.Logging;
using QS.DomainModel.UoW;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using TrueMark.Contracts;
using TrueMark.Contracts.Documents;
using TrueMarkApi.Client;
using Vodovoz.Core.Domain.Clients;
using Vodovoz.Core.Domain.Controllers;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Core.Domain.Organizations;
using Vodovoz.Core.Domain.Repositories;
using Vodovoz.Core.Domain.TrueMark;
using Vodovoz.Core.Domain.TrueMark.TrueMarkProductCodes;
using Vodovoz.Settings.Edo;
using IEdoRepository = Vodovoz.Core.Data.Repositories.IEdoRepository;

namespace Edo.Withdrawal
{
	public class WithdrawalTaskCreatedHandler
	{
		private readonly ILogger<WithdrawalTaskCreatedHandler> _logger;
		private readonly IUnitOfWorkFactory _uowFactory;
		private readonly ITrueMarkApiClient _trueMarkApiClient;
		private readonly ICounterpartyEdoAccountEntityController _edoAccountEntityController;
		private readonly IGenericRepository<TrueMarkDocument> _trueMarkDocumentRepository;
		private readonly ITrueMarkCodesValidator _trueMarkTaskCodesValidator;
		private readonly EdoTaskItemTrueMarkStatusProviderFactory _edoTaskTrueMarkCodeCheckerFactory;
		private readonly EdoProblemRegistrar _edoProblemRegistrar;
		private readonly IEdoSettings _edoSettings;
		private readonly IEdoRepository _edoRepository;

		private EdoTaskStatus[] _availiableEdoTaskStatuses => new[]
		{
			EdoTaskStatus.New,
			EdoTaskStatus.Waiting,
			EdoTaskStatus.Problem
		};

		public WithdrawalTaskCreatedHandler(
			ILogger<WithdrawalTaskCreatedHandler> logger,
			IUnitOfWorkFactory uowFactory,
			ITrueMarkApiClient trueMarkApiClient,
			ICounterpartyEdoAccountEntityController edoAccountEntityController,
			IGenericRepository<TrueMarkDocument> trueMarkDocumentRepository,
			ITrueMarkCodesValidator trueMarkTaskCodesValidator,
			EdoTaskItemTrueMarkStatusProviderFactory edoTaskTrueMarkCodeCheckerFactory,
			EdoProblemRegistrar edoProblemRegistrar,
			IEdoSettings edoSettings,
			IEdoRepository edoRepository)
		{
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_uowFactory = uowFactory ?? throw new ArgumentNullException(nameof(uowFactory));
			_trueMarkApiClient = trueMarkApiClient ?? throw new ArgumentNullException(nameof(trueMarkApiClient));
			_edoAccountEntityController = edoAccountEntityController ?? throw new ArgumentNullException(nameof(edoAccountEntityController));
			_trueMarkDocumentRepository = trueMarkDocumentRepository ?? throw new ArgumentNullException(nameof(trueMarkDocumentRepository));
			_trueMarkTaskCodesValidator = trueMarkTaskCodesValidator ?? throw new ArgumentNullException(nameof(trueMarkTaskCodesValidator));
			_edoTaskTrueMarkCodeCheckerFactory = edoTaskTrueMarkCodeCheckerFactory ?? throw new ArgumentNullException(nameof(edoTaskTrueMarkCodeCheckerFactory));
			_edoProblemRegistrar = edoProblemRegistrar ?? throw new ArgumentNullException(nameof(edoProblemRegistrar));
			_edoSettings = edoSettings ?? throw new ArgumentNullException(nameof(edoSettings));
			_edoRepository = edoRepository ?? throw new ArgumentNullException(nameof(edoRepository));
		}

		public async Task HandleWithdrawal(int withdrawalEdoTaskId, CancellationToken cancellationToken)
		{
			using(var uow = _uowFactory.CreateWithoutRoot(nameof(WithdrawalTaskCreatedHandler)))
			{
				var withdrawalEdoTask = await uow.Session.GetAsync<WithdrawalEdoTask>(withdrawalEdoTaskId, cancellationToken);

				if(withdrawalEdoTask is null)
				{
					throw new InvalidOperationException(
						$"Задача вывода из оборота с Id {withdrawalEdoTaskId} не найдена. Вывод из оборота невозможен");
				}

				var withdrawalEdoRequest = withdrawalEdoTask.FormalEdoRequest as WithdrawalEdoRequest;
				var order = withdrawalEdoRequest?.Order;

				if(order == null)
				{
					throw new InvalidOperationException(
						$"Для задачи вывода из оборота с Id {withdrawalEdoTaskId} не найден заказ. Вывод из оборота невозможен");
				}

				var client = order.Client;

				if(!_availiableEdoTaskStatuses.Contains(withdrawalEdoTask.Status))
				{
					_logger.LogInformation(
						"Задача вывода из оборота с Id {WithdrawalEdoTaskId} имеет статус {EdoTaskStatus}, который не позволяет обработать задачу. " +
						"Статус задачи должен быть одним из следующих: {AvailableStatuses}",
						withdrawalEdoTask.Id,
						withdrawalEdoTask.Status,
						string.Join(", ", _availiableEdoTaskStatuses));
					return;
				}

				if(client.PersonType != PersonType.legal)
				{
					await _edoProblemRegistrar.RegisterCustomProblem<WithdrawalCanBeCreatedOnlyForLegalPersons>(
						withdrawalEdoTask.Id,
						Enumerable.Empty<EdoTaskItem>(),
						cancellationToken);
					return;
				}

				if(order.PaymentType != Vodovoz.Domain.Client.PaymentType.Cashless)
				{
					await _edoProblemRegistrar.RegisterCustomProblem<WithdrawalCanBeCreatedOnlyForCashlessOrders>(
						withdrawalEdoTask.Id,
						Enumerable.Empty<EdoTaskItem>(),
						cancellationToken);
					return;
				}

				if(client.ReasonForLeaving != ReasonForLeaving.ForOwnNeeds)
				{
					await _edoProblemRegistrar.RegisterCustomProblem<WithdrawalCanBeCreatedOnlyForOwnNeedsOrders>(
						withdrawalEdoTask.Id,
						Enumerable.Empty<EdoTaskItem>(),
						cancellationToken);
					return;
				}

				var orderOrganizationId = order.Contract.Organization.Id;
				var orderOrganizationInn = order.Contract.Organization.INN;

				var edoAccount =
					_edoAccountEntityController.GetDefaultCounterpartyEdoAccountByOrganizationId(client, orderOrganizationId);

				var isOrderEdoDocumentValid =
					await IsOrderEdoDocumentValid(uow, withdrawalEdoTask, withdrawalEdoRequest, order, cancellationToken);

				if(!isOrderEdoDocumentValid)
				{
					return;
				}

				var existingDocumentsResult = await _trueMarkDocumentRepository.GetAsync(
					uow,
					x => x.Order.Id == order.Id && x.Type == TrueMarkDocument.TrueMarkDocumentType.Withdrawal,
					cancellationToken: cancellationToken);
				var existingDocs = existingDocumentsResult.Value.ToList();

				var groupedItems = withdrawalEdoTask.Items
					// Тип группы определяем по ResultCode, а при его отсутствии — по SourceCode
					// (аналогично логике TrueMarkTaskCodesValidator.ValidateAsync).
					.GroupBy(x => (x.ProductCode?.ResultCode ?? x.ProductCode?.SourceCode)?.ProductGroup
						?? throw new InvalidOperationException(
							$"Не удалось определить товарную группу для позиции задачи вывода {withdrawalEdoTask.Id}: отсутствует код ЧЗ (ResultCode/SourceCode)."))
					.OrderBy(g => g.Key)
					.ToList();

				var groupsToSend = new List<IGrouping<TrueMarkProductGroup, EdoTaskItem>>();

				foreach(var group in groupedItems)
				{
					var existingDocForGroup = existingDocs.FirstOrDefault(d => d.ProductGroup == group.Key);
					if(existingDocForGroup != null)
					{
						if(existingDocForGroup.WithdrawalEdoTask?.Id != withdrawalEdoTask.Id)
						{
							await _edoProblemRegistrar.RegisterCustomProblem<WithdrawalDocumentForOrderExists>(
								withdrawalEdoTask.Id,
								Enumerable.Empty<EdoTaskItem>(),
								cancellationToken);
							return;
						}

						_logger.LogInformation(
							"Для задачи {TaskId} и товарной группы {ProductGroup} документ вывода уже создан (Id {DocId}). Пропускаем отправку этой группы.",
							withdrawalEdoTask.Id, group.Key, existingDocForGroup.Id);
						continue;
					}

					groupsToSend.Add(group);
				}

				try
				{
					var trueMarkCodesChecker =
						_edoTaskTrueMarkCodeCheckerFactory.Create(withdrawalEdoTask);
					var codesValidationResult =
						await _trueMarkTaskCodesValidator.ValidateAsync(withdrawalEdoTask, trueMarkCodesChecker, cancellationToken);

					if(!codesValidationResult.IsAllValid || !codesValidationResult.ReadyToSell)
					{
						var invalidTaskItems =
							codesValidationResult.CodeResults
							.Where(x => !x.IsValid)
							.Select(x => x.EdoTaskItem);

						await _edoProblemRegistrar.RegisterCustomProblem<WithdrawalTaskHasInvalidCodes>(
							withdrawalEdoTask.Id,
							invalidTaskItems,
							cancellationToken);

						return;
					}

					foreach(var group in groupsToSend)
					{
						await CreateAndSaveTrueMarkDocument(uow, withdrawalEdoTask, order, orderOrganizationInn, group.Key, group, cancellationToken);
					}

					await SetCompletedWithdrawalEdoTaskStatus(uow, withdrawalEdoTask, cancellationToken);

					await uow.CommitAsync(cancellationToken);
				}
				catch(Exception ex)
				{
					var isProblemRegistered = await _edoProblemRegistrar.TryRegisterExceptionProblem(withdrawalEdoTask, ex, cancellationToken);

					if(!isProblemRegistered)
					{
						throw;
					}
				}
			}
		}

		private async Task<bool> IsOrderEdoDocumentValid(
			IUnitOfWork uow,
			WithdrawalEdoTask withdrawalEdoTask,
			WithdrawalEdoRequest withdrawalEdoRequest,
			OrderEntity order,
			CancellationToken cancellationToken)
		{
			var documents = _edoRepository.GetOrderEdoDocumentsByOrderId(uow, order.Id);

			var orderEdoDocument =
				documents
				.Where(x => x.DocumentTaskId == withdrawalEdoRequest.BaseDocumentEdoTask.Id)
				.FirstOrDefault();

			if(orderEdoDocument == null)
			{
				_logger.LogError(
					"Документ ЭДО для заказа {OrderId} и задачи ЭДО {BaseDocumentEdoTaskId} не найден. Вывод из оборота невозможен",
					order.Id,
					withdrawalEdoRequest.BaseDocumentEdoTask.Id);

				await _edoProblemRegistrar.RegisterCustomProblem<WithdrawalOrderEdoDocumentNotFound>(
					withdrawalEdoTask.Id,
					Enumerable.Empty<EdoTaskItem>(),
					cancellationToken);

				return false;
			}

			var isTimeoutExpired = IsTimeoutExpired(orderEdoDocument);

			if(!isTimeoutExpired)
			{
				_logger.LogError(
					"Документ ЭДО {OrderEdoDocumentId} не превысил таймаут в {Days} дней, который требуется для вывода кодов из оборота. ",
					orderEdoDocument.Id,
					_edoSettings.WithdrawalDocflowTimeoutDays);

				await _edoProblemRegistrar.RegisterCustomProblem<WithdrawalTimeoutIsNotExpired>(
					withdrawalEdoTask.Id,
					Enumerable.Empty<EdoTaskItem>(),
					cancellationToken);

				return false;
			}

			if(!IsDocumentHasValidStatus(orderEdoDocument))
			{
				_logger.LogError(
					"Документ ЭДО {OrderEdoDocumentId} имеет статус {DocumentStatus}, который не позволяет вывести коды из оборота. " +
					"Требуемый статус: {RequiredStatus}",
					orderEdoDocument.Id,
					orderEdoDocument.Status,
					EdoDocumentStatus.InProgress);

				await _edoProblemRegistrar.RegisterCustomProblem<WithdrawalOrderEdoDocumentHasInvalidStatus>(
					withdrawalEdoTask.Id,
					Enumerable.Empty<EdoTaskItem>(),
					cancellationToken);

				return false;
			}

			return true;
		}

		private bool IsTimeoutExpired(OrderEdoDocument orderEdoDocument)
		{
			if(orderEdoDocument.CreationTime == null)
			{
				_logger.LogWarning(
					"Время отправки документа не найдено. Вывод из оборота невозможен");

				return false;
			}

			var daysSinceSend = (DateTime.Today - orderEdoDocument.CreationTime.Date).TotalDays;
			var timeoutDays = _edoSettings.WithdrawalDocflowTimeoutDays;

			if(daysSinceSend < timeoutDays)
			{
				_logger.LogInformation(
					"Длительность документооборота по документу ЭДО {DocumentId} не превысил таймаут в {Days} дней (прошло {DaysSinceSend} дней). " +
					"Вывод из оборота невозможен",
					orderEdoDocument.Id,
					timeoutDays,
					daysSinceSend);

				return false;
			}

			_logger.LogInformation(
				"Длительность документооборота по документу ЭДО {DocumentId} превысил таймаут в {Days} дней. Вывод из оборота разрешён",
				orderEdoDocument.Id,
				timeoutDays);

			return true;
		}

		private bool IsDocumentHasValidStatus(OrderEdoDocument orderEdoDocument) =>
			orderEdoDocument.Status is EdoDocumentStatus.InProgress 
			|| orderEdoDocument.Status is EdoDocumentStatus.Sent;

		private async Task<IEnumerable<ProductInstanceStatus>> GetCodesInstanceStatuses(
			IEnumerable<EdoTaskItem> taskItems,
			CancellationToken cancellationToken)
		{
			var codesInOrder = taskItems
				.Select(x => x.ProductCode)
				.Where(x => x.SourceCodeStatus == SourceProductCodeStatus.Accepted || x.SourceCodeStatus == SourceProductCodeStatus.Changed)
				.Select(x => x.ResultCode.IdentificationCode)
				.ToList();

			var productInstancesInfo = await _trueMarkApiClient.GetProductInstanceInfoAsync(codesInOrder, cancellationToken);

			if(productInstancesInfo?.InstanceStatuses is null)
			{
				throw new Exception(productInstancesInfo?.ErrorMessage ?? "Не удалось получить информацию о кодах в ЧЗ");
			}

			var productInstansesForDocument = productInstancesInfo.InstanceStatuses;

			if(productInstansesForDocument.Count() == 0)
			{
				throw new InvalidOperationException(
					$"При проверке кодов в ЧЗ указанные коды не найдены. " +
					$"Тип задачи: {nameof(WithdrawalEdoTask)}.");
			}

			return productInstansesForDocument;
		}

		private async Task CreateAndSaveTrueMarkDocument(
			IUnitOfWork uow,
			WithdrawalEdoTask withdrawalEdoTask,
			OrderEntity order,
			string orderOrganizationInn,
			TrueMarkProductGroup productGroup,
			IEnumerable<EdoTaskItem> groupItems,
			CancellationToken cancellationToken)
		{
			var document =
				await CreateIndividualAccountingWithdrawalDocument(order, groupItems, cancellationToken);

			var trueMarkDocumentId =
				await _trueMarkApiClient.SendIndividualAccountingWithdrawalDocument(document, orderOrganizationInn, productGroup, cancellationToken);

			var trueMarkDocument = new TrueMarkDocument
			{
				Order = await uow.Session.GetAsync<OrderEntity>(order.Id, cancellationToken),
				Guid = new Guid(trueMarkDocumentId),
				Organization = await uow.Session.GetAsync<OrganizationEntity>(order.Contract.Organization.Id, cancellationToken),
				Type = TrueMarkDocument.TrueMarkDocumentType.Withdrawal,
				WithdrawalEdoTask = await uow.Session.GetAsync<WithdrawalEdoTask>(withdrawalEdoTask.Id, cancellationToken),
				ProductGroup = productGroup
			};

			await uow.SaveAsync(trueMarkDocument, cancellationToken: cancellationToken);
		}

		private async Task<string> CreateIndividualAccountingWithdrawalDocument(
			OrderEntity order,
			IEnumerable<EdoTaskItem> groupItems,
			CancellationToken cancellationToken)
		{
			var productInstansesForDocument =
				await GetCodesInstanceStatuses(groupItems, cancellationToken);

			return CreateIndividualAccountingWithdrawalDocument(order, productInstansesForDocument);
		}

		private string CreateIndividualAccountingWithdrawalDocument(OrderEntity order, IEnumerable<ProductInstanceStatus> codes)
		{
			var products = CreateProductIndividualAccountingDtos(order, codes).ToList();

			if(!products.Any())
			{
				throw new InvalidOperationException($"Не удалось сформировать товары для вывода из оборота для заказа {order.Id}");
			}

			var fiasId = order.Contract.Organization.ActiveOrganizationVersion?.FiasId;

			var productDocument = new ProductDocumentIndividualAccountingDto
			{
				Inn = order.Contract.Organization.INN,
				Kpp = order.Contract.Organization.KPP,
				FiasId = fiasId?.ToString(),
				BuyerInn = order.Client.INN,
				Action = "OWN_USE",
				ActionDate = order.DeliveryDate.Value,
				DocumentType = "OTHER",
				DocumentNumber = order.Id.ToString(),
				DocumentDate = order.DeliveryDate.Value,
				PrimaryDocumentCustomName = "UTD",
				Products = products
			};

			var serializedProductDocument = JsonSerializer.Serialize(productDocument);

			return serializedProductDocument;
		}

		private IEnumerable<ProductIndividualAccountingDto> CreateProductIndividualAccountingDtos(OrderEntity order, IEnumerable<ProductInstanceStatus> codes)
		{
			var products = new List<ProductIndividualAccountingDto>();

			var gtinsCodes = codes
				.GroupBy(c => c.Gtin)
				.ToDictionary(x => x.Key, x => x.ToArray());

			var nomenclaturesOrderItems = order.OrderItems
				.GroupBy(x => x.Nomenclature)
				.ToDictionary(x => x.Key, x => x.ToArray());

			foreach(var nomenclatureOrderItems in nomenclaturesOrderItems)
			{
				var nomenclature = nomenclatureOrderItems.Key;
				var orderItems = nomenclatureOrderItems.Value;

				if(!nomenclature.IsAccountableInTrueMark)
				{
					continue;
				}

				var productsCount = (int)orderItems.Sum(oi => oi.ActualCount ?? oi.Count);

				var productsTotalCost = nomenclatureOrderItems.Value
					.Sum(oi => oi.Price * (oi.ActualCount ?? oi.Count) - oi.DiscountMoney);

				var productsCostPerItem = productsTotalCost / productsCount;

				var nomenclatureGtins = nomenclature.Gtins.Select(x => x.GtinNumber).ToArray();

				var nomenclatureCodes = gtinsCodes
					.Where(x => nomenclatureGtins.Contains(x.Key))
					.SelectMany(x => x.Value)
					.Take(productsCount)
					.ToList();

				if(!nomenclatureCodes.Any())
				{
					continue;
				}

				decimal addedCodesTotalCostSum = 0;

				foreach(var code in nomenclatureCodes)
				{
					var productCost = productsCostPerItem;

					if(addedCodesTotalCostSum + productCost > productsTotalCost)
					{
						productCost = productsTotalCost - addedCodesTotalCostSum;
					}

					if(productCost <= 0)
					{
						throw new InvalidOperationException(
							$"Стоимость товара {nomenclature.Name} с кодом {code.IdentificationCode} не может быть меньше или равна нулю.");
					}

					addedCodesTotalCostSum += productCost;

					products.Add(new ProductIndividualAccountingDto
					{
						TrueMarkCode = code.IdentificationCode,
						ProductCost = productCost
					});
				}
			}

			return products;
		}

		private static async Task SetCompletedWithdrawalEdoTaskStatus(
			IUnitOfWork uow,
			WithdrawalEdoTask withdrawalEdoTask,
			CancellationToken cancellationToken)
		{
			withdrawalEdoTask.Problems?.Clear();
			withdrawalEdoTask.Status = EdoTaskStatus.Completed;
			withdrawalEdoTask.EndTime = DateTime.Now;
			await uow.SaveAsync(withdrawalEdoTask, cancellationToken: cancellationToken);
		}
	}
}
