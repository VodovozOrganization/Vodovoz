using QS.DomainModel.UoW;
using System;
using System.Collections.Generic;
using System.Linq;
using Vodovoz.Core.Data.Repositories;
using Vodovoz.Core.Domain.Documents;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.Logistics;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Core.Domain.TrueMark;
using Vodovoz.Core.Domain.TrueMark.TrueMarkProductCodes;
using Vodovoz.EntityRepositories.Logistic;
using Vodovoz.EntityRepositories.Orders;
using Vodovoz.EntityRepositories.Store;
using Vodovoz.EntityRepositories.TrueMark;
using OrderRepository = Vodovoz.EntityRepositories.Orders.IOrderRepository;

namespace VodovozBusiness.Services.TrueMark
{
	/// <summary>
	/// Сервис получения истории кода маркировки в ДВ
	/// </summary>
	public class TrueMarkCodeHistoryService : ITrueMarkCodeHistoryService
	{
		private const string TransportCodeType = "Транспортный код";
		private const string GroupCodeType = "Групповой код";

		private readonly ITrueMarkCodeHistoryRepository _trueMarkCodeHistoryRepository;
		private readonly ITrueMarkRepository _trueMarkRepository;
		private readonly IRouteListItemRepository _routeListItemRepository;
		private readonly ICarLoadDocumentRepository _carLoadDocumentRepository;
		private readonly ISelfDeliveryRepository _selfDeliveryRepository;
		private readonly OrderRepository _orderRepository;

		/// <summary>
		/// Создаёт сервис истории кода маркировки
		/// </summary>
		/// <param name="trueMarkCodeHistoryRepository">Репозиторий исходных данных</param>
		/// <param name="trueMarkRepository">Репозиторий кодов маркировки</param>
		/// <param name="routeListItemRepository">Репозиторий адресов маршрутных листов</param>
		/// <param name="carLoadDocumentRepository">Репозиторий талонов погрузки</param>
		/// <param name="selfDeliveryRepository">Репозиторий самовывоза</param>
		/// <param name="orderRepository">Репозиторий заказов</param>
		public TrueMarkCodeHistoryService(
			ITrueMarkCodeHistoryRepository trueMarkCodeHistoryRepository,
			ITrueMarkRepository trueMarkRepository,
			IRouteListItemRepository routeListItemRepository,
			ICarLoadDocumentRepository carLoadDocumentRepository,
			ISelfDeliveryRepository selfDeliveryRepository,
			OrderRepository orderRepository)
		{
			_trueMarkCodeHistoryRepository = trueMarkCodeHistoryRepository
				?? throw new ArgumentNullException(nameof(trueMarkCodeHistoryRepository));
			_trueMarkRepository = trueMarkRepository
				?? throw new ArgumentNullException(nameof(trueMarkRepository));
			_routeListItemRepository = routeListItemRepository
				?? throw new ArgumentNullException(nameof(routeListItemRepository));
			_carLoadDocumentRepository = carLoadDocumentRepository
				?? throw new ArgumentNullException(nameof(carLoadDocumentRepository));
			_selfDeliveryRepository = selfDeliveryRepository
				?? throw new ArgumentNullException(nameof(selfDeliveryRepository));
			_orderRepository = orderRepository
				?? throw new ArgumentNullException(nameof(orderRepository));
		}

		/// <inheritdoc/>
		public TrueMarkCodeHistoryData GetCodeHistory(
			IUnitOfWork uow,
			string gtin,
			string serialNumber,
			string rawCode = null)
		{
			var hasWaterCodeData = !string.IsNullOrWhiteSpace(gtin) || !string.IsNullOrWhiteSpace(serialNumber);

			if(!hasWaterCodeData && string.IsNullOrWhiteSpace(rawCode))
			{
				return new TrueMarkCodeHistoryData();
			}

			IList<TrueMarkWaterIdentificationCode> codes;
			var foundAggregations = new List<TrueMarkCodeHistoryAggregation>();

			if(hasWaterCodeData)
			{
				codes = _trueMarkCodeHistoryRepository.GetWaterCodesByGtinAndSerialNumber(uow, gtin, serialNumber);

				// Код может быть групповым. Даже если по нему нашлась запись
				// экземплярного кода, нужно дополнительно развернуть дочерние коды группы.
				var groupCode = _trueMarkCodeHistoryRepository
					.GetGroupCodesByGtinAndSerialNumber(uow, gtin, serialNumber)
					.FirstOrDefault();

				if(groupCode != null)
				{
					AddFoundAggregation(foundAggregations, CreateGroupAggregation(groupCode));
					CollectIdentificationCodesFromGroup(
						uow,
						groupCode.Id,
						codes,
						foundAggregations,
						new HashSet<int>(),
						new HashSet<int>());
				}
			}
			else
			{
				codes = GetIdentificationCodesByRawCode(uow, rawCode, foundAggregations);
			}

			if(!codes.Any() && !foundAggregations.Any())
			{
				return new TrueMarkCodeHistoryData();
			}

			codes = codes
				.GroupBy(x => x.Id)
				.Select(x => x.First())
				.ToList();

			var data = new TrueMarkCodeHistoryData
			{
				Codes = codes.Select(ToHistoryCode).ToList()
			};

			FillAggregations(uow, codes, data);
			FillFoundAggregations(data, foundAggregations);
			FillProductCodes(uow, codes, data);
			FillTasks(uow, data);
			FillOrders(uow, data);
			FillDocumentFlows(uow, data);

			return data;
		}

