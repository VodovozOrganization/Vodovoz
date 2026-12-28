using System;
using System.Collections.Generic;
using System.Linq;
using Mindbox.Library.Contracts;
using Mindbox.Library.Mapping;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Domain.Goods;
using Vodovoz.Domain.Orders;
using Vodovoz.Settings.Database.Mindbox;
using Vodovoz.Settings.Nomenclature;
using VodovozBusiness.Domain.Orders;
using VodovozBusiness.Converters;
using VodovozBusiness.Extensions;

namespace Mindbox.Library.Services
{
	/// <inheritdoc />
	public sealed class MindboxOnlineOrderStateBuilder : IMindboxOnlineOrderStateBuilder
	{
		private static readonly IExternalOrderStatusConverter OrderStatusConverter = new ExternalOrderStatusConverter();

		private readonly IMindboxSettings _settings;
		private readonly INomenclatureSettings _nomenclatureSettings;

		public MindboxOnlineOrderStateBuilder(
			IMindboxSettings settings,
			INomenclatureSettings nomenclatureSettings)
		{
			_settings = settings ?? throw new ArgumentNullException(nameof(settings));
			_nomenclatureSettings = nomenclatureSettings ?? throw new ArgumentNullException(nameof(nomenclatureSettings));
		}

		/// <summary>
		/// Собирает текущее состояние заказа
		/// </summary>
		/// <param name="onlineOrder">Онлайн-заказ ERP</param>
		/// <returns>Текущее состояние заказа</returns>
		public MindboxOnlineOrderState BuildState(OnlineOrder onlineOrder)
		{
			if(onlineOrder is null)
			{
				throw new ArgumentNullException(nameof(onlineOrder));
			}

			var linkedOrders = onlineOrder.Orders?
				.Where(order => order != null)
				.ToList() ?? new List<Order>();

			if(linkedOrders.Count > 1)
			{
				return BuildStateFromErpOrders(onlineOrder, linkedOrders);
			}

			var sourceOrder = GetSourceOrder(onlineOrder);

			if(sourceOrder != null)
			{
				return BuildStateFromErpOrder(onlineOrder, sourceOrder);
			}

			var undeliveryStatuses = OrderEntity.GetUndeliveryStatuses();
			var nonCanceledUndeliveryOrder = linkedOrders
				.Where(order => order.OrderStatus != OrderStatus.Canceled
					&& undeliveryStatuses.Contains(order.OrderStatus))
				.OrderByDescending(order => order.Id)
				.FirstOrDefault();

			if(nonCanceledUndeliveryOrder != null)
			{
				return BuildStateFromErpOrder(onlineOrder, nonCanceledUndeliveryOrder);
			}

			var status = ResolveStatus(onlineOrder);
			var lines = new List<MindboxOnlineOrderStateLine>();
			var lineNumber = 0;
			var bonusesWrittenOff = 0;

			foreach(var item in onlineOrder.OnlineOrderItems.OrderBy(item => item.Id))
			{
				if(IsDeliveryItem(item.NomenclatureId))
				{
					continue;
				}

				var product = BuildProductId(item.PromoSet, item.Nomenclature);

				if(product is null)
				{
					continue;
				}

				lineNumber++;

				lines.Add(new MindboxOnlineOrderStateLine
				{
					LineId = item.Id.ToString(),
					LineNumber = lineNumber,
					ProductId = product,
					Quantity = item.Count,
					BasePricePerItem = item.PriceWithoutBonuses
						?? (item.Count == 0
							? 0
							: Math.Round((item.CurrentSum + item.BonusesWrittenOff) / item.Count, 2)),
					BonusesWrittenOff = item.BonusesWrittenOff,
					Status = status
				});

				bonusesWrittenOff += item.BonusesWrittenOff;
			}

			if(onlineOrder is OnlineOrderV2 onlineOrderV2)
			{
				foreach(var promoSet in onlineOrderV2.PromoSets.OrderBy(promoSet => promoSet.Id))
				{
					if(promoSet.PromoSet is null)
					{
						continue;
					}

					lineNumber++;

					lines.Add(new MindboxOnlineOrderStateLine
					{
						LineId = promoSet.Id.ToString(),
						LineNumber = lineNumber,
						ProductId = MindboxItemIdBuilder.Build(promoSet.PromoSet),
						Quantity = promoSet.Count,
						BasePricePerItem = promoSet.Price,
						BonusesWrittenOff = promoSet.BonusesWrittenOff,
						Status = status
					});

					bonusesWrittenOff += promoSet.BonusesWrittenOff;
				}
			}

			return new MindboxOnlineOrderState
			{
				OnlineOrderId = onlineOrder.Id,
				Status = status,
				DeliveryCost = onlineOrder.OnlineOrderItems
					.Where(item => IsDeliveryItem(item.NomenclatureId))
					.Sum(item => item.CurrentSum),
				TotalPrice = onlineOrder.OnlineOrderSum + onlineOrder.BonusesWrittenOff,
				BonusesWrittenOff = bonusesWrittenOff,
				BonusesToEarn = onlineOrder.BonusesToEarn,
				Lines = lines
			};
		}

