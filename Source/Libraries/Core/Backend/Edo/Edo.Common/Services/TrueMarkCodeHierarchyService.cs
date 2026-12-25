using Edo.Common.Aggregation;
using Microsoft.Extensions.Logging;
using QS.DomainModel.UoW;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TrueMark.Contracts;
using TrueMarkApi.Client;
using Vodovoz.Core.Data.Repositories;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.Edo.Upd;
using Vodovoz.Core.Domain.Repositories;
using Vodovoz.Core.Domain.TrueMark;
using Vodovoz.Core.Domain.TrueMark.TrueMarkProductCodes;

namespace Edo.Common.Services
{
	public class TrueMarkCodeHierarchyService : ITrueMarkCodeHierarchyService
	{
		private readonly ILogger<TrueMarkCodeHierarchyService> _logger;
		private readonly IGenericRepository<TrueMarkGroupCode> _trueMarkGroupCodeRepository;
		private readonly IGenericRepository<TrueMarkTransportCode> _trueMarkTransportCodeRepository;
		private readonly IGenericRepository<EdoUpdInventPositionCode> _edoUpdInventPositionCodeRepository;
		private readonly IGenericRepository<UpdProductCode> _edoUpdDocumentCodeRepository; 
		private readonly IGenericRepository<FiscalInventPosition> _fiscalInventPositionRepository;
		private readonly IGenericRepository<TransferOrderTrueMarkCode> _transferOrderTrueMarkCodeRepository;
		private readonly ITrueMarkCodeRepository _trueMarkCodeRepository;
		private readonly ITrueMarkApiClient _trueMarkApiClient;
		private readonly IEdoRepository _edoRepository;

		public TrueMarkCodeHierarchyService(
			ILogger<TrueMarkCodeHierarchyService> logger,
			IUnitOfWork uow,
			IGenericRepository<TrueMarkGroupCode> trueMarkGroupCodeRepository,
			IGenericRepository<TrueMarkTransportCode> trueMarkTransportCodeRepository,
			IGenericRepository<EdoUpdInventPositionCode> edoUpdInventPositionCodeRepository,
			IGenericRepository<UpdProductCode> edoUpdDocumentCodeRepository,
			IGenericRepository<FiscalInventPosition> fiscalInventPositionRepository,
			IGenericRepository<TransferOrderTrueMarkCode> transferOrderTrueMarkCodeRepository,
			ITrueMarkCodeRepository trueMarkCodeRepository,
			ITrueMarkApiClient trueMarkApiClient,
			IEdoRepository edoRepository
			)
		{
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_trueMarkGroupCodeRepository = trueMarkGroupCodeRepository
				?? throw new ArgumentNullException(nameof(trueMarkGroupCodeRepository));
			_trueMarkTransportCodeRepository = trueMarkTransportCodeRepository
				?? throw new ArgumentNullException(nameof(trueMarkTransportCodeRepository));
			_edoUpdInventPositionCodeRepository = edoUpdInventPositionCodeRepository
				?? throw new ArgumentNullException(nameof(edoUpdInventPositionCodeRepository));
			_edoUpdDocumentCodeRepository = edoUpdDocumentCodeRepository
				?? throw new ArgumentNullException(nameof(edoUpdDocumentCodeRepository));
			_fiscalInventPositionRepository = fiscalInventPositionRepository
				?? throw new ArgumentNullException(nameof(fiscalInventPositionRepository));
			_transferOrderTrueMarkCodeRepository = transferOrderTrueMarkCodeRepository
				?? throw new ArgumentNullException(nameof(transferOrderTrueMarkCodeRepository));
			_trueMarkCodeRepository = trueMarkCodeRepository
				?? throw new ArgumentNullException(nameof(trueMarkCodeRepository));
			_trueMarkApiClient = trueMarkApiClient ?? throw new ArgumentNullException(nameof(trueMarkApiClient));
			_edoRepository = edoRepository ?? throw new ArgumentNullException(nameof(edoRepository));
		}