		private IList<TrueMarkWaterIdentificationCode> GetIdentificationCodesByRawCode(
			IUnitOfWork uow,
			string rawCode,
			IList<TrueMarkCodeHistoryAggregation> foundAggregations)
		{
			var codes = new List<TrueMarkWaterIdentificationCode>();
			var visitedTransports = new HashSet<int>();
			var visitedGroups = new HashSet<int>();
			var visitedWaterCodes = new HashSet<int>();

			var transportCodes = _trueMarkCodeHistoryRepository.GetTransportCodesByRawCode(uow, rawCode);
			var groupCodes = _trueMarkCodeHistoryRepository.GetGroupCodesByRawCode(uow, rawCode);

			foreach(var transportCode in transportCodes)
			{
				AddFoundAggregation(foundAggregations, CreateTransportAggregation(transportCode));

				CollectIdentificationCodesFromTransport(
					uow,
					transportCode.Id,
					codes,
					foundAggregations,
					visitedTransports,
					visitedGroups,
					visitedWaterCodes);
			}

			foreach(var groupCode in groupCodes)
			{
				AddFoundAggregation(foundAggregations, CreateGroupAggregation(groupCode));

				CollectIdentificationCodesFromGroup(
					uow,
					groupCode.Id,
					codes,
					foundAggregations,
					visitedGroups,
					visitedWaterCodes);
			}

			return codes;
		}

		private void CollectIdentificationCodesFromTransport(
			IUnitOfWork uow,
			int transportCodeId,
			IList<TrueMarkWaterIdentificationCode> codes,
			IList<TrueMarkCodeHistoryAggregation> foundAggregations,
			ISet<int> visitedTransports,
			ISet<int> visitedGroups,
			ISet<int> visitedWaterCodes)
		{
			if(!visitedTransports.Add(transportCodeId))
			{
				return;
			}

			AddWaterCodes(
				codes,
				visitedWaterCodes,
				_trueMarkCodeHistoryRepository.GetWaterCodesByParentTransport(uow, transportCodeId));

			var childTransportCodes = _trueMarkCodeHistoryRepository.GetChildTransportCodes(uow, transportCodeId);

			foreach(var childTransportCode in childTransportCodes)
			{
				AddFoundAggregation(foundAggregations, CreateTransportAggregation(childTransportCode));

				CollectIdentificationCodesFromTransport(
					uow,
					childTransportCode.Id,
					codes,
					foundAggregations,
					visitedTransports,
					visitedGroups,
					visitedWaterCodes);
			}

			var childGroupCodes = _trueMarkCodeHistoryRepository.GetChildGroupCodesByParentTransport(uow, transportCodeId);

			foreach(var childGroupCode in childGroupCodes)
			{
				AddFoundAggregation(foundAggregations, CreateGroupAggregation(childGroupCode));

				CollectIdentificationCodesFromGroup(
					uow,
					childGroupCode.Id,
					codes,
					foundAggregations,
					visitedGroups,
					visitedWaterCodes);
			}
		}

