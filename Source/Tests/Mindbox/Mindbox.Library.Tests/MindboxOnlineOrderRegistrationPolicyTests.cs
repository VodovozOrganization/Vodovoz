using System;
using System.Collections.Generic;
using Mindbox.Library;
using Mindbox.Library.Services;
using Vodovoz.Core.Domain.Clients.Mindbox;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Domain.Orders;
using VodovozBusiness.Domain.Orders;
using Xunit;

namespace Mindbox.Library.Tests
{
	public sealed class MindboxOnlineOrderRegistrationPolicyTests
	{
		private sealed class TestOnlineOrderItem : OnlineOrderItem
		{
			public TestOnlineOrderItem(int bonusesWrittenOff, decimal currentSum)
			{
				BonusesWrittenOff = bonusesWrittenOff;
				CurrentSum = currentSum;
			}
		}

		private sealed class TestOnlineOrderPromoSet : OnlineOrderPromoSet
		{
			public TestOnlineOrderPromoSet(int bonusesWrittenOff)
			{
				BonusesWrittenOff = bonusesWrittenOff;
			}
		}

		private sealed class TestErpOrderItem : OrderItem
		{
			public TestErpOrderItem(Order order)
			{
				Order = order;
			}
		}

		[Fact]
		public void ResetBonuses_ZeroesBonuses_AndRestoresSumsWithoutBonusDiscount()
		{
			var onlineOrder = new OnlineOrderV2
			{
				OnlineOrderSum = 800m,
				BonusesWrittenOff = 200,
				BonusesToEarn = 100,
				MindboxTransactionId = Guid.NewGuid(),
				MindboxOrderId = 555,
				MindboxStatus = MindboxCounterpartyOutboxStatus.Sent,
				MindboxAttempts = 4,
				MindboxLastError = "error",
				AwaitingClientSince = DateTime.UtcNow
			};
			onlineOrder.OnlineOrderItems.Add(new TestOnlineOrderItem(120, 480m));
			onlineOrder.OnlineOrderItems.Add(new TestOnlineOrderItem(80, 320m));
			onlineOrder.OnlineOrderItems.Add(new TestOnlineOrderItem(0, 300m));
			onlineOrder.PromoSets.Add(new TestOnlineOrderPromoSet(50));

			Assert.True(onlineOrder.IsAwaitingClient);

			MindboxOnlineOrderRegistrationPolicy.ResetBonuses(onlineOrder);

			Assert.Equal(1000m, onlineOrder.OnlineOrderSum);
			Assert.Equal(0, onlineOrder.BonusesWrittenOff);
			Assert.Null(onlineOrder.BonusesToEarn);
			Assert.Null(onlineOrder.MindboxTransactionId);
			Assert.Null(onlineOrder.MindboxOrderId);
			Assert.Equal(MindboxCounterpartyOutboxStatus.Unknown, onlineOrder.MindboxStatus);
			Assert.Equal(0, onlineOrder.MindboxAttempts);
			Assert.Null(onlineOrder.MindboxLastError);
			Assert.False(onlineOrder.IsAwaitingClient);
			Assert.Null(onlineOrder.AwaitingClientSince);
			Assert.Equal(600m, onlineOrder.OnlineOrderItems[0].CurrentSum);
			Assert.Equal(400m, onlineOrder.OnlineOrderItems[1].CurrentSum);
			Assert.Equal(300m, onlineOrder.OnlineOrderItems[2].CurrentSum);

			foreach(var item in onlineOrder.OnlineOrderItems)
			{
				Assert.Equal(0, item.BonusesWrittenOff);
			}

			Assert.Equal(0, Assert.Single(onlineOrder.PromoSets).BonusesWrittenOff);
		}

		[Fact]
		public void CanResumeBonusRegistration_RequiresActiveNewOrderWithBonusesAndWithoutErpOrders()
		{
			var onlineOrder = new OnlineOrderV2
			{
				OnlineOrderStatus = OnlineOrderStatus.New,
				BonusesWrittenOff = 200,
				Orders = new List<Order>()
			};

			Assert.True(MindboxOnlineOrderRegistrationPolicy.CanResumeBonusRegistration(onlineOrder, 200));
			Assert.False(MindboxOnlineOrderRegistrationPolicy.CanResumeBonusRegistration(onlineOrder, 0));

			onlineOrder.OnlineOrderStatus = OnlineOrderStatus.OrderPerformed;
			Assert.False(MindboxOnlineOrderRegistrationPolicy.CanResumeBonusRegistration(onlineOrder, 200));

			onlineOrder.OnlineOrderStatus = OnlineOrderStatus.New;
			onlineOrder.BonusesWrittenOff = 0;
			Assert.False(MindboxOnlineOrderRegistrationPolicy.CanResumeBonusRegistration(onlineOrder, 200));

			onlineOrder.BonusesWrittenOff = 200;
			onlineOrder.Orders.Add(new Order());
			Assert.False(MindboxOnlineOrderRegistrationPolicy.CanResumeBonusRegistration(onlineOrder, 200));

			onlineOrder.MindboxTransactionId = Guid.NewGuid();
			onlineOrder.MindboxStatus = MindboxCounterpartyOutboxStatus.Error;
			Assert.True(MindboxOnlineOrderRegistrationPolicy.CanResumeBonusRegistration(onlineOrder, 200));
		}