		/// <inheritdoc/>
		public async Task DeleteDocumentAggregateCodesAsync(
			IUnitOfWork unitOfWork,
			int edoTaskId,
			IEnumerable<TrueMarkGroupCode> documentGroupCodes,
			IEnumerable<TrueMarkIdentificationCode> documentIndividualCodes,
			CancellationToken cancellationToken)
		{
			var individualCodes = documentIndividualCodes
				.Where(x => x != null)
				.Distinct()
				.ToArray();

			var groupCodesToDelete = GetGroupCodesToDelete(unitOfWork, documentGroupCodes, individualCodes);
			var transportCodesToDelete = GetTransportCodesToDelete(unitOfWork, groupCodesToDelete, individualCodes);

			await ClearEdoDocumentGroupCodeReferencesAsync(
				unitOfWork,
				groupCodesToDelete.Select(x => x.Id).ToArray(),
				cancellationToken);

			var deletedGroupCodeIds = new HashSet<int>(groupCodesToDelete.Select(x => x.Id));

			foreach(var groupCode in groupCodesToDelete)
			{
				await ReleaseInnerCodesAsync(unitOfWork, groupCode, cancellationToken);
			}

			foreach(var transportCode in transportCodesToDelete)
			{
				await ReleaseInnerCodesAsync(unitOfWork, edoTaskId, transportCode, deletedGroupCodeIds, cancellationToken);
			}

			foreach(var groupCode in groupCodesToDelete)
			{
				await unitOfWork.DeleteAsync(groupCode, cancellationToken);

				_logger.LogInformation(
					"Упаковка {AggregateCode} удалена при обработке задачи {EdoTaskId}",
					groupCode.IdentificationCode,
					edoTaskId);
			}

			foreach(var transportCode in transportCodesToDelete)
			{
				await unitOfWork.DeleteAsync(transportCode, cancellationToken);

				_logger.LogInformation(
					"Паллета {AggregateCode} удалена при обработке задачи {EdoTaskId}",
					transportCode.RawCode,
					edoTaskId);
			}
		}

		/// <inheritdoc/>
		public Task DeleteParentAggregateCodesAsync(
			IUnitOfWork unitOfWork,
			int edoTaskId,
			IEnumerable<TrueMarkIdentificationCode> codes,
			CancellationToken cancellationToken)
		{
			if(codes is null)
			{
				throw new ArgumentNullException(nameof(codes));
			}

			return DeleteDocumentAggregateCodesAsync(
				unitOfWork,
				edoTaskId,
				Array.Empty<TrueMarkGroupCode>(),
				codes,
				cancellationToken);
		}

		/// <inheritdoc/>
		public Task UnlinkAggregateCodesAsync(
			IUnitOfWork unitOfWork,
			int edoTaskId,
			IEnumerable<TrueMarkIdentificationCode> codes,
			CancellationToken cancellationToken)
		{
			if(codes is null)
			{
				throw new ArgumentNullException(nameof(codes));
			}

			return UnlinkParentAggregateCodesAsync(
				unitOfWork,
				edoTaskId,
				Array.Empty<TrueMarkGroupCode>(),
				codes,
				cancellationToken);
		}

		/// <inheritdoc/>
		public async Task UnlinkParentAggregateCodesAsync(
			IUnitOfWork unitOfWork,
			int edoTaskId,
			IEnumerable<TrueMarkGroupCode> groupCodes,
			IEnumerable<TrueMarkIdentificationCode> individualCodes,
			CancellationToken cancellationToken)
		{
			if(groupCodes is null)
			{
				throw new ArgumentNullException(nameof(groupCodes));
			}

			if(individualCodes is null)
			{
				throw new ArgumentNullException(nameof(individualCodes));
			}

			var wholeGroupCodes = groupCodes
				.Where(x => x != null)
				.GroupBy(x => x.Id)
				.Select(x => x.First())
				.ToArray();

			var codes = individualCodes
				.Where(x => x != null)
				.GroupBy(x => (x.ParentGroupCodeId, x.ParentTransportCodeId))
				.Select(x => x.First())
				.ToArray();

			// Состав групповых кодов, указанных целиком, не меняется: расформировываются только их транспортные коды
			var parentGroupCodes = GetGroupCodesToDelete(unitOfWork, Array.Empty<TrueMarkGroupCode>(), codes);
			var transportCodes = GetTransportCodesToDelete(unitOfWork, wholeGroupCodes.Concat(parentGroupCodes), codes);

			var aggregateCodes = parentGroupCodes
				.Select(x => (TrueMarkAnyCode)x)
				.Concat(transportCodes.Select(x => (TrueMarkAnyCode)x))
				.ToArray();

			if(!aggregateCodes.Any())
			{
				return;
			}

			foreach(var aggregateCode in aggregateCodes)
			{
				await UnlinkInnerCodesAsync(unitOfWork, aggregateCode, aggregateCode.GetInnerCodes(), cancellationToken);
			}

			_logger.LogInformation(
				"Сняты связи агрегатных кодов задачи {EdoTaskId}: групповых {GroupCodesCount}, транспортных {TransportCodesCount}",
				edoTaskId,
				parentGroupCodes.Count,
				transportCodes.Count);
		}