		private void CollectIdentificationCodesFromGroup(
			IUnitOfWork uow,
			int groupCodeId,
			IList<TrueMarkWaterIdentificationCode> codes,
			IList<TrueMarkCodeHistoryAggregation> foundAggregations,
			ISet<int> visitedGroups,
			ISet<int> visitedWaterCodes)
		{
			if(!visitedGroups.Add(groupCodeId))
			{
				return;
			}

			AddWaterCodes(
				codes,
				visitedWaterCodes,
				_trueMarkCodeHistoryRepository.GetWaterCodesByParentGroup(uow, groupCodeId));

			var childGroupCodes = _trueMarkCodeHistoryRepository.GetChildGroupCodesByParentGroup(uow, groupCodeId);

			foreach(var childGroupCode in childGroupCodes)
			{
				AddFoundAggregation(foundAggregations, CreateGroupAggregation(childGroupCode));

				CollectIdentificationCodesFromGroup(
					uow,
					childGroupCode.Id,
					codes,
					foundAggregations,
					visitedGroups,
					visitedWaterCodes);
			}
		}

		private static void AddWaterCodes(
			IList<TrueMarkWaterIdentificationCode> codes,
			ISet<int> visitedWaterCodes,
			IEnumerable<TrueMarkWaterIdentificationCode> waterCodes)
		{
			foreach(var waterCode in waterCodes)
			{
				if(visitedWaterCodes.Add(waterCode.Id))
				{
					codes.Add(waterCode);
				}
			}
		}

		private static void AddFoundAggregation(
			IList<TrueMarkCodeHistoryAggregation> aggregations,
			TrueMarkCodeHistoryAggregation aggregation)
		{
			if(!aggregations.Any(x => x.Type == aggregation.Type && x.Id == aggregation.Id))
			{
				aggregations.Add(aggregation);
			}
		}

		private static void FillFoundAggregations(
			TrueMarkCodeHistoryData data,
			IEnumerable<TrueMarkCodeHistoryAggregation> foundAggregations)
		{
			foreach(var aggregation in foundAggregations)
			{
				if(!data.Aggregations.Any(x => x.Type == aggregation.Type && x.Id == aggregation.Id))
				{
					data.Aggregations.Add(aggregation);
				}
			}
		}

		private static TrueMarkCodeHistoryCode ToHistoryCode(TrueMarkWaterIdentificationCode code)
		{
			return new TrueMarkCodeHistoryCode
			{
				Id = code.Id,
				Gtin = code.Gtin,
				SerialNumber = code.SerialNumber,
				RawCode = code.RawCode,
				IsInvalid = code.IsInvalid,
				ParentWaterGroupCodeId = code.ParentWaterGroupCodeId,
				ParentTransportCodeId = code.ParentTransportCodeId
			};
		}

		private void FillAggregations(
			IUnitOfWork uow,
			IEnumerable<TrueMarkWaterIdentificationCode> codes,
			TrueMarkCodeHistoryData data)
		{
			var addedAggregations = new HashSet<string>();

			foreach(var code in codes)
			{
				var groupId = code.ParentWaterGroupCodeId;
				var transportId = code.ParentTransportCodeId;
				var visitedGroups = new HashSet<int>();
				var visitedTransports = new HashSet<int>();

				while(groupId.HasValue && visitedGroups.Add(groupId.Value))
				{
					var groupCode = _trueMarkRepository
						.GetGroupWaterCodes(uow, new[] { groupId.Value })
						.FirstOrDefault();

					if(groupCode is null)
					{
						break;
					}

					AddAggregationIfNotExists(
						data,
						addedAggregations,
						$"group_{groupCode.Id}",
						CreateGroupAggregation(groupCode, code.Id));

					if(!transportId.HasValue && groupCode.ParentTransportCodeId.HasValue)
					{
						transportId = groupCode.ParentTransportCodeId;
					}

					groupId = groupCode.ParentWaterGroupCodeId;
				}

				while(transportId.HasValue && visitedTransports.Add(transportId.Value))
				{
					var transportCode = _trueMarkRepository
						.GetTransportCodes(uow, new[] { transportId.Value })
						.FirstOrDefault();

					if(transportCode is null)
					{
						break;
					}

					AddAggregationIfNotExists(
						data,
						addedAggregations,
						$"transport_{transportCode.Id}",
						CreateTransportAggregation(transportCode, code.Id));

					transportId = transportCode.ParentTransportCodeId;
				}
			}
		}

		private static void AddAggregationIfNotExists(
			TrueMarkCodeHistoryData data,
			ISet<string> addedAggregations,
			string key,
			TrueMarkCodeHistoryAggregation aggregation)
		{
			if(addedAggregations.Add(key))
			{
				data.Aggregations.Add(aggregation);
			}
		}