		private static Order GetSourceOrder(OnlineOrder onlineOrder)
		{
			if(onlineOrder.Orders is null || onlineOrder.Orders.Count == 0)
			{
				return null;
			}

			var undeliveryStatuses = OrderEntity.GetUndeliveryStatuses();

			return onlineOrder.Orders
				.Where(order => order != null && !undeliveryStatuses.Contains(order.OrderStatus))
				.OrderByDescending(order => order.Id)
				.FirstOrDefault();
		}

		private MindboxOnlineOrderState BuildStateFromErpOrders(OnlineOrder onlineOrder, IReadOnlyCollection<Order> orders)
		{
			var sourceOrder = GetSourceOrder(onlineOrder)
				?? orders.OrderByDescending(order => order.Id).First();
			var lines = new List<MindboxOnlineOrderStateLine>();
			var lineNumber = 0;
			var bonusesWrittenOff = 0;

			foreach(var order in orders.OrderBy(order => order.Id))
			{
				var orderStatus = ResolveStatus(order);

				foreach(var item in order.OrderItems.OrderBy(item => item.Id))
				{
					AddOrderItemLines(
						item,
						orderStatus,
						lines,
						ref lineNumber,
						ref bonusesWrittenOff);
				}
			}

			var allCanceled = orders.All(order => order.OrderStatus == OrderStatus.Canceled);

			return new MindboxOnlineOrderState
			{
				OnlineOrderId = onlineOrder.Id,
				Status = allCanceled
					? MindboxOrderLineStatus.Canceled
					: ResolveStatus(sourceOrder),
				DeliveryCost = orders
					.SelectMany(order => order.OrderItems)
					.Where(item => IsDeliveryItem(item.Nomenclature?.Id))
					.Sum(item => item.ActualSum),
				TotalPrice = orders.Sum(order => order.OrderSum
					+ order.OrderItems.Sum(GetBonusesWrittenOff)),
				BonusesWrittenOff = bonusesWrittenOff,
				BonusesToEarn = onlineOrder.BonusesToEarn,
				Lines = lines
			};
		}

		private MindboxOnlineOrderState BuildStateFromErpOrder(OnlineOrder onlineOrder, Order order)
		{
			var status = ResolveStatus(order);
			var lines = new List<MindboxOnlineOrderStateLine>();
			var lineNumber = 0;
			var bonusesWrittenOff = 0;

			foreach(var item in order.OrderItems.OrderBy(item => item.Id))
			{
				AddOrderItemLines(
					item,
					status,
					lines,
					ref lineNumber,
					ref bonusesWrittenOff);
			}

			return new MindboxOnlineOrderState
			{
				OnlineOrderId = onlineOrder.Id,
				Status = status,
				DeliveryCost = order.OrderItems
					.Where(item => IsDeliveryItem(item.Nomenclature?.Id))
					.Sum(item => item.ActualSum),
				TotalPrice = order.OrderSum
					+ order.OrderItems.Sum(GetBonusesWrittenOff),
				BonusesWrittenOff = bonusesWrittenOff,
				BonusesToEarn = onlineOrder.BonusesToEarn,
				Lines = lines
			};
		}

		/// <summary>
		/// Возвращает статус позиций заказа по настройкам маппинга
		/// </summary>
		/// <param name="onlineOrder">Онлайн-заказ ERP</param>
		/// <returns>Статус позиций в терминах Mindbox</returns>
		public MindboxOrderLineStatus ResolveStatus(OnlineOrder onlineOrder)
		{
			if(onlineOrder is null)
			{
				throw new ArgumentNullException(nameof(onlineOrder));
			}

			var sourceOrder = GetSourceOrder(onlineOrder);

			if(sourceOrder != null)
			{
				return ResolveStatus(OrderStatusConverter.ConvertOrderStatus(sourceOrder.OrderStatus));
			}

			return ResolveStatus(onlineOrder.GetExternalOrderStatus());
		}