		/// <summary>
		/// Упаковки, указанные в документе, и упаковки указанных поштучно бутылок, без повторов
		/// </summary>
		private IReadOnlyCollection<TrueMarkGroupCode> GetGroupCodesToDelete(
			IUnitOfWork unitOfWork,
			IEnumerable<TrueMarkGroupCode> documentGroupCodes,
			IEnumerable<TrueMarkIdentificationCode> documentIndividualCodes) =>
			documentGroupCodes
				.Concat(documentIndividualCodes
					.Where(x => x.ParentGroupCodeId.HasValue)
					.Select(x => GetGroupCode(unitOfWork, x.ParentGroupCodeId.Value)))
				.Where(x => x != null)
				.GroupBy(x => x.Id)
				.Select(x => x.First())
				.ToArray();

		/// <summary>
		/// Паллеты над удаляемыми упаковками и указанными поштучно бутылками, без повторов
		/// </summary>
		private IReadOnlyCollection<TrueMarkTransportCode> GetTransportCodesToDelete(
			IUnitOfWork unitOfWork,
			IEnumerable<TrueMarkGroupCode> groupCodesToDelete,
			IEnumerable<TrueMarkIdentificationCode> documentIndividualCodes) =>
			groupCodesToDelete
				.Select(x => x.ParentTransportCodeId)
				.Concat(documentIndividualCodes.Select(x => x.ParentTransportCodeId))
				.Where(x => x.HasValue)
				.Distinct()
				.Select(x => GetTransportCode(unitOfWork, x.Value))
				.Where(x => x != null)
				.ToArray();

		private static async Task ReleaseInnerCodesAsync(
			IUnitOfWork unitOfWork,
			TrueMarkGroupCode groupCode,
			CancellationToken cancellationToken)
		{
			foreach(var identificationCode in groupCode.InnerIdentificationCodes.ToArray())
			{
				groupCode.RemoveCode(identificationCode);
				await unitOfWork.SaveAsync(identificationCode, cancellationToken: cancellationToken);
			}
		}

		private async Task ReleaseInnerCodesAsync(
			IUnitOfWork unitOfWork,
			int edoTaskId,
			TrueMarkTransportCode transportCode,
			HashSet<int> deletedGroupCodeIds,
			CancellationToken cancellationToken)
		{
			foreach(var identificationCode in transportCode.InnerIdentificationCodes.ToArray())
			{
				transportCode.RemoveCode(identificationCode);
				await unitOfWork.SaveAsync(identificationCode, cancellationToken: cancellationToken);
			}

			foreach(var groupCode in transportCode.InnerGroupCodes.ToArray())
			{
				transportCode.RemoveCode(groupCode);

				if(deletedGroupCodeIds.Contains(groupCode.Id))
				{
					continue;
				}

				await unitOfWork.SaveAsync(groupCode, cancellationToken: cancellationToken);

				_logger.LogInformation(
					"Упаковка {AggregateCode} отвязана от удаляемой паллеты {TransportCode} при обработке задачи {EdoTaskId}",
					groupCode.IdentificationCode,
					transportCode.RawCode,
					edoTaskId);
			}
		}

		private TrueMarkGroupCode GetGroupCode(IUnitOfWork unitOfWork, int id) =>
			_trueMarkGroupCodeRepository.Get(unitOfWork, x => x.Id == id, 1).FirstOrDefault();

		private TrueMarkTransportCode GetTransportCode(IUnitOfWork unitOfWork, int id) =>
			_trueMarkTransportCodeRepository.Get(unitOfWork, x => x.Id == id, 1).FirstOrDefault();