		private static TrueMarkCodeHistoryAggregation CreateGroupAggregation(
			TrueMarkWaterGroupCode groupCode,
			int codeId = 0)
		{
			return new TrueMarkCodeHistoryAggregation
			{
				Id = groupCode.Id,
				Code = groupCode.RawCode,
				Type = GroupCodeType,
				Gtin = groupCode.GTIN,
				SerialNumber = groupCode.SerialNumber,
				IsInvalid = groupCode.IsInvalid,
				ParentId = groupCode.ParentWaterGroupCodeId ?? groupCode.ParentTransportCodeId,
				ParentType = groupCode.ParentWaterGroupCodeId.HasValue
					? GroupCodeType
					: groupCode.ParentTransportCodeId.HasValue
						? TransportCodeType
						: null,
				CodeId = codeId
			};
		}

		private static TrueMarkCodeHistoryAggregation CreateTransportAggregation(
			TrueMarkTransportCode transportCode,
			int codeId = 0)
		{
			return new TrueMarkCodeHistoryAggregation
			{
				Id = transportCode.Id,
				Code = transportCode.RawCode,
				Type = TransportCodeType,
				IsInvalid = transportCode.IsInvalid,
				ParentId = transportCode.ParentTransportCodeId,
				ParentType = transportCode.ParentTransportCodeId.HasValue
					? TransportCodeType
					: null,
				CodeId = codeId
			};
		}

		private void FillProductCodes(
			IUnitOfWork uow,
			IEnumerable<TrueMarkWaterIdentificationCode> codes,
			TrueMarkCodeHistoryData data)
		{
			var codeIds = codes.Select(x => x.Id).ToArray();

			if(!codeIds.Any())
			{
				return;
			}

			var productCodes = _trueMarkRepository.GetProductCodesByIdentificationCodeIds(
				uow,
				new HashSet<int>(codeIds),
				new HashSet<int>());

			if(!productCodes.Any())
			{
				return;
			}

			var routeListItemIds = productCodes
				.OfType<RouteListItemTrueMarkProductCode>()
				.Where(x => x.RouteListItemId.HasValue)
				.Select(x => x.RouteListItemId.Value)
				.Distinct()
				.ToArray();

			var carLoadDocumentItemIds = productCodes
				.OfType<CarLoadDocumentItemTrueMarkProductCode>()
				.Where(x => x.CarLoadDocumentItemId.HasValue)
				.Select(x => x.CarLoadDocumentItemId.Value)
				.Distinct()
				.ToArray();

			var selfDeliveryDocumentItemIds = productCodes
				.OfType<SelfDeliveryDocumentItemTrueMarkProductCode>()
				.Where(x => x.SelfDeliveryDocumentItemId.HasValue)
				.Select(x => x.SelfDeliveryDocumentItemId.Value)
				.Distinct()
				.ToArray();

			var routeLists = routeListItemIds.Any()
				? _routeListItemRepository.GetRouteListsByRouteListItemIds(uow, routeListItemIds)
				: new Dictionary<int, Vodovoz.Domain.Logistic.RouteList>();

			var carLoadDocumentIds = carLoadDocumentItemIds.Any()
				? _carLoadDocumentRepository.GetCarLoadDocumentIdsByItemIds(uow, carLoadDocumentItemIds)
				: new Dictionary<int, int>();

			var selfDeliveryDocuments = selfDeliveryDocumentItemIds.Any()
				? _selfDeliveryRepository.GetSelfDeliveryDocumentsByItemIds(uow, selfDeliveryDocumentItemIds)
				: new Dictionary<int, Vodovoz.Domain.Documents.SelfDeliveryDocument>();

			foreach(var productCode in productCodes
				.GroupBy(x => x.Id)
				.Select(x => x.First()))
			{
				var historyProductCode = new TrueMarkCodeHistoryProductCode
				{
					Id = productCode.Id,
					Type = GetProductCodeType(productCode),
					Status = productCode.SourceCodeStatus,
					Problem = productCode.Problem,
					SourceCode = productCode.SourceCode?.IdentificationCode,
					ResultCode = productCode.ResultCode?.IdentificationCode,
					LastModified = productCode.LastModified,
					CustomerEdoRequestId = productCode.CustomerEdoRequest?.Id,
					CustomerEdoRequestTime = productCode.CustomerEdoRequest?.Time,
					TaskId = productCode.CustomerEdoRequest?.Task?.Id
				};

				historyProductCode.OrderId = _trueMarkRepository.GetOrderIdByTrueMarkProductCode(uow, productCode);

				switch(productCode)
				{
					case RouteListItemTrueMarkProductCode routeListItemProductCode:
						historyProductCode.SourceDocumentType = TrueMarkCodeHistoryProductCodeDocumentType.RouteList;

						if(routeListItemProductCode.RouteListItemId.HasValue
							&& routeLists.TryGetValue(routeListItemProductCode.RouteListItemId.Value, out var routeList))
						{
							historyProductCode.SourceDocumentId = routeList.Id;
						}
						break;

					case CarLoadDocumentItemTrueMarkProductCode carLoadDocumentItemProductCode:
						historyProductCode.SourceDocumentType = TrueMarkCodeHistoryProductCodeDocumentType.CarLoadDocument;

						if(carLoadDocumentItemProductCode.CarLoadDocumentItemId.HasValue
							&& carLoadDocumentIds.TryGetValue(carLoadDocumentItemProductCode.CarLoadDocumentItemId.Value, out var carLoadDocumentId))
						{
							historyProductCode.SourceDocumentId = carLoadDocumentId;
						}
						break;

					case SelfDeliveryDocumentItemTrueMarkProductCode selfDeliveryProductCode:
						historyProductCode.SourceDocumentType = TrueMarkCodeHistoryProductCodeDocumentType.SelfDeliveryDocument;

						if(selfDeliveryProductCode.SelfDeliveryDocumentItemId.HasValue
							&& selfDeliveryDocuments.TryGetValue(selfDeliveryProductCode.SelfDeliveryDocumentItemId.Value, out var selfDeliveryDocument))
						{
							historyProductCode.SourceDocumentId = selfDeliveryDocument.Id;
						}
						break;
				}

				data.ProductCodes.Add(historyProductCode);
			}
		}