		[Fact]
		public void CanResumeWithoutBonuses_RequiresZeroRequestAndUnconfirmedActiveBonuses()
		{
			var onlineOrder = new OnlineOrderV2
			{
				OnlineOrderStatus = OnlineOrderStatus.New,
				BonusesWrittenOff = 200,
				MindboxTransactionId = Guid.NewGuid(),
				MindboxStatus = MindboxCounterpartyOutboxStatus.Error
			};

			Assert.True(MindboxOnlineOrderRegistrationPolicy.CanResumeWithoutBonuses(onlineOrder, 0));
			Assert.False(MindboxOnlineOrderRegistrationPolicy.CanResumeWithoutBonuses(onlineOrder, 200));

			onlineOrder.MindboxStatus = MindboxCounterpartyOutboxStatus.Sent;
			Assert.False(MindboxOnlineOrderRegistrationPolicy.CanResumeWithoutBonuses(onlineOrder, 0));

			onlineOrder.MindboxStatus = MindboxCounterpartyOutboxStatus.Error;
			onlineOrder.OnlineOrderStatus = OnlineOrderStatus.Canceled;
			Assert.False(MindboxOnlineOrderRegistrationPolicy.CanResumeWithoutBonuses(onlineOrder, 0));

			onlineOrder.OnlineOrderStatus = OnlineOrderStatus.New;
			onlineOrder.BonusesWrittenOff = 0;
			Assert.False(MindboxOnlineOrderRegistrationPolicy.CanResumeWithoutBonuses(onlineOrder, 0));
		}

		[Fact]
		public void CanAutoCancelAwaitingClientOrder_OnlyForUnpaidOrderWithoutErpOrders()
		{
			var onlineOrder = new OnlineOrderV2
			{
				OnlineOrderPaymentStatus = OnlineOrderPaymentStatus.UnPaid,
				Orders = new List<Order>()
			};

			Assert.True(MindboxOnlineOrderRegistrationPolicy.CanAutoCancelAwaitingClientOrder(onlineOrder));

			onlineOrder.Orders.Add(new Order());
			Assert.False(MindboxOnlineOrderRegistrationPolicy.CanAutoCancelAwaitingClientOrder(onlineOrder));

			onlineOrder.Orders.Clear();
			onlineOrder.OnlineOrderPaymentStatus = OnlineOrderPaymentStatus.Paid;
			Assert.False(MindboxOnlineOrderRegistrationPolicy.CanAutoCancelAwaitingClientOrder(onlineOrder));

			Assert.False(MindboxOnlineOrderRegistrationPolicy.CanAutoCancelAwaitingClientOrder(null));
		}

		[Fact]
		public void ApplyConfirmedBonusesToLinkedOrders_SetsAllocatedBonusesOnActiveErpOrderItem()
		{
			var onlineOrder = new OnlineOrderV2
			{
				BonusesWrittenOff = 200,
				MindboxTransactionId = Guid.NewGuid(),
				MindboxStatus = MindboxCounterpartyOutboxStatus.Sent
			};
			var erpOrder = new Order();
			var erpOrderItem = new TestErpOrderItem(erpOrder);
			var onlineOrderItem = new TestOnlineOrderItem(200, 1000m);
			erpOrderItem.MindboxAllocations.Add(new OnlineOrderItemOrderItem
			{
				OnlineOrderItem = onlineOrderItem,
				OrderItem = erpOrderItem,
				MindboxLineId = "1",
				Quantity = 1m,
				BonusesWrittenOff = 200
			});
			erpOrder.OrderItems.Add(erpOrderItem);
			onlineOrder.Orders = new List<Order> { erpOrder };

			var changed = MindboxOnlineOrderRegistrationPolicy.ApplyConfirmedBonusesToLinkedOrders(onlineOrder);

			Assert.True(changed);
			Assert.Equal(200, erpOrderItem.BonusesWrittenOff);
		}

		[Fact]
		public void ApplyConfirmedBonusesToLinkedOrders_DoesNothingBeforeConfirmation()
		{
			var onlineOrder = new OnlineOrderV2
			{
				BonusesWrittenOff = 200,
				MindboxTransactionId = Guid.NewGuid(),
				MindboxStatus = MindboxCounterpartyOutboxStatus.Error
			};
			var erpOrder = new Order();
			var erpOrderItem = new TestErpOrderItem(erpOrder);
			erpOrderItem.MindboxAllocations.Add(new OnlineOrderItemOrderItem
			{
				OnlineOrderItem = new TestOnlineOrderItem(200, 1000m),
				OrderItem = erpOrderItem,
				MindboxLineId = "1",
				Quantity = 1m,
				BonusesWrittenOff = 200
			});
			erpOrder.OrderItems.Add(erpOrderItem);
			onlineOrder.Orders = new List<Order> { erpOrder };

			Assert.False(onlineOrder.AreBonusesWrittenOffConfirmed);
			Assert.False(MindboxOnlineOrderRegistrationPolicy.ApplyConfirmedBonusesToLinkedOrders(onlineOrder));
			Assert.Equal(0, erpOrderItem.BonusesWrittenOff);
		}

		[Fact]
		public void IsCancellationConfirmed_AcceptsSuccessAndAlreadyProcessedTransaction()
		{
			Assert.False(MindboxOnlineOrderRegistrationPolicy.IsCancellationConfirmed(null));
			Assert.True(MindboxOnlineOrderRegistrationPolicy.IsCancellationConfirmed(
				MindboxOperationResult.Success(200, "Success", 10, "{}")));
			Assert.True(MindboxOnlineOrderRegistrationPolicy.IsCancellationConfirmed(
				MindboxOperationResult.Create(
					MindboxSendOutcome.Success,
					200,
					nameof(MindboxResponseStatus.TransactionAlreadyProcessed),
					null,
					null,
					10,
					"{}")));
			Assert.False(MindboxOnlineOrderRegistrationPolicy.IsCancellationConfirmed(
				MindboxOperationResult.Create(
					MindboxSendOutcome.TransientError,
					503,
					"ServiceUnavailable",
					"error",
					null,
					10,
					"{}")));
		}
	}
}