		private async Task ClearEdoDocumentGroupCodeReferencesAsync(
			IUnitOfWork unitOfWork,
			IReadOnlyCollection<int> groupCodeIds,
			CancellationToken cancellationToken)
		{
			if(groupCodeIds.Count == 0)
			{
				return;
			}

			var updPositionCodes = _edoUpdInventPositionCodeRepository.Get(
				unitOfWork,
				x => x.GroupCode != null && groupCodeIds.Contains(x.GroupCode.Id));

			foreach(var positionCode in updPositionCodes)
			{
				positionCode.GroupCode = null;
				await unitOfWork.SaveAsync(positionCode, cancellationToken: cancellationToken);
			}

			var updCodes = _edoUpdDocumentCodeRepository.Get(
				unitOfWork,
				x => x.GroupCode != null && groupCodeIds.Contains(x.GroupCode.Id));

			foreach(var positionCode in updCodes)
			{
				positionCode.GroupCode = null;
				await unitOfWork.SaveAsync(positionCode, cancellationToken: cancellationToken);
			}

			var fiscalPositions = _fiscalInventPositionRepository.Get(
				unitOfWork,
				x => x.GroupCode != null && groupCodeIds.Contains(x.GroupCode.Id));

			foreach(var position in fiscalPositions)
			{
				position.GroupCode = null;
				await unitOfWork.SaveAsync(position, cancellationToken: cancellationToken);
			}

			var transferOrderCodes = _transferOrderTrueMarkCodeRepository.Get(
				unitOfWork,
				x => x.GroupCode != null && groupCodeIds.Contains(x.GroupCode.Id));

			foreach(var transferOrderCode in transferOrderCodes)
			{
				transferOrderCode.GroupCode = null;
				await unitOfWork.SaveAsync(transferOrderCode, cancellationToken: cancellationToken);
			}
		}

		/// <inheritdoc/>
		public IReadOnlyList<TrueMarkAnyCode> GetAggregateCodesContaining(
			IUnitOfWork unitOfWork,
			IEnumerable<TrueMarkIdentificationCode> codes)
		{
			if(codes is null)
			{
				throw new ArgumentNullException(nameof(codes));
			}

			var codesInAggregateCodes = codes
				.Where(x => x != null && (x.ParentGroupCodeId.HasValue || x.ParentTransportCodeId.HasValue))
				.ToList();

			var codeIds = new HashSet<int>(codesInAggregateCodes.Select(x => x.Id));
			var aggregateCodes = new List<TrueMarkAnyCode>();

			foreach(var rootCode in GetRootAggregateCodes(unitOfWork, codesInAggregateCodes))
			{
				var codesContaining = rootCode.GetAllCodes()
					.Where(x => !x.IsTrueMarkIdentificationCode)
					.Where(x => x.GetAllIdentificationCodes().Any(code => codeIds.Contains(code.Id)))
					.ToList();

				// Вложенные агрегатные коды раньше внешних
				aggregateCodes.AddRange(codesContaining.Where(x => x.IsTrueMarkGroupCode));
				aggregateCodes.AddRange(codesContaining.Where(x => x.IsTrueMarkTransportCode));
			}

			return aggregateCodes;
		}

		/// <inheritdoc/>
		public Task<IReadOnlyList<TrueMarkAggregateCodeReconciliation>> ReconcileAggregateCodesAsync(
			IEnumerable<TrueMarkAnyCode> aggregateCodes,
			IDictionary<string, EdoTaskItemTrueMarkStatus> itemsStatuses,
			CancellationToken cancellationToken) =>
			ReconcileAggregateCodesAsync(aggregateCodes, itemsStatuses, false, cancellationToken);

		/// <inheritdoc/>
		public async Task<IReadOnlyList<TrueMarkAggregateCodeReconciliation>> ReconcileAggregateCodesAsync(
			IEnumerable<TrueMarkAnyCode> aggregateCodes,
			IDictionary<string, EdoTaskItemTrueMarkStatus> itemsStatuses,
			bool isOwnerCheckedFirst,
			CancellationToken cancellationToken)
		{
			if(aggregateCodes is null)
			{
				throw new ArgumentNullException(nameof(aggregateCodes));
			}

			var codes = aggregateCodes
				.Where(x => x != null && !x.IsTrueMarkIdentificationCode)
				.GroupBy(TrueMarkAggregateCodeReconciliation.GetTrueMarkCode)
				.Select(x => x.First())
				.ToList();

			if(!codes.Any())
			{
				return Array.Empty<TrueMarkAggregateCodeReconciliation>();
			}

			var aggregateCodeStatuses = await GetAggregateCodeStatusesAsync(codes, cancellationToken);

			var ourOrganizationInns = (await _edoRepository.GetEdoOrganizationsAsync(cancellationToken))
				.Select(x => x.INN)
				.Where(x => !string.IsNullOrWhiteSpace(x))
				.ToList();

			return codes
				.Select(x => TrueMarkAggregateCodeReconciliation.Create(
					x,
					aggregateCodeStatuses,
					itemsStatuses,
					ourOrganizationInns,
					isOwnerCheckedFirst))
				.ToList();
		}