		private static string GetProductCodeType(TrueMarkProductCode productCode)
		{
			switch(productCode)
			{
				case RouteListItemTrueMarkProductCode _:
					return "Водитель";
				case CarLoadDocumentItemTrueMarkProductCode _:
					return "Склад";
				case SelfDeliveryDocumentItemTrueMarkProductCode _:
					return "Самовывоз";
				case ResentTrueMarkProductCode _:
					return "Переотправлен";
				case ManualTrueMarkProductCode _:
					return "Добавлен вручную";
				case AutoTrueMarkProductCode _:
					return "Из пула";
				default:
					return "Код товара";
			}
		}

		private void FillTasks(IUnitOfWork uow, TrueMarkCodeHistoryData data)
		{
			if(!data.ProductCodes.Any())
			{
				return;
			}

			var productCodeIds = data.ProductCodes.Select(x => x.Id).ToArray();

			var taskItems = _trueMarkCodeHistoryRepository.GetEdoTaskItemsByProductCodeIds(uow, productCodeIds);

			var taskIdsFromTaskItems = taskItems
				.Select(x => x.CustomerEdoTask.Id)
				.ToArray();

			var orderIdByProductCodeId = new Dictionary<int, int>();

			foreach(var productCode in data.ProductCodes.Where(x => x.OrderId.HasValue))
			{
				if(!orderIdByProductCodeId.ContainsKey(productCode.Id))
				{
					orderIdByProductCodeId.Add(productCode.Id, productCode.OrderId.Value);
				}
			}

			var orderIdByTaskId = new Dictionary<int, int>();

			foreach(var taskItem in taskItems)
			{
				if(orderIdByProductCodeId.TryGetValue(taskItem.ProductCode.Id, out var orderId))
				{
					orderIdByTaskId[taskItem.CustomerEdoTask.Id] = orderId;
				}
			}

			var taskIds = data.ProductCodes
				.Where(x => x.TaskId.HasValue)
				.Select(x => x.TaskId.Value)
				.Concat(taskIdsFromTaskItems)
				.Distinct()
				.ToArray();

			if(!taskIds.Any())
			{
				return;
			}

			var tasks = _trueMarkCodeHistoryRepository.GetTasksByIds(uow, taskIds);

			foreach(var task in tasks
				.GroupBy(x => x.Id)
				.Select(x => x.First()))
			{
				var orderId = (task as OrderEdoTask)?.FormalEdoRequest?.Order?.Id;

				if(!orderId.HasValue)
				{
					orderId = data.ProductCodes
						.Where(x => x.TaskId == task.Id && x.OrderId.HasValue)
						.Select(x => x.OrderId)
						.FirstOrDefault();
				}

				if(!orderId.HasValue
					&& orderIdByTaskId.TryGetValue(task.Id, out var orderIdFromTaskItem))
				{
					orderId = orderIdFromTaskItem;
				}

				data.Tasks.Add(new TrueMarkCodeHistoryTask
				{
					Id = task.Id,
					Type = task.TaskType,
					Status = task.Status,
					CreationTime = task.CreationTime,
					StartTime = task.StartTime,
					EndTime = task.EndTime,
					OrderId = orderId
				});
			}
		}