		/// <summary>
		/// Собирает запрос создания/обновления состава
		/// </summary>
		/// <param name="onlineOrder">Онлайн-заказ ERP</param>
		/// <param name="state">Состояние заказа для отправки</param>
		/// <returns>Запрос операции CreateAuthorizedLoyaltyOrder</returns>
		public MindboxLoyaltyOrderRequest BuildCreateRequest(OnlineOrder onlineOrder, MindboxOnlineOrderState state)
		{
			if(onlineOrder is null)
			{
				throw new ArgumentNullException(nameof(onlineOrder));
			}

			if(state is null)
			{
				throw new ArgumentNullException(nameof(state));
			}

			var balanceTypeIds = new Dictionary<string, string>(StringComparer.Ordinal);

			if(!string.IsNullOrWhiteSpace(_settings.BonusBalanceSystemName))
			{
				balanceTypeIds["systemName"] = _settings.BonusBalanceSystemName;
			}

			return new MindboxLoyaltyOrderRequest
			{
				Customer = new MindboxLoyaltyOrderCustomer
				{
					Ids = MindboxIdentifierBuilder.BuildCustomerIds(_settings, onlineOrder.CounterpartyId ?? 0)
				},
				Order = new MindboxLoyaltyOrder
				{
					Ids = MindboxIdentifierBuilder.BuildOrderIds(_settings, onlineOrder.Id),
					DeliveryCost = state.DeliveryCost,
					TotalPrice = state.TotalPrice - state.BonusesWrittenOff,
					BonusPoints = new List<MindboxAuthorizedCartBonusPoint>
					{
						new MindboxAuthorizedCartBonusPoint
						{
							Amount = state.BonusesWrittenOff,
							BalanceType = new MindboxAuthorizedCartBalanceType
							{
								Ids = balanceTypeIds
							}
						}
					},
					Lines = state.Lines
						.Select(line => new MindboxLoyaltyOrderLine
						{
							LineId = line.LineId,
							LineNumber = line.LineNumber,
							Product = new MindboxProduct
							{
								Ids = new Dictionary<string, string>(StringComparer.Ordinal)
								{
									[_settings.BonusItemIdName] = line.ProductId
								}
							},
							Quantity = line.Quantity,
							QuantityType = "int",
							BasePricePerItem = line.BasePricePerItem,
							Status = new MindboxLoyaltyOrderLineStatus
							{
								Ids = new MindboxLoyaltyOrderLineStatusIds
								{
									ExternalId = line.Status.ToString()
								}
							}
						})
						.ToList()
				}
			};
		}

		/// <summary>
		/// Собирает запрос смены статуса позиций
		/// </summary>
		/// <param name="onlineOrder">Онлайн-заказ ERP</param>
		/// <param name="state">Текущее состояние заказа</param>
		/// <param name="changedLines">Позиции, у которых изменился статус</param>
		/// <param name="newStatus">Новый статус позиций</param>
		/// <param name="updateAllLines">Признак смены статуса всех позиций</param>
		/// <returns>Запрос операции изменения статуса позиций</returns>
		public MindboxOrderLinesStatusRequest BuildStatusRequest(
			OnlineOrder onlineOrder,
			MindboxOnlineOrderState state,
			IReadOnlyCollection<MindboxOnlineOrderStateLine> changedLines,
			MindboxOrderLineStatus? newStatus,
			bool updateAllLines)
		{
			if(onlineOrder is null)
			{
				throw new ArgumentNullException(nameof(onlineOrder));
			}

			if(state is null)
			{
				throw new ArgumentNullException(nameof(state));
			}

			var order = new MindboxOrderLinesStatusOrder
			{
				Ids = MindboxIdentifierBuilder.BuildOrderIds(_settings, onlineOrder.Id)
			};

			if(updateAllLines)
			{
				return new MindboxOrderLinesStatusRequest
				{
					ExecutionDateTimeUtc = DateTime.UtcNow,
					OrderLinesStatus = newStatus?.ToString(),
					Order = order
				};
			}

			order.Lines = (changedLines ?? Array.Empty<MindboxOnlineOrderStateLine>())
				.Select(line => new MindboxOrderLinesStatusLine
				{
					LineId = line.LineId,
					Quantity = line.Quantity,
					Status = (newStatus ?? line.Status).ToString()
				})
				.ToList();

			return new MindboxOrderLinesStatusRequest
			{
				ExecutionDateTimeUtc = DateTime.UtcNow,
				Order = order
			};
		}

		private string BuildProductId(PromotionalSet promoSet, Nomenclature nomenclature)
		{
			if(promoSet != null && promoSet.Id > 0)
			{
				return MindboxItemIdBuilder.Build(promoSet);
			}

			if(nomenclature != null && nomenclature.Id > 0)
			{
				return MindboxItemIdBuilder.Build(nomenclature);
			}

			return null;
		}