		/// <summary>
		/// Ответ ЧЗ по агрегатным кодам
		/// </summary>
		private async Task<IReadOnlyDictionary<string, ProductInstanceStatus>> GetAggregateCodeStatusesAsync(
			IEnumerable<TrueMarkAnyCode> aggregateCodes,
			CancellationToken cancellationToken)
		{
			var response = await _trueMarkApiClient.GetProductInstanceInfoAsync(
				aggregateCodes.Select(TrueMarkAggregateCodeReconciliation.GetTrueMarkCode).ToArray(),
				cancellationToken);

			if(!string.IsNullOrWhiteSpace(response.ErrorMessage))
			{
				throw new EdoException(
					$"Не удалось получить данные об агрегатных кодах из честного знака. Подробности: {response.ErrorMessage}");
			}

			return (response.InstanceStatuses ?? Enumerable.Empty<ProductInstanceStatus>())
				.Where(x => x?.IdentificationCode != null)
				.GroupBy(x => x.IdentificationCode)
				.ToDictionary(x => x.Key, x => x.First());
		}

		/// <inheritdoc/>
		public async Task<TrueMarkAggregateCodesReconciliationApplyResult> ApplyAggregateCodesReconciliationAsync(
			IUnitOfWork unitOfWork,
			IEnumerable<TrueMarkAggregateCodeReconciliation> reconciliations,
			int requestingTaskId,
			int? orderId,
			CancellationToken cancellationToken)
		{
			if(reconciliations is null)
			{
				throw new ArgumentNullException(nameof(reconciliations));
			}

			var reconciliationList = reconciliations.ToList();

			var keptGroupCodeIds = await DeleteUnfitAggregateCodesAsync(
				unitOfWork,
				reconciliationList,
				requestingTaskId,
				orderId,
				cancellationToken);

			await UnlinkInnerCodesOutsideAggregateCodesAsync(
				unitOfWork,
				reconciliationList,
				requestingTaskId,
				orderId,
				cancellationToken);

			var notWholeCodes = reconciliationList
				.Where(x => !x.IsUnfit && x.CannotBeSpecifiedWhole)
				.ToList();

			foreach(var reconciliation in notWholeCodes)
			{
				_logger.LogInformation(
					"Агрегатный код {AggregateCode} ({AggregateKind}) не идёт целиком в документ задачи {EdoTaskId} заказа {OrderId}: {Reason}",
					reconciliation.DisplayCode,
					reconciliation.Kind,
					requestingTaskId,
					orderId,
					reconciliation.ReasonsToString());
			}

			return new TrueMarkAggregateCodesReconciliationApplyResult(
				keptGroupCodeIds.Concat(notWholeCodes
					.Where(x => x.Code.IsTrueMarkGroupCode)
					.Select(x => x.Code.TrueMarkGroupCode.Id)),
				notWholeCodes
					.Where(x => x.Code.IsTrueMarkTransportCode)
					.Select(x => x.Code.TrueMarkTransportCode.Id));
		}