		private void FillOrders(IUnitOfWork uow, TrueMarkCodeHistoryData data)
		{
			var orderIds = data.ProductCodes
				.Where(x => x.OrderId.HasValue)
				.Select(x => x.OrderId.Value)
				.Concat(data.Tasks.Where(x => x.OrderId.HasValue).Select(x => x.OrderId.Value))
				.Distinct()
				.ToArray();

			if(!orderIds.Any())
			{
				return;
			}

			var orders = _orderRepository.GetOrders(uow, orderIds);

			foreach(var order in orders
				.GroupBy(x => x.Id)
				.Select(x => x.First()))
			{
				data.Orders.Add(new TrueMarkCodeHistoryOrder
				{
					Id = order.Id,
					DeliveryDate = order.DeliveryDate,
					OrderStatus = order.OrderStatus
				});
			}
		}

		private void FillDocumentFlows(IUnitOfWork uow, TrueMarkCodeHistoryData data)
		{
			var orderTaskIds = data.Tasks.Select(x => x.Id).Distinct().ToArray();

			if(!orderTaskIds.Any())
			{
				return;
			}

			var outgoingDocuments = _trueMarkCodeHistoryRepository.GetOutgoingDocumentsByTaskIds(uow, orderTaskIds);

			if(!outgoingDocuments.Any())
			{
				return;
			}

			var outgoingDocumentIds = outgoingDocuments.Select(x => x.Id).ToArray();

			var taxcomDocflows = new Dictionary<int, TaxcomDocflow>();

			foreach(var taxcomDocflow in _trueMarkCodeHistoryRepository
				.GetTaxcomDocflowsByDocumentIds(uow, outgoingDocumentIds))
			{
				if(!taxcomDocflows.TryGetValue(taxcomDocflow.EdoDocumentId, out var existingDocflow)
					|| existingDocflow.CreationTime < taxcomDocflow.CreationTime)
				{
					taxcomDocflows[taxcomDocflow.EdoDocumentId] = taxcomDocflow;
				}
			}

			var taskOrderIds = new Dictionary<int, int>();

			foreach(var task in data.Tasks.Where(x => x.OrderId.HasValue))
			{
				if(!taskOrderIds.ContainsKey(task.Id))
				{
					taskOrderIds.Add(task.Id, task.OrderId.Value);
				}
			}

			foreach(var outgoingDocument in outgoingDocuments
				.GroupBy(x => x.Id)
				.Select(x => x.First()))
			{
				taxcomDocflows.TryGetValue(outgoingDocument.Id, out var taxcomDocflow);

				data.DocumentFlows.Add(new TrueMarkCodeHistoryDocumentFlow
				{
					OutgoingDocumentId = outgoingDocument.Id,
					OrderId = taskOrderIds.TryGetValue(outgoingDocument.DocumentTaskId, out var orderId)
						? (int?)orderId
						: null,
					OrderTaskId = outgoingDocument.DocumentTaskId,
					EdoType = outgoingDocument.EdoType,
					DocumentType = outgoingDocument.DocumentType,
					Status = outgoingDocument.Status,
					CreationTime = outgoingDocument.CreationTime,
					SendTime = outgoingDocument.SendTime,
					AcceptTime = outgoingDocument.AcceptTime,
					DiscrepancyState = outgoingDocument.DiscrepancyState,
					TaxcomDocflowId = taxcomDocflow?.DocflowId,
					TaxcomDocflowStatus = taxcomDocflow?.DocFlowState,
					TaxcomStateChangeTime = taxcomDocflow?.StateChangeTime,
					IsReceived = taxcomDocflow?.IsReceived,
					ErrorMessage = taxcomDocflow?.ErrorMessage
				});
			}
		}
	}
}
