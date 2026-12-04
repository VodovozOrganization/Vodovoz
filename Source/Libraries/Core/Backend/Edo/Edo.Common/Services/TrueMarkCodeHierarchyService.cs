using Microsoft.Extensions.Logging;
using QS.DomainModel.UoW;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Vodovoz.Core.Data.Repositories;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.Edo.Upd;
using Vodovoz.Core.Domain.Repositories;
using Vodovoz.Core.Domain.TrueMark;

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

		public TrueMarkCodeHierarchyService(
			ILogger<TrueMarkCodeHierarchyService> logger,
			IUnitOfWork uow,
			IGenericRepository<TrueMarkGroupCode> trueMarkGroupCodeRepository,
			IGenericRepository<TrueMarkTransportCode> trueMarkTransportCodeRepository,
			IGenericRepository<EdoUpdInventPositionCode> edoUpdInventPositionCodeRepository,
			IGenericRepository<UpdProductCode> edoUpdDocumentCodeRepository,
			IGenericRepository<FiscalInventPosition> fiscalInventPositionRepository,
			IGenericRepository<TransferOrderTrueMarkCode> transferOrderTrueMarkCodeRepository,
			ITrueMarkCodeRepository trueMarkCodeRepository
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

			var groupCodesToDelete = new List<TrueMarkGroupCode>();

			foreach(var groupCode in documentGroupCodes.Where(x => x != null))
			{
				AddWithInnerGroupCodes(groupCode, groupCodesToDelete);
			}

			foreach(var individualCode in individualCodes.Where(x => x.ParentGroupCodeId.HasValue))
			{
				var groupCode = GetGroupCode(unitOfWork, individualCode.ParentGroupCodeId.Value);

				if(groupCode != null)
				{
					AddWithInnerGroupCodes(groupCode, groupCodesToDelete);
				}
			}

			var transportCodesToDelete = new List<TrueMarkTransportCode>();

			foreach(var groupCode in groupCodesToDelete)
			{
				AddWithParentTransportCodes(
					unitOfWork,
					FindParentTransportCode(unitOfWork, groupCode.ParentTransportCodeId, groupCode.ParentGroupCodeId),
					transportCodesToDelete);
			}

			foreach(var individualCode in individualCodes)
			{
				AddWithParentTransportCodes(
					unitOfWork,
					FindParentTransportCode(unitOfWork, individualCode.ParentTransportCodeId, individualCode.ParentGroupCodeId),
					transportCodesToDelete);
			}

			await ClearEdoDocumentGroupCodeReferencesAsync(
				unitOfWork,
				groupCodesToDelete.Select(x => x.Id).ToArray(),
				cancellationToken);

			var deletedGroupCodeIds = new HashSet<int>(groupCodesToDelete.Select(x => x.Id));
			var deletedTransportCodeIds = new HashSet<int>(transportCodesToDelete.Select(x => x.Id));

			foreach(var groupCode in groupCodesToDelete)
			{
				await ReleaseInnerCodesAsync(unitOfWork, groupCode, cancellationToken);
				await DetachFromKeptParentGroupCodeAsync(unitOfWork, groupCode, deletedGroupCodeIds, cancellationToken);
			}

			foreach(var transportCode in transportCodesToDelete)
			{
				await ReleaseInnerCodesAsync(
					unitOfWork,
					edoTaskId,
					transportCode,
					deletedGroupCodeIds,
					deletedTransportCodeIds,
					cancellationToken);
			}

			// Вложенные упаковки идут в списке после внешних, поэтому удаление - с конца списка, снизу вверх
			foreach(var groupCode in Enumerable.Reverse(groupCodesToDelete))
			{
				await unitOfWork.DeleteAsync(groupCode, cancellationToken);

				_logger.LogInformation(
					"Упаковка {AggregateCode} удалена при отмене задачи {EdoTaskId}",
					groupCode.IdentificationCode,
					edoTaskId);
			}

			foreach(var transportCode in transportCodesToDelete)
			{
				await unitOfWork.DeleteAsync(transportCode, cancellationToken);

				_logger.LogInformation(
					"Паллета {AggregateCode} удалена при отмене задачи {EdoTaskId}",
					transportCode.RawCode,
					edoTaskId);
			}
		}

		/// <summary>
		/// Добавляет упаковку и все вложенные в неё упаковки, внешние раньше вложенных
		/// </summary>
		private static void AddWithInnerGroupCodes(TrueMarkGroupCode groupCode, List<TrueMarkGroupCode> groupCodes)
		{
			var innerGroupCodes = groupCode.GetAllCodes()
				.Where(x => x.IsTrueMarkGroupCode)
				.Select(x => x.TrueMarkGroupCode);

			foreach(var innerGroupCode in innerGroupCodes)
			{
				if(groupCodes.All(x => x.Id != innerGroupCode.Id))
				{
					groupCodes.Add(innerGroupCode);
				}
			}
		}

		/// <summary>
		/// Добавляет паллету и все паллеты над ней, нижние раньше верхних
		/// </summary>
		private void AddWithParentTransportCodes(
			IUnitOfWork unitOfWork,
			TrueMarkTransportCode transportCode,
			List<TrueMarkTransportCode> transportCodes)
		{
			while(transportCode != null && transportCodes.All(x => x.Id != transportCode.Id))
			{
				transportCodes.Add(transportCode);

				transportCode = transportCode.ParentTransportCodeId.HasValue
					? GetTransportCode(unitOfWork, transportCode.ParentTransportCodeId.Value)
					: null;
			}
		}

		/// <summary>
		/// Ближайшая паллета над кодом: прямая или через цепочку упаковок
		/// </summary>
		private TrueMarkTransportCode FindParentTransportCode(
			IUnitOfWork unitOfWork,
			int? parentTransportCodeId,
			int? parentGroupCodeId)
		{
			var visitedGroupCodeIds = new HashSet<int>();

			while(!parentTransportCodeId.HasValue
				&& parentGroupCodeId.HasValue
				&& visitedGroupCodeIds.Add(parentGroupCodeId.Value))
			{
				var parentGroupCode = GetGroupCode(unitOfWork, parentGroupCodeId.Value);
				parentTransportCodeId = parentGroupCode?.ParentTransportCodeId;
				parentGroupCodeId = parentGroupCode?.ParentGroupCodeId;
			}

			return parentTransportCodeId.HasValue
				? GetTransportCode(unitOfWork, parentTransportCodeId.Value)
				: null;
		}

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

			foreach(var innerGroupCode in groupCode.InnerGroupCodes.ToArray())
			{
				groupCode.RemoveCode(innerGroupCode);
			}
		}

		/// <summary>
		/// Убирает удаляемую упаковку из сохраняемой внешней упаковки,
		/// иначе каскад коллекции внешней упаковки вернёт её при сохранении
		/// </summary>
		private async Task DetachFromKeptParentGroupCodeAsync(
			IUnitOfWork unitOfWork,
			TrueMarkGroupCode groupCode,
			HashSet<int> deletedGroupCodeIds,
			CancellationToken cancellationToken)
		{
			if(!groupCode.ParentGroupCodeId.HasValue || deletedGroupCodeIds.Contains(groupCode.ParentGroupCodeId.Value))
			{
				return;
			}

			var parentGroupCode = GetGroupCode(unitOfWork, groupCode.ParentGroupCodeId.Value);

			if(parentGroupCode is null)
			{
				groupCode.ParentGroupCodeId = null;
				return;
			}

			parentGroupCode.RemoveCode(groupCode);
			await unitOfWork.SaveAsync(parentGroupCode, cancellationToken: cancellationToken);
		}

		private async Task ReleaseInnerCodesAsync(
			IUnitOfWork unitOfWork,
			int edoTaskId,
			TrueMarkTransportCode transportCode,
			HashSet<int> deletedGroupCodeIds,
			HashSet<int> deletedTransportCodeIds,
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
					"Упаковка {AggregateCode} отвязана от удаляемой паллеты {TransportCode} при отмене задачи {EdoTaskId}",
					groupCode.IdentificationCode,
					transportCode.RawCode,
					edoTaskId);
			}

			foreach(var innerTransportCode in transportCode.InnerTransportCodes.ToArray())
			{
				transportCode.RemoveCode(innerTransportCode);

				if(deletedTransportCodeIds.Contains(innerTransportCode.Id))
				{
					continue;
				}

				await unitOfWork.SaveAsync(innerTransportCode, cancellationToken: cancellationToken);

				_logger.LogInformation(
					"Паллета {AggregateCode} отвязана от удаляемой паллеты {TransportCode} при отмене задачи {EdoTaskId}",
					innerTransportCode.RawCode,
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
		public async Task<TrueMarkCodesUsageInOtherOrders> GetCodesUsageInOtherOrdersAsync(
			IUnitOfWork unitOfWork,
			IEnumerable<TrueMarkIdentificationCode> codes,
			IEnumerable<TrueMarkIdentificationCode> aggregatedCodes,
			IReadOnlyCollection<int> ownOrderIds,
			CancellationToken cancellationToken)
		{
			if(codes is null)
			{
				throw new ArgumentNullException(nameof(codes));
			}

			if(aggregatedCodes is null)
			{
				throw new ArgumentNullException(nameof(aggregatedCodes));
			}

			if(ownOrderIds is null)
			{
				throw new ArgumentNullException(nameof(ownOrderIds));
			}

			var checkedCodes = codes
				.Where(x => x != null)
				.ToList();

			var codesInAggregateCodes = aggregatedCodes
				.Where(x => x != null && (x.ParentGroupCodeId.HasValue || x.ParentTransportCodeId.HasValue))
				.ToList();

			var codesInAggregateCodesIds = codesInAggregateCodes.Select(x => x.Id).ToArray();

			var aggregates = GetRootAggregateCodes(unitOfWork, codesInAggregateCodes)
				.SelectMany(x => x.GetAggregateCodesContaining(codesInAggregateCodesIds))
				.ToList();

			var codesToCheck = checkedCodes
				.Concat(aggregates.SelectMany(x => x.GetAllIdentificationCodes()))
				.GroupBy(x => x.Id)
				.ToDictionary(x => x.Key, x => x.First());

			if(!codesToCheck.Any())
			{
				return TrueMarkCodesUsageInOtherOrders.Empty;
			}

			var resultCodeUsages = await _trueMarkCodeRepository.GetResultCodeUsagesAsync(codesToCheck.Keys, cancellationToken);

			var ownOrderIdsSet = new HashSet<int>(ownOrderIds);

			var usages = resultCodeUsages
				.Where(x => !x.OrderId.HasValue || !ownOrderIdsSet.Contains(x.OrderId.Value))
				.GroupBy(x => x.IdentificationCodeId)
				.ToDictionary(
					x => x.Key,
					x => new TrueMarkCodeUsageInOtherOrder(codesToCheck[x.Key], x.First().OrderId, x.First().ProductCodeId));

			var codeUsages = checkedCodes
				.Select(x => x.Id)
				.Distinct()
				.Where(usages.ContainsKey)
				.ToDictionary(x => x, x => usages[x]);

			return new TrueMarkCodesUsageInOtherOrders(codeUsages, FindAggregateCodesUsedInOtherOrders(aggregates, usages));
		}

		/// <summary>
		/// Корни деревьев агрегатных кодов над кодами, без повторов
		/// </summary>
		private IReadOnlyList<TrueMarkAnyCode> GetRootAggregateCodes(
			IUnitOfWork unitOfWork,
			IEnumerable<TrueMarkIdentificationCode> codesInAggregateCodes)
		{
			var roots = new Dictionary<string, TrueMarkAnyCode>();
			var resolvedParents = new HashSet<string>();

			foreach(var code in codesInAggregateCodes)
			{
				if(!resolvedParents.Add($"{code.ParentGroupCodeId}:{code.ParentTransportCodeId}"))
				{
					continue;
				}

				var root = GetParentGroupCode(unitOfWork, code);

				if(root is null || root.IsTrueMarkIdentificationCode)
				{
					continue;
				}

				var rootKey = root.IsTrueMarkTransportCode
					? $"transport:{root.TrueMarkTransportCode.Id}"
					: $"group:{root.TrueMarkGroupCode.Id}";

				if(!roots.ContainsKey(rootKey))
				{
					roots.Add(rootKey, root);
				}
			}

			return roots.Values.ToList();
		}

		/// <summary>
		/// Агрегатные коды, хотя бы одна бутылка которых на любом уровне использована в другом заказе,
		/// с первой найденной такой бутылкой
		/// </summary>
		private static IReadOnlyList<TrueMarkAggregateCodeWithBottleInOtherOrder> FindAggregateCodesUsedInOtherOrders(
			IEnumerable<TrueMarkAnyCode> aggregates,
			IReadOnlyDictionary<int, TrueMarkCodeUsageInOtherOrder> usages)
		{
			var aggregateCodes = new List<TrueMarkAggregateCodeWithBottleInOtherOrder>();

			foreach(var aggregate in aggregates)
			{
				var usage = aggregate.GetAllIdentificationCodes()
					.Select(x => usages.TryGetValue(x.Id, out var bottleUsage) ? bottleUsage : null)
					.FirstOrDefault(x => x != null);

				if(usage != null)
				{
					aggregateCodes.Add(new TrueMarkAggregateCodeWithBottleInOtherOrder(aggregate, usage));
				}
			}

			return aggregateCodes;
		}
	}
}