		/// <summary>
		/// Удаляет непригодные агрегатные коды, кроме групповых кодов в действующих документах других задач
		/// </summary>
		/// <returns>Id неудалённых групповых кодов</returns>
		private async Task<IReadOnlyCollection<int>> DeleteUnfitAggregateCodesAsync(
			IUnitOfWork unitOfWork,
			IEnumerable<TrueMarkAggregateCodeReconciliation> reconciliations,
			int requestingTaskId,
			int? orderId,
			CancellationToken cancellationToken)
		{
			// Сначала групповые коды, затем транспортные
			var unfitCodes = reconciliations
				.Where(x => x.IsUnfit)
				.OrderBy(x => x.Code.IsTrueMarkTransportCode)
				.ToList();

			var groupCodesInActiveDocuments = await GetGroupCodesInActiveDocumentsAsync(unfitCodes, requestingTaskId, cancellationToken);
			var keptGroupCodeIds = new List<int>();

			foreach(var reconciliation in unfitCodes)
			{
				var groupCodeInActiveDocument = reconciliation.Code.IsTrueMarkGroupCode
					? groupCodesInActiveDocuments.FirstOrDefault(x => x.GroupCodeId == reconciliation.Code.TrueMarkGroupCode.Id)
					: null;

				if(groupCodeInActiveDocument != null)
				{
					keptGroupCodeIds.Add(groupCodeInActiveDocument.GroupCodeId);

					_logger.LogInformation(
						"Агрегатный код {AggregateCode} ({AggregateKind}) не удалён и не идёт целиком в документ задачи {EdoTaskId} "
							+ "заказа {OrderId}: указан в действующем документе задачи {BlockingEdoTaskId}; {Reason}",
						reconciliation.DisplayCode,
						reconciliation.Kind,
						requestingTaskId,
						orderId,
						groupCodeInActiveDocument.EdoTaskId,
						reconciliation.ReasonsToString());

					continue;
				}

				await DeleteAggregateCodeAsync(unitOfWork, reconciliation.Code, cancellationToken);

				_logger.LogInformation(
					"Агрегатный код {AggregateCode} ({AggregateKind}) удалён при подборе кодов задачи {EdoTaskId} заказа {OrderId}: {Reason}",
					reconciliation.DisplayCode,
					reconciliation.Kind,
					requestingTaskId,
					orderId,
					reconciliation.ReasonsToString());
			}

			return keptGroupCodeIds;
		}

		private async Task<IReadOnlyCollection<GroupCodeInEdoDocumentNode>> GetGroupCodesInActiveDocumentsAsync(
			IEnumerable<TrueMarkAggregateCodeReconciliation> reconciliations,
			int requestingTaskId,
			CancellationToken cancellationToken)
		{
			var groupCodeIds = reconciliations
				.Where(x => x.Code.IsTrueMarkGroupCode)
				.Select(x => x.Code.TrueMarkGroupCode.Id)
				.ToArray();

			return groupCodeIds.Any()
				? await _trueMarkCodeRepository.GetGroupCodesInActiveEdoDocumentsAsync(groupCodeIds, requestingTaskId, cancellationToken)
				: Array.Empty<GroupCodeInEdoDocumentNode>();
		}

		/// <summary>
		/// Снимает связи вложенных кодов, которые по ЧЗ числятся вне агрегатного кода
		/// </summary>
		private async Task UnlinkInnerCodesOutsideAggregateCodesAsync(
			IUnitOfWork unitOfWork,
			IEnumerable<TrueMarkAggregateCodeReconciliation> reconciliations,
			int requestingTaskId,
			int? orderId,
			CancellationToken cancellationToken)
		{
			foreach(var reconciliation in reconciliations.Where(x => !x.IsUnfit && x.ChildrenToUnlink.Any()))
			{
				await UnlinkInnerCodesAsync(unitOfWork, reconciliation.Code, reconciliation.ChildrenToUnlink, cancellationToken);

				_logger.LogInformation(
					"У агрегатного кода {AggregateCode} ({AggregateKind}) сняты связи вложенных кодов при подборе кодов задачи {EdoTaskId} "
						+ "заказа {OrderId}: {Reason}",
					reconciliation.DisplayCode,
					reconciliation.Kind,
					requestingTaskId,
					orderId,
					reconciliation.ReasonsToString());
			}
		}

		/// <summary>
		/// Удаляет агрегатный код: снимает ссылки документов на групповой код, его связь с транспортным кодом и связи
		/// прямых вложенных кодов. Соседние коды не меняются
		/// </summary>
		private async Task DeleteAggregateCodeAsync(
			IUnitOfWork unitOfWork,
			TrueMarkAnyCode aggregateCode,
			CancellationToken cancellationToken)
		{
			if(aggregateCode.IsTrueMarkGroupCode)
			{
				var groupCode = aggregateCode.TrueMarkGroupCode;

				await ClearEdoDocumentGroupCodeReferencesAsync(unitOfWork, new[] { groupCode.Id }, cancellationToken);

				var parentTransportCode = groupCode.ParentTransportCodeId.HasValue
					? GetTransportCode(unitOfWork, groupCode.ParentTransportCodeId.Value)
					: null;

				// Связь снимается через родителя, иначе каскад коллекции родителя вернёт её при сохранении
				if(parentTransportCode != null)
				{
					await UnlinkInnerCodesAsync(unitOfWork, parentTransportCode, new[] { aggregateCode }, cancellationToken);
				}
			}

			await UnlinkInnerCodesAsync(unitOfWork, aggregateCode, aggregateCode.GetInnerCodes(), cancellationToken);

			await aggregateCode.Match(
				transportCode => unitOfWork.DeleteAsync(transportCode, cancellationToken),
				groupCode => unitOfWork.DeleteAsync(groupCode, cancellationToken),
				identificationCode => throw new ArgumentException(
					"Агрегатным может быть только групповой или транспортный код",
					nameof(aggregateCode)));
		}