		private void AddOrderItemLines(
			OrderItem item,
			MindboxOrderLineStatus status,
			ICollection<MindboxOnlineOrderStateLine> lines,
			ref int lineNumber,
			ref int bonusesWrittenOff)
		{
			if(IsDeliveryItem(item.Nomenclature?.Id))
			{
				return;
			}

			var product = BuildProductId(item.PromoSet, item.Nomenclature);

			if(product is null)
			{
				return;
			}

			var allocations = item.MindboxAllocations?
				.Where(allocation => allocation != null)
				.ToList() ?? new List<OnlineOrderItemOrderItem>();

			if(allocations.Count == 0)
			{
				lineNumber++;
				var quantity = item.CurrentCount;

				lines.Add(new MindboxOnlineOrderStateLine
				{
					LineId = GetMindboxLineId(item),
					LineNumber = lineNumber,
					ProductId = product,
					Quantity = quantity,
					BasePricePerItem = quantity == 0
						? 0
						: Math.Round(item.Sum / quantity, 2),
					BonusesWrittenOff = item.BonusesWrittenOff,
					Status = status
				});

				bonusesWrittenOff += item.BonusesWrittenOff;
				return;
			}

			var totalBonuses = allocations.Sum(allocation => allocation.BonusesWrittenOff);
			var totalQuantity = item.CurrentCount;
			var basePricePerItem = totalQuantity == 0
				? 0
				: Math.Round(item.Sum / totalQuantity, 2);

			var allocationLines = allocations
				.GroupBy(
					allocation => GetMindboxLineId(item, allocation),
					StringComparer.Ordinal)
				.Select(group => new
				{
					LineId = group.Key,
					Quantity = group.Sum(allocation => allocation.Quantity),
					BonusesWrittenOff = group.Sum(allocation => allocation.BonusesWrittenOff)
				});

			foreach(var allocationLine in allocationLines)
			{
				lineNumber++;

				lines.Add(new MindboxOnlineOrderStateLine
				{
					LineId = allocationLine.LineId,
					LineNumber = lineNumber,
					ProductId = product,
					Quantity = allocationLine.Quantity,
					BasePricePerItem = basePricePerItem,
					BonusesWrittenOff = allocationLine.BonusesWrittenOff,
					Status = status
				});

				bonusesWrittenOff += allocationLine.BonusesWrittenOff;
			}
		}

		private static string GetMindboxLineId(
			OrderItem item,
			OnlineOrderItemOrderItem allocation)
		{
			if(allocation != null && !string.IsNullOrWhiteSpace(allocation.MindboxLineId))
			{
				return allocation.MindboxLineId;
			}

			return GetMindboxLineId(item);
		}

		private static string GetMindboxLineId(OrderItem item)
		{
			var allocation = item.MindboxAllocations?.FirstOrDefault();

			if(allocation != null && !string.IsNullOrWhiteSpace(allocation.MindboxLineId))
			{
				return allocation.MindboxLineId;
			}

			if(!string.IsNullOrWhiteSpace(item.MindboxLineId))
			{
				return item.MindboxLineId;
			}

			return $"o{item.Id}";
		}

		private static int GetBonusesWrittenOff(OrderItem item)
		{
			var allocations = item.MindboxAllocations?
				.Where(allocation => allocation != null)
				.ToList();

			return allocations != null && allocations.Count > 0
				? allocations.Sum(allocation => allocation.BonusesWrittenOff)
				: item.BonusesWrittenOff;
		}

		private MindboxOrderLineStatus ResolveStatus(Order order)
		{
			return ResolveStatus(OrderStatusConverter.ConvertOrderStatus(order.OrderStatus));
		}

		private static MindboxOrderLineStatus ResolveStatus(ExternalOrderStatus externalStatus)
		{
			switch(externalStatus)
			{
				case ExternalOrderStatus.OrderPerformed:
					return MindboxOrderLineStatus.Created;
				case ExternalOrderStatus.WaitingForPayment:
					return MindboxOrderLineStatus.WaitingForPayment;
				case ExternalOrderStatus.OrderCollecting:
					return MindboxOrderLineStatus.OrderCollecting;
				case ExternalOrderStatus.OrderDelivering:
					return MindboxOrderLineStatus.OrderDelivering;
				case ExternalOrderStatus.OrderCompleted:
					return MindboxOrderLineStatus.OrderCompleted;
				case ExternalOrderStatus.Canceled:
					return MindboxOrderLineStatus.Canceled;
				default:
					return MindboxOrderLineStatus.Created;
			}
		}

		private bool IsDeliveryItem(int? nomenclatureId)
		{
			if(nomenclatureId is null)
			{
				return false;
			}

			return nomenclatureId == _nomenclatureSettings.PaidDeliveryNomenclatureId
				|| nomenclatureId == _nomenclatureSettings.FastDeliveryNomenclatureId
				|| _nomenclatureSettings.PaidDeliveriesNomenclaturesIds?.Contains(nomenclatureId.Value) == true;
		}

	}
}