		/// <summary>
		/// Снимает связи вложенных кодов с агрегатным кодом. Коды, которых уже нет среди его вложенных, пропускаются
		/// </summary>
		private static async Task UnlinkInnerCodesAsync(
			IUnitOfWork unitOfWork,
			TrueMarkAnyCode aggregateCode,
			IEnumerable<TrueMarkAnyCode> innerCodes,
			CancellationToken cancellationToken)
		{
			var currentInnerCodes = aggregateCode.GetInnerCodes();

			foreach(var innerCode in innerCodes.Where(currentInnerCodes.Contains).ToArray())
			{
				aggregateCode.Switch(
					transportCode => innerCode.Switch(transportCode.RemoveCode, transportCode.RemoveCode, transportCode.RemoveCode),
					groupCode => innerCode.Switch(
						innerTransportCode => throw new ArgumentException("Транспортный код не может быть вложен в групповой", nameof(innerCodes)),
						groupCode.RemoveCode,
						groupCode.RemoveCode),
					identificationCode => { });

				await innerCode.Match(
					transportCode => unitOfWork.SaveAsync(transportCode, cancellationToken: cancellationToken),
					groupCode => unitOfWork.SaveAsync(groupCode, cancellationToken: cancellationToken),
					identificationCode => unitOfWork.SaveAsync(identificationCode, cancellationToken: cancellationToken));
			}
		}

		public async Task DisaggregateRelatedCodesAsync(
			IUnitOfWork unitOfWork,
			TrueMarkAnyCode anyCode,
			CancellationToken cancellationToken = default)
		{
			if(anyCode == null)
			{
				return;
			}

			var root = GetParentGroupCode(unitOfWork, anyCode);

			var allCodes = root.Match(
				transportCode => transportCode.GetAllCodes(),
				groupCode => groupCode.GetAllCodes(),
				identificationCode => new TrueMarkAnyCode[] { identificationCode })
			.ToArray();

			foreach(var code in allCodes)
			{
				await DisaggregateSingleCodeAsync(unitOfWork, code, cancellationToken);
			}
		}

		private async Task DisaggregateSingleCodeAsync(
			IUnitOfWork unitOfWork,
			TrueMarkAnyCode code,
			CancellationToken cancellationToken)
		{
			await code.Match(
				transportCode =>
				{
					transportCode.ParentTransportCodeId = null;
					return unitOfWork.SaveAsync(transportCode, cancellationToken: cancellationToken);
				},
				groupCode =>
				{
					groupCode.ParentTransportCodeId = null;
					groupCode.ParentGroupCodeId = null;
					return unitOfWork.SaveAsync(groupCode, cancellationToken: cancellationToken);
				},
				identificationCode =>
				{
					identificationCode.ParentTransportCodeId = null;
					identificationCode.ParentGroupCodeId = null;
					return unitOfWork.SaveAsync(identificationCode, cancellationToken: cancellationToken);
				}
			);
		}


		public TrueMarkAnyCode GetParentGroupCode(IUnitOfWork unitOfWork, TrueMarkAnyCode trueMarkAnyCode)
		{
			if(trueMarkAnyCode == null)
			{
				throw new ArgumentNullException(nameof(trueMarkAnyCode), "Передано пустое значение в параметр кода");
			}

			return trueMarkAnyCode.Match(
				transportCode =>
				{
					if(transportCode.ParentTransportCodeId != null)
					{
						return GetParentGroupCode(
							unitOfWork,
							_trueMarkTransportCodeRepository
								.Get(
									unitOfWork,
									x => x.Id == transportCode.ParentTransportCodeId,
									1)
								.FirstOrDefault());
					}

					return transportCode;
				},
				groupCode =>
				{
					if(groupCode.ParentTransportCodeId != null)
					{
						return GetParentGroupCode(
							unitOfWork,
							_trueMarkTransportCodeRepository
								.Get(
									unitOfWork,
									x => x.Id == groupCode.ParentTransportCodeId,
									1)
								.FirstOrDefault());
					}

					if(groupCode.ParentGroupCodeId != null)
					{
						return GetParentGroupCode(
							unitOfWork,
							_trueMarkGroupCodeRepository
								.Get(
									unitOfWork,
									x => x.Id == groupCode.ParentGroupCodeId,
									1)
								.FirstOrDefault());
					}

					return groupCode;
				},
				identificationCode =>
				{
					if(identificationCode.ParentGroupCodeId != null)
					{
						return GetParentGroupCode(unitOfWork,
							_trueMarkGroupCodeRepository
								.Get(
									unitOfWork,
									x => x.Id == identificationCode.ParentGroupCodeId,
									1)
								.FirstOrDefault());
					}

					if(identificationCode.ParentTransportCodeId != null)
					{
						return GetParentGroupCode(
							unitOfWork,
							_trueMarkTransportCodeRepository
								.Get(
									unitOfWork,
									x => x.Id == identificationCode.ParentTransportCodeId,
									1)
								.FirstOrDefault());
					}

					return identificationCode;
				});
		}

		/// <inheritdoc/>
		public Task RejectTaskProductCodesAsync(
			IUnitOfWork unitOfWork,
			OrderEdoTask orderTask,
			CancellationToken cancellationToken = default)
		{
			if(orderTask == null)
			{
				throw new ArgumentNullException(nameof(orderTask));
			}

			foreach(var item in orderTask.Items)
			{
				if(item.ProductCode == null)
				{
					continue;
				}

				item.ProductCode.SourceCodeStatus = SourceProductCodeStatus.Rejected;
				item.ProductCode.ResultCode = null;
			}

			return Task.CompletedTask;
		}

		/// <inheritdoc/>
		public async Task<IReadOnlyDictionary<int, TrueMarkResultCodeUsageNode>> GetCodesUsageInOtherOrdersAsync(
			IEnumerable<TrueMarkIdentificationCode> codes,
			int orderId,
			CancellationToken cancellationToken)
		{
			if(codes is null)
			{
				throw new ArgumentNullException(nameof(codes));
			}

			var usages = await _trueMarkCodeRepository.GetResultCodeUsagesAsync(
				codes.Where(x => x != null).Select(x => x.Id),
				cancellationToken);

			return usages
				.Where(x => x.OrderId != orderId)
				.GroupBy(x => x.Code.Id)
				.ToDictionary(x => x.Key, x => x.First());
		}

		/// <inheritdoc/>
		public async Task<IReadOnlyList<TrueMarkAggregateCodeWithBottleInOtherOrder>> GetAggregateCodesWithBottlesInOtherOrdersAsync(
			IUnitOfWork unitOfWork,
			IEnumerable<TrueMarkIdentificationCode> codes,
			int orderId,
			CancellationToken cancellationToken)
		{
			var aggregateCodes = GetAggregateCodesContaining(unitOfWork, codes);
			var usages = await GetCodesUsageInOtherOrdersAsync(
				aggregateCodes.SelectMany(x => x.GetAllIdentificationCodes()),
				orderId,
				cancellationToken);

			var aggregateCodesWithBottles = new List<TrueMarkAggregateCodeWithBottleInOtherOrder>();

			foreach(var aggregateCode in aggregateCodes)
			{
				var usedCode = aggregateCode.GetAllIdentificationCodes().FirstOrDefault(x => usages.ContainsKey(x.Id));

				if(usedCode != null)
				{
					aggregateCodesWithBottles.Add(new TrueMarkAggregateCodeWithBottleInOtherOrder(aggregateCode, usages[usedCode.Id]));
				}
			}

			return aggregateCodesWithBottles;
		}

		/// <summary>
		/// Корни деревьев агрегатных кодов над кодами, без повторов
		/// </summary>
		private IReadOnlyList<TrueMarkAnyCode> GetRootAggregateCodes(
			IUnitOfWork unitOfWork,
			IEnumerable<TrueMarkIdentificationCode> codesInAggregateCodes)
		{
			return codesInAggregateCodes
				.GroupBy(x => (x.ParentGroupCodeId, x.ParentTransportCodeId))
				.Select(x => GetParentGroupCode(unitOfWork, x.First()))
				.Where(x => x != null && !x.IsTrueMarkIdentificationCode)
				.GroupBy(x => (
					x.IsTrueMarkTransportCode,
					Id: x.IsTrueMarkTransportCode ? x.TrueMarkTransportCode.Id : x.TrueMarkGroupCode.Id))
				.Select(x => x.First())
				.ToList();
		}
	}
}
