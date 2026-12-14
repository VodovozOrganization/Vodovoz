using NSubstitute;
using NSubstitute.ReturnsExtensions;
using NUnit.Framework;
using QS.Dialog;
using QS.DomainModel.UoW;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Vodovoz.Controllers;
using Vodovoz.Core.Application.Orders.Services;
using Vodovoz.Core.Domain.Contacts;
using Vodovoz.Core.Domain.Goods;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Core.Domain.Permissions;
using Vodovoz.Core.Domain.Results;
using Vodovoz.Core.Domain.Sale;
using Vodovoz.Domain.Client;
using Vodovoz.Domain.Contacts;
using Vodovoz.Domain.Documents;
using Vodovoz.Domain.FastPayments;
using Vodovoz.Domain.Goods;
using Vodovoz.Domain.Logistic;
using Vodovoz.Domain.Operations;
using Vodovoz.Domain.Organizations;
using Vodovoz.Domain.Orders;
using Vodovoz.Domain.Service;
using Vodovoz.EntityRepositories.Cash;
using Vodovoz.EntityRepositories.FastPayments;
using Vodovoz.EntityRepositories.Logistic;
using Vodovoz.EntityRepositories.Orders;
using Vodovoz.EntityRepositories.Store;
using CustomerNotifications.Contracts;
using Notifications.Infrastructure;
using Vodovoz.Settings.Nomenclature;
using VodovozBusiness.Controllers;
using VodovozBusiness.Domain.Contacts;
using VodovozBusiness.Domain.Orders;
using VodovozBusiness.Services.Orders;

namespace VodovozBusinessTests.Domain.Orders
{
	[TestFixture()]
	public class OrderTests
	{
		private static IOrderContractUpdater _contractUpdater;
		private static IOrderSaleHandler _saleHandler;
		private static IOrderDiscountsController _discountsController;
		private static IGoodsPriceCalculator _priceCalculator;
		
		[SetUp]
		public void Init()
		{
			_contractUpdater = Substitute.For<IOrderContractUpdater>();
			_saleHandler = Substitute.For<IOrderSaleHandler>();
			_discountsController = Substitute.For<IOrderDiscountsController>();
			_priceCalculator = Substitute.For<IGoodsPriceCalculator>();
		}
		
		[TestCase(OrderStatus.Closed, true, false, true, false)]
		[TestCase(OrderStatus.Closed, false, false, true, false)]
		[TestCase(OrderStatus.NewOrder, true, false, true, true)]
		[TestCase(OrderStatus.Accepted, true, false, true, true)]
		[TestCase(OrderStatus.Accepted, true, true, true, false)]
		[TestCase(OrderStatus.Accepted, true, false, false, false)]
		public void SaveEntity_UpdatesContractOnlyWhenNeeded(
			OrderStatus status, bool hasContract, bool loadedFrom1C, bool needUpdateContract, bool expectUpdate)
		{
			var uow = Substitute.For<IUnitOfWork>();
			var contract = hasContract ? new CounterpartyContract() : null;
			var order = new Order
			{
				Id = 1,
				UoW = uow,
				OrderStatus = status,
				Contract = contract,
				Code1c = loadedFrom1C ? "1C-order" : null,
				TareNonReturnReason = new NonReturnReason(),
				Comment = "Updated comment"
			};
			var dailyNumberController = Substitute.For<Vodovoz.Domain.IOrderDailyNumberController>();
			var paymentController = Substitute.For<IPaymentFromBankClientController>();

			order.SaveEntity(uow, _contractUpdater, null, dailyNumberController, paymentController, needUpdateContract);

			_contractUpdater.Received(expectUpdate ? 1 : 0).UpdateContract(uow, order);
			Assert.That(order.Contract, Is.SameAs(contract));
			Assert.That(order.Comment, Is.EqualTo("Updated comment"));
			uow.Received(1).Save(order);
		}

		#region OrderItemsPacks

		private static Order ForfeitWaterAndEmptyBottles(
			Order order,
			int waterCount,
			int forfeitCount,
			int emptyBottlesCount = 0)
		{
			Nomenclature forfeitNomenclature = Substitute.For<Nomenclature>();
			forfeitNomenclature.Category.Returns(NomenclatureCategory.bottle);
			forfeitNomenclature.Id.Returns(33);

			Nomenclature emptyBottleNomenclature = Substitute.For<Nomenclature>();
			emptyBottleNomenclature.Category.Returns(NomenclatureCategory.bottle);

			Nomenclature waterNomenclature = Substitute.For<Nomenclature>();
			waterNomenclature.Category.Returns(NomenclatureCategory.water);
			waterNomenclature.IsDisposableTare.Returns(false);

			order.AddNomenclature(
				order.UoW,
				_contractUpdater,
				_saleHandler,
				_priceCalculator,
				NewOrderSaleItem.Create(forfeitNomenclature, forfeitCount)
				);
			
			order.AddNomenclature(
				order.UoW,
				_contractUpdater,
				_saleHandler,
				_priceCalculator,
				NewOrderSaleItem.Create(emptyBottleNomenclature, emptyBottlesCount)
				);
			
			order.AddNomenclature(
				order.UoW,
				_contractUpdater,
				_saleHandler,
				_priceCalculator,
				NewOrderSaleItem.Create(waterNomenclature, waterCount)
				);

			return order;
		}

		private static Order OrderItemsWithPriceAndCount(
			Order order,
			Nomenclature nomenclature,
			params (int ActualCount, int Price)[] countAndPrice)
		{
			foreach(var i in countAndPrice)
			{
				order.AddNomenclature(order.UoW, _contractUpdater, _saleHandler, _priceCalculator, NewOrderSaleItem.Create(nomenclature, 0));
				var item = order.OrderItems.LastOrDefault();
				_saleHandler.SetPrice(item, (SaleItemPriceType.General, i.Price));
				_saleHandler.SetActualCount(item, i.ActualCount);
			}

			return order;
		}

		#endregion OrderItemsPacks

		#region OrderCreations

		private Order CreateTestOrderWithEquipmentRefundAndRecivedDeposit()
		{
			var testOrder = CreateTestOrder();
			
			var depositNomenclature = Substitute.For<Nomenclature>();
			depositNomenclature.TypeOfDepositCategory.Returns(TypeOfDepositCategory.EquipmentDeposit);
			//OrderItem recivedDepositOrderItem = new OrderItem {
			//	Nomenclature = depositNomenclature,
			//	ActualCount = 2,
			//	Count = 3,
			//	Price = 150m,
			//};

			testOrder.AddNomenclature(testOrder.UoW, _contractUpdater, _saleHandler, _priceCalculator, NewOrderSaleItem.Create(depositNomenclature, 3));

			var item = testOrder.OrderItems.LastOrDefault();

			_saleHandler.SetActualCount(item, 2);
			_saleHandler.SetPrice(item, (SaleItemPriceType.General, 150m));

			//testOrder.OrderItems.Add(recivedDepositOrderItem);

			OrderDepositItem refundOrderDepositItem = new OrderDepositItem {
				ActualCount = 3,
				Count = 4,
				Deposit = 500m,
				DepositType = DepositType.Equipment
			};
			testOrder.OrderDepositItems.Add(refundOrderDepositItem);

			return testOrder;
		}

		private Order CreateTestOrderWithBottleRefundAndRecivedDeposit()
		{
			var testOrder = CreateTestOrder();

			var depositNomenclature = Substitute.For<Nomenclature>();
			depositNomenclature.TypeOfDepositCategory.Returns(TypeOfDepositCategory.BottleDeposit);

			//OrderItem recivedDepositOrderItem = new OrderItem {
			//	Nomenclature = depositNomenclature,
			//	ActualCount = 2,
			//	Count = 3,
			//	Price = 322,
			//};

			testOrder.AddNomenclature(testOrder.UoW, _contractUpdater, _saleHandler, _priceCalculator, NewOrderSaleItem.Create(depositNomenclature, 3));
			var item = testOrder.OrderItems.LastOrDefault();
			_saleHandler.SetPrice(item, (SaleItemPriceType.General, 322m));
			_saleHandler.SetActualCount(item, 2);

			//testOrder.OrderItems.Add(recivedDepositOrderItem);

			OrderDepositItem refundBottleOrderDepositItem = new OrderDepositItem {
				ActualCount = 1,
				Count = 6,
				Deposit = 47m,
				DepositType = DepositType.Bottles
			};
			testOrder.OrderDepositItems.Add(refundBottleOrderDepositItem);

			return testOrder;
		}

		private static Order CreateTestOrder()
		{
			var uow = Substitute.For<IUnitOfWork>();
			
			var testOrder = new Order {
				OrderItems = new List<OrderItem>(),
				OrderDepositItems = new List<OrderDepositItem>(),
				DepositOperations = new List<DepositOperation>(),
				UoW = uow
			};
			testOrder.UpdateDeliveryDate(DateTime.Now, _contractUpdater, out var message);
			
			return testOrder;
		}

		private Order CreateTestOrderWithClient()
		{
			Order testOrder = new Order();
			testOrder.DeliverySchedule = Substitute.For<DeliverySchedule>();
			testOrder.Contract = Substitute.For<CounterpartyContract>();

			var testClient = new Counterparty();
			testOrder.UpdateClient(testClient, _contractUpdater, out var message);
			testClient.DefaultDocumentType = DefaultDocumentType.torg12;
			testClient.PaymentMethod = PaymentType.Cashless;

			DeliveryPoint testDeliveryPoint = new DeliveryPoint();
			testDeliveryPoint.Id = 45;
			testClient.DeliveryPoints.Add(testDeliveryPoint);

			return testOrder;
		}

		#endregion

		#region Cashless self-delivery payment

		[Test(Description = "Полная оплата безналичного самовывоза отмечает самовывоз оплаченным")]
		public void UpdateOrderPaymentStatus_WhenCashlessSelfDeliveryIsPaid_MarksSelfDeliveryAsPaid()
		{
			var order = new Order
			{
				SelfDelivery = true
			};
			order.UpdatePaymentType(PaymentType.Cashless, _contractUpdater, false);

			order.UpdateOrderPaymentStatus(OrderPaymentStatus.Paid, order.PaymentType);

			Assert.That(order.IsSelfDeliveryPaid, Is.True);
		}

		[Test(Description = "Частичная оплата безналичного самовывоза не отмечает его оплаченным")]
		public void UpdateOrderPaymentStatus_WhenCashlessSelfDeliveryIsPartiallyPaid_DoesNotMarkSelfDeliveryAsPaid()
		{
			var order = new Order
			{
				SelfDelivery = true
			};
			order.UpdatePaymentType(PaymentType.Cashless, _contractUpdater, false);

			order.UpdateOrderPaymentStatus(OrderPaymentStatus.PartiallyPaid, order.PaymentType);

			Assert.That(order.IsSelfDeliveryPaid, Is.False);
		}

		[Test(Description = "Оплата безналичного заказа с доставкой не меняет признак оплаты самовывоза")]
		public void UpdateOrderPaymentStatus_WhenCashlessDeliveryOrderIsPaid_DoesNotMarkSelfDeliveryAsPaid()
		{
			var order = new Order();
			order.UpdatePaymentType(PaymentType.Cashless, _contractUpdater, false);

			order.UpdateOrderPaymentStatus(OrderPaymentStatus.Paid, order.PaymentType);

			Assert.That(order.IsSelfDeliveryPaid, Is.False);
		}

		#endregion

		#region QR self-delivery payment

		[Test(Description = "Оплата QR-самовывоза после смены статуса заказа отмечает самовывоз оплаченным")]
		public void AcceptOnlinePayment_WhenSmsQrSelfDeliveryOrderIsNotWaitingForPayment_MarksSelfDeliveryAsPaid()
		{
			var uow = Substitute.For<IUnitOfWork>();
			var order = new Order
			{
				Id = 1,
				SelfDelivery = true,
				OrderStatus = OrderStatus.Closed
			};
			order.UpdatePaymentType(PaymentType.SmsQR, _contractUpdater, false);

			var routeListItemRepository = Substitute.For<IRouteListItemRepository>();
			routeListItemRepository.GetRouteListItemsForOrder(uow, order.Id).Returns(new List<RouteListItem>());
			var handler = new OrderOnlinePaymentAcceptanceHandler(
				Substitute.For<INomenclatureSettings>(),
				routeListItemRepository,
				Substitute.For<ISelfDeliveryRepository>(),
				Substitute.For<ICashRepository>(),
				Substitute.For<INotificationPublisher<CustomerNotificationDomainEvent>>(),
				Substitute.For<IFastPaymentRepository>(),
				_contractUpdater,
				_saleHandler
				);
			var fastPayment = new FastPayment
			{
				Order = order,
				ExternalId = 1,
				PaymentType = PaymentType.SmsQR,
				PaymentByCardFrom = new PaymentFrom(),
				Organization = new Organization()
			};

			handler.AcceptOnlinePayment(uow, fastPayment);

			Assert.That(order.IsSelfDeliveryPaid, Is.True);
			Assert.That(order.OrderStatus, Is.EqualTo(OrderStatus.Closed));
		}

		#endregion

		#region Промонаборы

		[Ignore("Непонятно как. Пока игнор.")]
		[Test(Description = "Удаление из списка промонаборов заказа наборов, которые перестали присутствовать среди позиций заказа")]
		public void ClearPromotionSetsList_WhenNoAnyOrderItemsFromPromotionalSet_RemovesThisPromotionalSetFromList()
		{
			// arrange
			var promotionalSetMockNotExisting = Substitute.For<PromotionalSet>();
			var promotionalSetMockExisting = Substitute.For<PromotionalSet>();

			OrderItem orderItemMock0 = Substitute.For<OrderItem>();
			orderItemMock0.Discount.Returns(0);
			orderItemMock0.PromoSet.ReturnsNull();

			OrderItem orderItemMock1 = Substitute.For<OrderItem>();
			orderItemMock1.Discount.Returns(100);
			orderItemMock1.PromoSet.Returns(promotionalSetMockExisting);

			OrderItem orderItemMock2 = Substitute.For<OrderItem>();
			orderItemMock2.Discount.Returns(100);
			orderItemMock2.PromoSet.Returns(promotionalSetMockExisting);

			OrderItem orderItemMock3 = Substitute.For<OrderItem>();
			orderItemMock3.Discount.Returns(0);
			orderItemMock3.PromoSet.Returns(promotionalSetMockExisting);

			var orderUnderTest = new Order {
				UoW = Substitute.For<IUnitOfWork>(),
				

				OrderItems = new List<OrderItem> {
					orderItemMock0,
					orderItemMock1,
					orderItemMock2,
					orderItemMock3
				},

				PromotionalSets = new List<PromotionalSet> {
					promotionalSetMockExisting,
					promotionalSetMockNotExisting
				}
			};
			
			orderUnderTest.UpdateClient(Substitute.For<Counterparty>(), _contractUpdater, out var updateClientMessage);
			orderUnderTest.UpdateDeliveryPoint(Substitute.For<DeliveryPoint>(), _contractUpdater);

			// act
			//order.ClearPromotionSets();//если private переделать на public успех
			//order.SaveEntity();//???

			// assert
			Assert.That(orderUnderTest.PromotionalSets.Count, Is.EqualTo(1));
			Assert.That(Equals(orderUnderTest.PromotionalSets.FirstOrDefault(), promotionalSetMockExisting));
		}

		[Test(Description = "Передаваемая в метод одна из трёх строк заказа с одинаковой ссылкой на промонабор, не вызывает удаления промонаборов из заказа.")]
		public void TryToRemovePromotionalSet_WhenPassOneOfThreeOrderItemsWithSamePromotionalSet_DoesNotRemoveAnyPromoSetsFromPromoSetsListAndFromOrderItemsIfFound()
		{
			// arrange
			var promotionalSetMockExisting = Substitute.For<PromotionalSet>();

			OrderItem orderItemMock0 = Substitute.For<OrderItem>();
			orderItemMock0.Discount.Returns(0);
			orderItemMock0.PromoSet.ReturnsNull();

			OrderItem orderItemMock1 = Substitute.For<OrderItem>();
			orderItemMock1.Discount.Returns(100);
			orderItemMock1.PromoSet.Returns(promotionalSetMockExisting);

			OrderItem orderItemMock2 = Substitute.For<OrderItem>();
			orderItemMock2.Discount.Returns(100);
			orderItemMock2.PromoSet.Returns(promotionalSetMockExisting);

			OrderItem orderItemMock3 = Substitute.For<OrderItem>();
			orderItemMock3.Discount.Returns(0);
			orderItemMock3.PromoSet.Returns(promotionalSetMockExisting);

			Order orderUnderTest = new Order {
				OrderItems = new List<OrderItem> {
					orderItemMock0,
					orderItemMock2,
					orderItemMock3
				},

				PromotionalSets = new List<PromotionalSet> { promotionalSetMockExisting }
			};

			// act
			orderUnderTest.TryToRemovePromotionalSet(orderItemMock1);

			// assert
			Assert.That(orderUnderTest.PromotionalSets.Count, Is.EqualTo(1));
		}

		[Test(Description = "Передаваемая в метод строка заказа без ссылки на промонабор, не вызывает удаления промонаборов из заказа.")]
		public void TryToRemovePromotionalSet_WhenPassOrderItemWithNoReferenceToPromotionalSet_DoesNotRemoveAnyPromoSetsFromPromoSetsListIfFound()
		{
			// arrange
			var promotionalSetMockExisting = Substitute.For<PromotionalSet>();

			OrderItem orderItemMock0 = Substitute.For<OrderItem>();
			orderItemMock0.Discount.Returns(0);
			orderItemMock0.PromoSet.ReturnsNull();

			OrderItem orderItemMock1 = Substitute.For<OrderItem>();
			orderItemMock1.Discount.Returns(100);
			orderItemMock1.PromoSet.Returns(promotionalSetMockExisting);

			OrderItem orderItemMock2 = Substitute.For<OrderItem>();
			orderItemMock2.Discount.Returns(100);
			orderItemMock2.PromoSet.Returns(promotionalSetMockExisting);

			OrderItem orderItemMock3 = Substitute.For<OrderItem>();
			orderItemMock3.Discount.Returns(0);
			orderItemMock3.PromoSet.Returns(promotionalSetMockExisting);

			Order orderUnderTest = new Order {
				OrderItems = new List<OrderItem> {
					orderItemMock1,
					orderItemMock2,
					orderItemMock3
				},

				PromotionalSets = new List<PromotionalSet> { promotionalSetMockExisting }
			};

			// act
			orderUnderTest.TryToRemovePromotionalSet(orderItemMock0);

			// assert
			Assert.That(Equals(orderUnderTest.PromotionalSets.FirstOrDefault(), promotionalSetMockExisting));
		}

		[Test(Description = "Передаваемая в метод одна из двух строк заказа у которых одинаковые ссылки на промонаборы, но у передаваемой скидка 0, не вызывает удаления промонаборов из заказа.")]
		public void TryToRemovePromotionalSet_WhenPassOneOfTwoOrderItemsAndBothHaveSamePromotionalSetButPassingOrderItemHasNoDiscount_DoesNotRemoveAnyPromoSetsFromPromoSetsListIfFound()
		{
			// arrange
			var promotionalSetMockExisting = Substitute.For<PromotionalSet>();

			OrderItem orderItemMock0 = Substitute.For<OrderItem>();
			orderItemMock0.Discount.Returns(0);
			orderItemMock0.PromoSet.ReturnsNull();

			OrderItem orderItemMock2 = Substitute.For<OrderItem>();
			orderItemMock2.Discount.Returns(100);
			orderItemMock2.PromoSet.Returns(promotionalSetMockExisting);

			OrderItem orderItemMock3 = Substitute.For<OrderItem>();
			orderItemMock3.Discount.Returns(0);
			orderItemMock3.PromoSet.Returns(promotionalSetMockExisting);

			Order orderUnderTest = new Order {
				OrderItems = new List<OrderItem> {
					orderItemMock0,
					orderItemMock2
				},

				PromotionalSets = new List<PromotionalSet> { promotionalSetMockExisting }
			};

			// act
			orderUnderTest.TryToRemovePromotionalSet(orderItemMock3);

			// assert
			Assert.That(Equals(orderUnderTest.PromotionalSets.FirstOrDefault(), promotionalSetMockExisting));
		}

		[Test(Description = "Передаваемая в метод одна из двух строк заказа у которых одинаковые ссылки на промонаборы, но у передаваемой нет скидки, не вызывает удаления ссылки на промонабор у строки заказа со скидкой не 0.")]
		public void TryToRemovePromotionalSet_WhenPassOneOfTwoOrderItemsAndBothHaveSamePromotionalSetButPassingOrderItemDoesNotHaveAnyDiscount_DoesNotClearReferenceToPromoSetInExistingOrderItemIfFound()
		{
			// arrange
			var promotionalSetMockExisting = Substitute.For<PromotionalSet>();

			OrderItem orderItemMock0 = Substitute.For<OrderItem>();
			orderItemMock0.Discount.Returns(0);
			orderItemMock0.PromoSet.ReturnsNull();

			OrderItem orderItemMock2 = Substitute.For<OrderItem>();
			orderItemMock2.Discount.Returns(100);
			orderItemMock2.PromoSet.Returns(promotionalSetMockExisting);

			OrderItem orderItemMock3 = Substitute.For<OrderItem>();
			orderItemMock3.Discount.Returns(0);
			orderItemMock3.PromoSet.Returns(promotionalSetMockExisting);

			Order orderUnderTest = new Order {
				OrderItems = new List<OrderItem> { orderItemMock0, orderItemMock2 },
				PromotionalSets = new List<PromotionalSet> { promotionalSetMockExisting }
			};

			// act
			orderUnderTest.TryToRemovePromotionalSet(orderItemMock3);

			// assert
			Assert.That(orderUnderTest.OrderItems.LastOrDefault().PromoSet, Is.Not.Null);
		}

		[Test(Description = "При добавлении промонабора в заказ, когда проверка на халявщика пройдена, возвращается true")]
		public void CanAddPromotionalSet_WhenFreeLoaderCheckIsSuccess_ReturnsTrue()
		{
			// arrange
			var orderUnderTest = new Order();

			var promotionalSetMock = Substitute.For<PromotionalSet>();
			promotionalSetMock.PromotionalSetForNewClients.Returns(true);

			var freeLoaderCheckerMock = Substitute.For<IFreeLoaderChecker>();
			freeLoaderCheckerMock
				.CheckFreeLoaderOrder(Arg.Any<FreeLoaderCheckRequest>())
				.Returns(Result.Success());

			// act
			var res = orderUnderTest.CanAddPromotionalSet(promotionalSetMock, freeLoaderCheckerMock);

			// assert
			Assert.That(res, Is.True);
		}

		[Test(Description = "При добавлении промонабора в заказ, когда проверка на халявщика не пройдена и оператор отказался, возвращается false")]
		public void CanAddPromotionalSet_WhenFreeLoaderCheckIsFailureAndOperatorDeclined_ReturnsFalse()
		{
			// arrange
			var interactiveServiceMock = Substitute.For<IInteractiveService>();
			interactiveServiceMock
				.Question(Arg.Any<string>(), Arg.Any<string>())
				.Returns(false);

			var orderUnderTest = new Order {
				UoW = Substitute.For<IUnitOfWork>(),
				InteractiveService = interactiveServiceMock
			};

			var promotionalSetMock = Substitute.For<PromotionalSet>();
			promotionalSetMock.PromotionalSetForNewClients.Returns(true);

			var freeLoaderCheckerMock = Substitute.For<IFreeLoaderChecker>();
			freeLoaderCheckerMock
				.CheckFreeLoaderOrder(Arg.Any<FreeLoaderCheckRequest>())
				.Returns(Result.Failure(Vodovoz.Errors.Orders.OrderErrors.UnableToShipPromoSet));

			freeLoaderCheckerMock
				.CanOverride(Arg.Any<Result>())
				.Returns(true);

			// act
			var res = orderUnderTest.CanAddPromotionalSet(promotionalSetMock, freeLoaderCheckerMock);

			// assert
			Assert.That(res, Is.False);
		}

		[Test(Description = "При добавлении промонабора в заказ, когда проверка на халявщика не пройдена, но оператор подтвердил, возвращается true")]
		public void CanAddPromotionalSet_WhenFreeLoaderCheckIsFailureAndOperatorConfirmed_ReturnsTrue()
		{
			// arrange
			var interactiveServiceMock = Substitute.For<IInteractiveService>();
			interactiveServiceMock
				.Question(Arg.Any<string>(), Arg.Any<string>())
				.Returns(true);

			var orderUnderTest = new Order {
				UoW = Substitute.For<IUnitOfWork>(),
				InteractiveService = interactiveServiceMock
			};

			var promotionalSetMock = Substitute.For<PromotionalSet>();
			promotionalSetMock.PromotionalSetForNewClients.Returns(true);

			var freeLoaderCheckerMock = Substitute.For<IFreeLoaderChecker>();
			freeLoaderCheckerMock
				.CheckFreeLoaderOrder(Arg.Any<FreeLoaderCheckRequest>())
				.Returns(Result.Failure(Vodovoz.Errors.Orders.OrderErrors.UnableToShipPromoSet));

			freeLoaderCheckerMock
				.CanOverride(Arg.Any<Result>())
				.Returns(true);

			// act
			var res = orderUnderTest.CanAddPromotionalSet(promotionalSetMock, freeLoaderCheckerMock);

			// assert
			Assert.That(res, Is.True);
		}

		[Test(Description = "При добавлении промонабора для новых клиентов в самовывоз возвращается false")]
		public void CanAddPromotionalSet_WhenSelfDeliveryAndPromoSetForNewClients_ReturnsFalse()
		{
			// arrange
			var orderUnderTest = new Order {
				SelfDelivery = true,
				InteractiveService = Substitute.For<IInteractiveService>()
			};

			var promotionalSetMock = Substitute.For<PromotionalSet>();
			promotionalSetMock.PromotionalSetForNewClients.Returns(true);

			var freeLoaderCheckerMock = Substitute.For<IFreeLoaderChecker>();
			freeLoaderCheckerMock
				.CheckFreeLoaderOrder(Arg.Any<FreeLoaderCheckRequest>())
				.Returns(Result.Failure(Vodovoz.Errors.Orders.OrderErrors.UnableToShipPromoSetForNewClientsFromSelfDelivery));

			freeLoaderCheckerMock
				.CanOverride(Arg.Any<Result>())
				.Returns(false);

			// act
			var res = orderUnderTest.CanAddPromotionalSet(
				promotionalSetMock,
				freeLoaderCheckerMock);

			// assert
			Assert.That(res, Is.False);
		}

		[Test(Description = "При добавлении второго промонабора для новых клиентов в заказ возвращается false")]
		public void CanAddPromotionalSet_WhenAddSecondPromotionalSetForNewClients_ReturnsFalse()
		{
			// arrange
			var firstPromotionalSetMock = Substitute.For<PromotionalSet>();
			firstPromotionalSetMock.PromotionalSetForNewClients.Returns(true);

			var secondPromotionalSetMock = Substitute.For<PromotionalSet>();
			secondPromotionalSetMock.PromotionalSetForNewClients.Returns(true);

			var orderUnderTest = new Order {
				InteractiveService = Substitute.For<IInteractiveService>()
			};
			orderUnderTest.PromotionalSets.Add(firstPromotionalSetMock);

			// act
			var result = orderUnderTest.CanAddPromotionalSet(
				secondPromotionalSetMock,
				Substitute.For<IFreeLoaderChecker>());

			// assert
			Assert.That(result, Is.False);
		}

		#endregion Промонаборы

		#region Акции

		[Test(Description = "Если в заказе не указан контрагент, то возвращаем false")]
		public void CanAddStockBottle_IfNoCounterpartyInOrder_ReturnsTrue()
		{
			// arrange
			Order orderUnderTest = new Order();
			IUnitOfWork uow = Substitute.For<IUnitOfWork>();
			IOrderRepository orderRepository = Substitute.For<IOrderRepository>();
			orderRepository.GetFirstRealOrderForClientForActionBottle(uow, orderUnderTest, null).ReturnsNull();

			// act
			var res = orderUnderTest.CanAddStockBottle(orderRepository);

			// assert
			Assert.That(res, Is.False);
		}

		[Test(Description = "Если в заказе контрагент без первичного заказа, то возвращаем true")]
		public void CanAddStockBottle_IfCounterpartyWithoutFirstOrder_ReturnsTrue()
		{
			// arrange
			var client = Substitute.For<Counterparty>();
			client.FirstOrder.ReturnsNull();

			var orderUnderTest = new Order();
			orderUnderTest.UpdateClient(client, _contractUpdater, out var updateClientMessage);
			IUnitOfWork uow = Substitute.For<IUnitOfWork>();
			orderUnderTest.UoW = uow;
			IOrderRepository orderRepository = Substitute.For<IOrderRepository>();
			orderRepository.GetFirstRealOrderForClientForActionBottle(uow, orderUnderTest, client).ReturnsNull();

			// act
			var res = orderUnderTest.CanAddStockBottle(orderRepository);

			// assert
			Assert.That(res, Is.True);
		}

		static IEnumerable AllOrderStatusesForActionBottleAndResults()
		{
			yield return new object[] { OrderStatus.Accepted, false };
			yield return new object[] { OrderStatus.Canceled, true };
			yield return new object[] { OrderStatus.Closed, false };
			yield return new object[] { OrderStatus.DeliveryCanceled, true };
			yield return new object[] { OrderStatus.InTravelList, false };
			yield return new object[] { OrderStatus.NewOrder, true };
			yield return new object[] { OrderStatus.NotDelivered, true };
			yield return new object[] { OrderStatus.OnLoading, false };
			yield return new object[] { OrderStatus.OnTheWay, false };
			yield return new object[] { OrderStatus.Shipped, false };
			yield return new object[] { OrderStatus.UnloadingOnStock, false };
			yield return new object[] { OrderStatus.WaitForPayment, false };
		}

		[TestCaseSource(nameof(AllOrderStatusesForActionBottleAndResults))]
		[Test(Description = "Если в заказе контрагент с первичным заказом и статус заказа как в AllOrderStatusesForActionBottleAndResults(), возвращаем результат из AllOrderStatusesForActionBottleAndResults()")]
		public void CanAddActionBottle_IfCounterpartyWithReferenceToFirstOrderAndStatusOfTheFirstOrderIsTestStatus_ReturnsResult(OrderStatus testStatus, bool result)
		{
			// arrange
			var firstOrder = Substitute.For<Order>();
			firstOrder.OrderStatus.Returns(testStatus);
			var client = Substitute.For<Counterparty>();
			client.FirstOrder.Returns(firstOrder);

			var orderUnderTest = new Order();
			orderUnderTest.UpdateClient(client, _contractUpdater, out var updateClientMessage);
			IUnitOfWork uow = Substitute.For<IUnitOfWork>();
			orderUnderTest.UoW = uow;
			IOrderRepository orderRepository = Substitute.For<IOrderRepository>();
			if(result) {
				orderRepository.GetFirstRealOrderForClientForActionBottle(uow, orderUnderTest, client).ReturnsNull();
			} else {
				orderRepository.GetFirstRealOrderForClientForActionBottle(uow, orderUnderTest, client).Returns(firstOrder);
			}

			// act
			var res = orderUnderTest.CanAddStockBottle(orderRepository);

			// assert
			Assert.That(res, Is.EqualTo(result));
		}

		[Test(Description = "Если в заказе контрагент с первичным заказом и статус этого заказа не подходящий, но в репозитории нашёлся заказ с подходящим статусом, возвращаем false")]
		public void CanAddActionBottle_IfCounterpartyWithReferenceToFirstOrderButTheFirstOrderNotInValidStatusAndFoundOrderWithValidSatusInRepository_ReturnsFalse()
		{
			// arrange
			var firstOrder = Substitute.For<Order>();
			firstOrder.OrderStatus.Returns(OrderStatus.NewOrder);
			var client = Substitute.For<Counterparty>();
			client.FirstOrder.Returns(firstOrder);

			var orderUnderTest = new Order();
			orderUnderTest.UpdateClient(client, _contractUpdater, out var updateClientMessage);
			IUnitOfWork uow = Substitute.For<IUnitOfWork>();
			orderUnderTest.UoW = uow;
			IOrderRepository orderRepository = Substitute.For<IOrderRepository>();
			orderRepository.GetFirstRealOrderForClientForActionBottle(uow, firstOrder, client).Returns(Substitute.For<Order>());

			// act
			var res = orderUnderTest.CanAddStockBottle(orderRepository);

			// assert
			Assert.That(res, Is.False);
		}

		#endregion

		#region UpdateOperationTests

		private static IEnumerable WaterForfeitBottleOrderItems()
		{
			var order = new Order
			{
				Id = 1,
			};
			order.UpdateDeliveryDate(DateTime.Now, _contractUpdater, out var updateDeliveryDate);

			yield return new object[] { ForfeitWaterAndEmptyBottles(order, 10, 10), 10, 10 };
			yield return new object[] { ForfeitWaterAndEmptyBottles(order, 7, 5), 7, 5 };
			yield return new object[] { ForfeitWaterAndEmptyBottles(order, 0, 2), 0, 2 };
			yield return new object[] { ForfeitWaterAndEmptyBottles(order, 3, 0), 3, 0 };
			yield return new object[] { ForfeitWaterAndEmptyBottles(order, 11, 11, 11), 11, 11 };
		}

		[TestCaseSource(nameof(WaterForfeitBottleOrderItems))]
		[Test(Description = "Проверка создания операции перемещения бутылей")]
		public void Check_Bottle_Movement_Operation_Update_Without_Delivery(Order testOrder, int delivered, int returned)
		{
			// arrange

			IUnitOfWork uow = Substitute.For<IUnitOfWork>();
			testOrder.UoW = uow;
			IRouteListItemRepository routeListItemRepository = Substitute.For<IRouteListItemRepository>();
			routeListItemRepository.HasRouteListItemsForOrder(uow, testOrder).Returns(false);
			ICashRepository cashRepository = Substitute.For<ICashRepository>();
			cashRepository.GetIncomePaidSumForOrder(uow, testOrder.Id).Returns(111);
			cashRepository.GetExpenseReturnSumForOrder(uow, testOrder.Id).Returns(111);

			var standartNom = Substitute.For<INomenclatureSettings>();
			standartNom.ForfeitId.Returns(33);

			// act
			testOrder.UpdateBottlesMovementOperationWithoutDelivery(
				uow,
				_saleHandler,
				standartNom,
				routeListItemRepository,
				cashRepository);

			// assert
			Assert.AreEqual(returned, testOrder.BottlesMovementOperation.Returned);
			Assert.AreEqual(delivered, testOrder.BottlesMovementOperation.Delivered);
		}

		[Test(Description = "Проверка созднания DepositOperation для оборудования")]
		public void Check_DepositOperation_Creation_For_Equipment()
		{
			// arrange
			var testOrder = CreateTestOrderWithEquipmentRefundAndRecivedDeposit();

			// act
			var operations = testOrder.UpdateDepositOperations(testOrder.UoW);

			var EquipmentDeposit = operations
							.OfType<DepositOperation>()
							.FirstOrDefault(x => x.DepositType == DepositType.Equipment);


			// assert
			Assert.AreEqual(300m, EquipmentDeposit.ReceivedDeposit);
			Assert.AreEqual(1500m, EquipmentDeposit.RefundDeposit);
		}

		[Test(Description = "Проверка созднания DepositOperation для бутылей")]
		public void Check_DepositOperation_Creation_For_Bottles()
		{
			// arrange
			var testOrder = CreateTestOrderWithBottleRefundAndRecivedDeposit();

			// act
			var operations = testOrder.UpdateDepositOperations(testOrder.UoW);

			var BottleDeposit = operations
							.OfType<DepositOperation>()
							.FirstOrDefault(x => x.DepositType == DepositType.Bottles);

			// assert
			Assert.AreEqual(644, BottleDeposit.ReceivedDeposit);
			Assert.AreEqual(47, BottleDeposit.RefundDeposit);
		}

		[Test(Description = "Проверка созднания DepositOperation для закрывашек по контракту")]
		public void Check_DepositOperation_Creation_For_Contract_Closer()
		{
			// arrange
			var testOrder = CreateTestOrder();
			testOrder.IsContractCloser = true;

			Nomenclature depositNomenclature = Substitute.For<Nomenclature>();
			depositNomenclature.TypeOfDepositCategory.Returns(TypeOfDepositCategory.BottleDeposit);
			//OrderItem recivedDepositOrderItem = new OrderItem {
			//	Nomenclature = depositNomenclature,
			//	Count = 3,
			//	Price = 322
			//};
			//testOrder.OrderItems.Add(recivedDepositOrderItem);

			testOrder.AddNomenclature(testOrder.UoW, _contractUpdater, _saleHandler, _priceCalculator, NewOrderSaleItem.Create(depositNomenclature, 3));

			var item = testOrder.OrderItems.LastOrDefault();
			_saleHandler.SetPrice(item, (SaleItemPriceType.General, 322m));

			// act
			var operations = testOrder.UpdateDepositOperations(testOrder.UoW);

			// assert
			Assert.That(operations?.FirstOrDefault(), Is.EqualTo(null));
		}

		#endregion

		#region OrderItemsDiscountTests

		private static IEnumerable OrderItemsAndDiscountInMoney()
		{
			Nomenclature nomenclature = Substitute.For<Nomenclature>();
			Order order = new Order();

			yield return new object[] { OrderItemsWithPriceAndCount(order, nomenclature, (5, 100), (1, 1000), (7, 300)), new List<double> { 50, 100, 210 }, 360m };
			yield return new object[] { OrderItemsWithPriceAndCount(order, nomenclature, (1, 100), (10, 200), (7, 5000)), new List<double> { 10, 200, 3500 }, 3710m };
			yield return new object[] { OrderItemsWithPriceAndCount(order, nomenclature, (8, 800), (5, 435), (5, 700)), new List<double> { 640, 217.5, 350 }, 1207.5m };
		}

		[TestCaseSource(nameof(OrderItemsAndDiscountInMoney))]
		[Test(Description = "Проверка расчета скидки( в рублях )")]
		public void Check_Money_Discount_For_OrderItems(Order testOrder, List<double> discountForOrderItems, decimal discountInMoney)
		{
			// arrange

			testOrder.ObservableOrderItems.ListContentChanged -= testOrder.ObservableOrderItems_ListContentChanged;
			DiscountReason discountReason = Substitute.For<DiscountReason>();
			var discountController = Substitute.For<IOrderDiscountsController>();
			var uow = Substitute.For<IUnitOfWork>();

			// act
			discountController.SetCustomDiscountForOrder(
				uow,
				discountReason,
				DiscountValue.Create(true, discountInMoney, discountInMoney),
				testOrder.ObservableOrderItems.Cast<IApplyDiscountReasonItem>().ToList());

			// assert
			for(int i = 0; i < testOrder.OrderItems.Count; i++)
			{
				Assert.AreEqual(discountForOrderItems[i], testOrder.OrderItems[i].DiscountMoney);
			}
		}

		static IEnumerable OrderItemsAndDiscountInPercent()
		{
			Nomenclature nomenclature = Substitute.For<Nomenclature>();
			Order order = new Order();

			yield return new object[] { OrderItemsWithPriceAndCount(order, nomenclature, (5, 100), (1, 1000), (7, 300)), new List<double> { 50, 100, 210 }, 10 };
			yield return new object[] { OrderItemsWithPriceAndCount(order, nomenclature, (1, 100), (10, 200), (7, 5000)), new List<double> { 50, 1000, 17500 }, 50 };
			yield return new object[] { OrderItemsWithPriceAndCount(order, nomenclature, (8, 800), (5, 435), (5, 700)), new List<double> { 6400, 2175, 3500 }, 110 };
		}

		[TestCaseSource(nameof(OrderItemsAndDiscountInPercent))]
		[Test(Description = "Проверка расчета скидки( в процентах )")]
		public void Check_Percent_Discount_For_OrderItems(Order testOrder, List<double> discountForOrderItems, int discountInPercent)
		{
			// arrange

			testOrder.ObservableOrderItems.ListContentChanged -= testOrder.ObservableOrderItems_ListContentChanged;
			DiscountReason discountReason = Substitute.For<DiscountReason>();
			var discountController = Substitute.For<IOrderDiscountsController>();
			var uow = Substitute.For<IUnitOfWork>();

			// act
			discountController.SetCustomDiscountForOrder(
				uow,
				discountReason,
				DiscountValue.Create(false, discountInPercent, discountInPercent),
				testOrder.ObservableOrderItems.Cast<IApplyDiscountReasonItem>().ToList()
				);

			// assert
			for(int i = 0; i < testOrder.OrderItems.Count; i++)
			{
				Assert.AreEqual(discountForOrderItems[i], testOrder.OrderItems[i].DiscountMoney);
			}
		}

		#endregion

		[Test(Description = "Если кол-во отгруженных товаров по документам самовывоза совпадает с кол-вом товаров в заказе, то возвращается true")]
		public void IsFullyShippedSelfDeliveryOrder_IfQuantityOfUnloadedGoodsIsTheSameAsQuantityOfGoodsInOrder_ThenMethodReturnsTrue()
		{
			// arrange
			Nomenclature nomenclatureMock01 = Substitute.For<Nomenclature>();
			nomenclatureMock01.Category.Returns(NomenclatureCategory.bottle);
			nomenclatureMock01.Id.Returns(33);

			Nomenclature nomenclatureMock02 = Substitute.For<Nomenclature>();
			nomenclatureMock02.Category.Returns(NomenclatureCategory.equipment);
			nomenclatureMock02.Id.Returns(111);

			Nomenclature nomenclatureMock03 = Substitute.For<Nomenclature>();
			nomenclatureMock03.Category.Returns(NomenclatureCategory.water);
			nomenclatureMock03.Id.Returns(1);

			OrderItem orderItemMock01 = Substitute.For<OrderItem>();
			orderItemMock01.Nomenclature.Returns(nomenclatureMock01);
			orderItemMock01.Count.Returns(3);

			OrderItem orderItemMock02 = Substitute.For<OrderItem>();
			orderItemMock02.Nomenclature.Returns(nomenclatureMock02);
			orderItemMock02.Count.Returns(1);

			OrderItem orderItemMock03 = Substitute.For<OrderItem>();
			orderItemMock03.Nomenclature.Returns(nomenclatureMock03);
			orderItemMock03.Count.Returns(31);

			OrderEquipment orderEquipmentMock01 = Substitute.For<OrderEquipment>();
			orderEquipmentMock01.Nomenclature.Returns(nomenclatureMock02);
			orderEquipmentMock01.Count.Returns(1);
			orderEquipmentMock01.Direction.Returns(Direction.Deliver);

			OrderEquipment orderEquipmentMock02 = Substitute.For<OrderEquipment>();
			orderEquipmentMock02.Nomenclature.Returns(nomenclatureMock03);
			orderEquipmentMock02.Count.Returns(5);
			orderEquipmentMock02.Direction.Returns(Direction.PickUp);

			Order orderUnderTest = new Order {
				SelfDelivery = true,
				OrderItems = new List<OrderItem> { orderItemMock01, orderItemMock02, orderItemMock03 },
				OrderEquipments = new List<OrderEquipment> { orderEquipmentMock01, orderEquipmentMock02 }
			};

			SelfDeliveryDocument selfDeliveryDocumentMock = Substitute.For<SelfDeliveryDocument>();

			IUnitOfWork uow = Substitute.For<IUnitOfWork>();
			ISelfDeliveryRepository repository = Substitute.For<ISelfDeliveryRepository>();
			repository.OrderNomenclaturesUnloaded(uow, orderUnderTest, selfDeliveryDocumentMock).Returns(
				new Dictionary<int, decimal> {
					{ 33, 3 },
					{ 111, 2 },
					{ 1, 31 }
				}
			);

			// act
			var res = orderUnderTest.IsFullyShippedSelfDeliveryOrder(uow, repository, selfDeliveryDocumentMock);

			// assert
			Assert.That(res, Is.True);
		}


		[Test(Description = "Создание новой операции перемещения бутылей в самовывозе и не учёт неустоек в подсчёте общего кол-ва возвращённых бутылей, если самовывоз не полностью оплачен")]
		public void UpdateBottlesMovementOperationWithoutDelivery_CreatesNewBottleMovementOperationAndIgnoreForfeits_WhenTheSelfDeliveryIsNotFullyPaid()
		{
			// arrange
			Order orderUnderTest = new Order {
				Id = 1,
				SelfDelivery = true,
				IsContractCloser = false,
				ReturnedTare = 1
			};
			orderUnderTest.UpdateDeliveryDate(new DateTime(2000, 01, 02), _contractUpdater, out var message);
			SelfDeliveryDocument selfDeliveryDocumentMock = Substitute.For<SelfDeliveryDocument>();

			IUnitOfWork uow = Substitute.For<IUnitOfWork>();
			orderUnderTest.UoW = uow;
			IRouteListItemRepository routeListItemRepository = Substitute.For<IRouteListItemRepository>();
			routeListItemRepository.HasRouteListItemsForOrder(uow, orderUnderTest).Returns(false);
			var standartNomenclatures = Substitute.For<INomenclatureSettings>();
			ICashRepository cashRepository = Substitute.For<ICashRepository>();
			cashRepository.GetIncomePaidSumForOrder(uow, orderUnderTest.Id).Returns(111m);
			cashRepository.GetExpenseReturnSumForOrder(uow, orderUnderTest.Id).Returns(112m);

			// act
			orderUnderTest.UpdateBottlesMovementOperationWithoutDelivery(
				uow,
				_saleHandler,
				standartNomenclatures,
				routeListItemRepository,
				cashRepository);

			// assert
			Assert.That(orderUnderTest.BottlesMovementOperation.Order, Is.EqualTo(orderUnderTest));
			Assert.That(orderUnderTest.BottlesMovementOperation.OperationTime.Year, Is.EqualTo(2000));
			Assert.That(orderUnderTest.BottlesMovementOperation.Returned, Is.EqualTo(1));
		}

		[Test(Description = "Создание новой операции перемещения бутылей в самовывозе и не учёт неустоек в подсчёте общего кол-ва возвращённых бутылей, если самовывоз не полностью оплачен")]
		public void UpdateBottlesMovementOperationWithoutDelivery_CreatesNewBottleMovementOperationAndNoIgnoreForfeits_WhenTheSelfDeliveryIsFullyPaid()
		{
			// arrange
			Nomenclature nomenclatureMock01 = Substitute.For<Nomenclature>();
			//Order order = Substitute.For<Order>();
			nomenclatureMock01.Id.Returns(100);

			//OrderItem orderItem01 = OrderItem.CreateForSale(order, nomenclatureMock01, 15, 0);

			//OrderItem orderItem01 = new OrderItem {
			//	Nomenclature = nomenclatureMock01,
			//	Count = 15
			//};
			var  uow = Substitute.For<IUnitOfWork>();
			Order orderUnderTest = new Order {
				Id = 1,
				SelfDelivery = true,
				IsContractCloser = false,
				//OrderItems = new List<OrderItem> { orderItem01 },
				ReturnedTare = 1
			};
			orderUnderTest.UoW = uow;
			orderUnderTest.UpdateDeliveryDate(new DateTime(2000, 01, 02), _contractUpdater, out var message);
			orderUnderTest.AddNomenclature(uow, _contractUpdater, _saleHandler, _priceCalculator, NewOrderSaleItem.Create(nomenclatureMock01, 15));

			SelfDeliveryDocument selfDeliveryDocumentMock = Substitute.For<SelfDeliveryDocument>();
			
			IRouteListItemRepository routeListItemRepository = Substitute.For<IRouteListItemRepository>();
			routeListItemRepository.HasRouteListItemsForOrder(uow, orderUnderTest).Returns(false);
			var standartNomenclatures = Substitute.For<INomenclatureSettings>();
			standartNomenclatures.ForfeitId.Returns(100);
			ICashRepository cashRepository = Substitute.For<ICashRepository>();
			cashRepository.GetIncomePaidSumForOrder(uow, orderUnderTest.Id).Returns(1m);
			cashRepository.GetExpenseReturnSumForOrder(uow, orderUnderTest.Id).Returns(1m);

			// act
			orderUnderTest.UpdateBottlesMovementOperationWithoutDelivery(
				uow,
				_saleHandler,
				standartNomenclatures,
				routeListItemRepository,
				cashRepository);

			// assert
			Assert.That(orderUnderTest.BottlesMovementOperation.Order, Is.EqualTo(orderUnderTest));
			Assert.That(orderUnderTest.BottlesMovementOperation.OperationTime.Year, Is.EqualTo(2000));
			Assert.That(orderUnderTest.BottlesMovementOperation.Returned, Is.EqualTo(16));
		}

		[Test(Description = "Обновление существующей операции перемещения бутылей в самовывозе с обновлением полей даты, доставлено и возвращено, при условии полной оплаты в кассе")]
		public void UpdateBottlesMovementOperationWithoutDelivery_UpdatesExistingBottleMovementOperationAndNoIgnoreForfeits_WhenTheSelfDeliveryIsFullyPaid()
		{
			// arrange
			Nomenclature nomenclatureMock01 = Substitute.For<Nomenclature>();
			nomenclatureMock01.Category.Returns(NomenclatureCategory.equipment);
			nomenclatureMock01.Id.Returns(50);

			Nomenclature nomenclatureMock03 = Substitute.For<Nomenclature>();
			nomenclatureMock03.Category.Returns(NomenclatureCategory.water);
			nomenclatureMock03.IsDisposableTare.Returns(false);
			nomenclatureMock03.Id.Returns(14);

			//OrderItem orderItem01 = new OrderItem {
			//	Nomenclature = nomenclatureMock01,
			//	Count = 7
			//};

			//OrderItem orderItem02 = new OrderItem {
			//	Nomenclature = nomenclatureMock03,
			//	Count = 41
			//};
			IUnitOfWork uow = Substitute.For<IUnitOfWork>();
			Order orderUnderTest = new Order {
				Id = 1,
				BottlesMovementOperation = new BottlesMovementOperation {
					OperationTime = DateTime.Now,
					Delivered = -1,
					Returned = -1
				},
				
				SelfDelivery = true,
				IsContractCloser = false,
				//OrderItems = new List<OrderItem> { orderItem01, orderItem02 },
				ReturnedTare = 3
			};
			
			orderUnderTest.UoW = uow;
			orderUnderTest.UpdateDeliveryDate(new DateTime(1999, 05, 12), _contractUpdater, out var message);
			orderUnderTest.AddNomenclature(uow, _contractUpdater, _saleHandler, _priceCalculator, NewOrderSaleItem.Create(nomenclatureMock01, 7));
			orderUnderTest.AddNomenclature(uow, _contractUpdater, _saleHandler, _priceCalculator, NewOrderSaleItem.Create(nomenclatureMock03, 41));

			SelfDeliveryDocument selfDeliveryDocumentMock = Substitute.For<SelfDeliveryDocument>();

			IRouteListItemRepository routeListItemRepository = Substitute.For<IRouteListItemRepository>();
			routeListItemRepository.HasRouteListItemsForOrder(uow, orderUnderTest).Returns(false);
			var standartNomenclatures = Substitute.For<INomenclatureSettings>();
			standartNomenclatures.ForfeitId.Returns(50);
			ICashRepository cashRepository = Substitute.For<ICashRepository>();
			cashRepository.GetIncomePaidSumForOrder(uow, 1).Returns(22);
			cashRepository.GetExpenseReturnSumForOrder(uow, 1).Returns(22);

			// act
			orderUnderTest.UpdateBottlesMovementOperationWithoutDelivery(
				uow,
				_saleHandler,
				standartNomenclatures,
				routeListItemRepository,
				cashRepository);

			// assert
			Assert.That(orderUnderTest.BottlesMovementOperation.Order, Is.Null);
			Assert.That(orderUnderTest.BottlesMovementOperation.OperationTime.Year, Is.EqualTo(1999));
			Assert.That(orderUnderTest.BottlesMovementOperation.Delivered, Is.EqualTo(41));
			Assert.That(orderUnderTest.BottlesMovementOperation.Returned, Is.EqualTo(10));
		}

		static IEnumerable NomenclatureSettingsForVolume()
		{
			yield return new object[] { false, false, 0d };
			yield return new object[] { false, true, 1.2d };
			yield return new object[] { true, false, 0.7d };
			yield return new object[] { true, true, 1.9d };
		}
		[TestCaseSource(nameof(NomenclatureSettingsForVolume))]
		[Test(Description = "Считаем полный объём груза, либо отдельно товаров или оборудования в заказе")]
		public void FullVolume_WhenPassCommandToCalculateOrderItemsOrEquipmentOrBoth_CanCalculatesFullVolumeOrVolumeOfItemsOrEquipmentSeparately(bool countOrderItems, bool countOrderEquipment, double result)
		{
			// arrange
			Nomenclature nomenclatureMockOrderItem = Substitute.For<Nomenclature>();
			nomenclatureMockOrderItem.Volume.Returns(.35m);

			Nomenclature nomenclatureMockOrderEquipment = Substitute.For<Nomenclature>();
			nomenclatureMockOrderEquipment.Volume.Returns(.40m);
			var uow = Substitute.For<IUnitOfWork>();

			//OrderItem orderItem = new OrderItem {
			//	Nomenclature = nomenclatureMockOrderItem,
			//	Count = 2
			//};

			var orderUnderTest = new Order();
			
			var orderEquipment = OrderEquipment.CreateNewEquipmentNomenclature(
				orderUnderTest,
				nomenclatureMockOrderEquipment,
				3,
				Direction.Deliver,
				OwnTypes.None,
				DirectionReason.None,
				Reason.Unknown
				);

			orderUnderTest.OrderEquipments.Add(orderEquipment);
			orderUnderTest.AddNomenclature(uow, _contractUpdater, _saleHandler, _priceCalculator, NewOrderSaleItem.Create(nomenclatureMockOrderItem, 2));

			// act
			var vol = orderUnderTest.FullVolume(countOrderItems, countOrderEquipment);

			// assert
			Assert.That(Math.Round(vol, 4), Is.EqualTo(Math.Round(result, 4)));
		}

		static IEnumerable NomenclatureSettingsForReverseVolume()
		{
			yield return new object[] { false, false, 0.03645m, 0d };
			yield return new object[] { false, true, 0.03645m, 1.2d };
			yield return new object[] { true, false, 0.03645m, 0.18225d };
			yield return new object[] { true, true, 0.03645m, 1.38225d };
			yield return new object[] { true, true, 0.1m, 1.7d };
		}
		[TestCaseSource(nameof(NomenclatureSettingsForReverseVolume))]
		[Test(Description = "Считаем полный объём возвращаемого груза, либо отдельно тары или оборудования от клиента в заказе ")]
		public void FullReverseVolume_WhenPassCommandToCalculateOrderBottlesReturnOrEquipmentOrBoth_CanCalculatesFullReverseVolumeOrVolumeOfBottlesReturnOrEquipmentSeparately(bool countBottlesReturn, bool countOrderEquipment, decimal bottlesVolume, double result)
		{
			// arrange
			Nomenclature nomenclatureMockOrderEquipment = Substitute.For<Nomenclature>();
			nomenclatureMockOrderEquipment.Volume.Returns(.40m);
			nomenclatureMockOrderEquipment.Category = NomenclatureCategory.equipment;
			
			var orderUnderTest = new Order
			{
				BottlesReturn = 5
			};

			var orderEquipment = OrderEquipment.CreateNewEquipmentNomenclature(
				orderUnderTest,
				nomenclatureMockOrderEquipment,
				3,
				Direction.PickUp,
				OwnTypes.None,
				DirectionReason.None,
				Reason.Unknown);

			// act
			var vol = orderUnderTest.FullReverseVolume(countBottlesReturn, countOrderEquipment,bottlesVolume);

			// assert
			Assert.That(Math.Round(vol, 4), Is.EqualTo(Math.Round(result, 4)));
		}

		static IEnumerable NomenclatureSettingsForWeight()
		{
			yield return new object[] { false, false, 0.0d };
			yield return new object[] { false, true, 1.6d };
			yield return new object[] { true, false, 2.4d };
			yield return new object[] { true, true, 4.0d };
		}
		[TestCaseSource(nameof(NomenclatureSettingsForWeight))]
		[Test(Description = "Считаем полный объём груза, либо отдельно товаров или оборудования в заказе")]
		public void FullWeight_WhenPassCommandToCalculateOrderItemsOrEquipmentOrBoth_CalculatesFullWeightOrWeightOfItemsOrEquipmentSeparately(bool countOrderItems, bool countOrderEquipment, double result)
		{
			// arrange
			Nomenclature nomenclatureMockOrderItem = Substitute.For<Nomenclature>();
			nomenclatureMockOrderItem.Weight.Returns(.3m);

			Nomenclature nomenclatureMockOrderEquipment = Substitute.For<Nomenclature>();
			nomenclatureMockOrderEquipment.Weight.Returns(1.6m);

			//OrderItem orderItem = new OrderItem {
			//	Nomenclature = nomenclatureMockOrderItem,
			//	Count = 8
			//};
			var uow = Substitute.For<IUnitOfWork>();
			var orderUnderTest = new Order();

			OrderEquipment orderEquipment = OrderEquipment.CreateNewEquipmentNomenclature(
				orderUnderTest,
				nomenclatureMockOrderEquipment,
				1,
				Direction.Deliver,
				OwnTypes.None,
				DirectionReason.None,
				Reason.Unknown
				);

			orderUnderTest.OrderEquipments.Add(orderEquipment);
			orderUnderTest.AddNomenclature(uow, _contractUpdater, _saleHandler, _priceCalculator, NewOrderSaleItem.Create(nomenclatureMockOrderItem, 8));

			// act
			var weight = orderUnderTest.FullWeight(countOrderItems, countOrderEquipment);

			// assert
			Assert.That(Math.Round(weight, 4), Is.EqualTo(Math.Round(result, 4)));
		}

		[Test(Description = "Возврат Null если отсутствует клиент в заказе")]
		public void GetContact_WhenNoClientInOrder_ThenReturnsNull()
		{
			// arrange
			// Client = null
			Order order = new Order();

			// act
			var contact = order.GetContact();

			// assert
			Assert.That(contact, Is.Null);
		}

		[Test(Description = "Возврат Null если самовывоз и у клиента нет контактов")]
		public void GetContact_WhenSelfdeliveryAndNoContactsInClient_ThenReturnsNull()
		{
			// arrange
			var client = Substitute.For<Counterparty>();

			Order order = new Order {
				SelfDelivery = true
			};
			order.UpdateClient(client, _contractUpdater, out var message);

			// act
			var contact = order.GetContact();

			// assert
			Assert.That(contact, Is.Null);
		}

		[Test(Description = "Возврат номера мобильного телефона клиента если самовывоз и у клиента есть мобильный номер")]
		public void GetContact_WhenSelfdeliveryAndClientHasMobilePhoneNumber_ThenReturnsClientsMobilePhoneNumber()
		{
			// arrange
			var client = Substitute.For<Counterparty>();
			client.Phones.Returns<IList<Phone>>(
				new List<Phone> {
					new Phone { Number = "8121234567" },
					new Phone { Number = "9211234567" }
				}
			);

			Order order = new Order {
				SelfDelivery = true
			};
			order.UpdateClient(client, _contractUpdater, out var message);

			// act
			var contact = order.GetContact();

			// assert
			Assert.That(contact, Is.EqualTo("+79211234567"));
		}

		[Test(Description = "Возврат электронного адреса клиента если самовывоз и у клиента есть не мобильный номер и эл.адрес")]
		public void GetContact_WhenSelfdeliveryAndClientHasNotMobilePhoneNumberAndEMail_ThenReturnsClientsEMail()
		{
			// arrange
			var client = Substitute.For<Counterparty>();
			client.Phones.Returns<IList<Phone>>(
				new List<Phone> {
					new Phone { Number = "8121234567" }
				}
			);
			client.Emails.Returns<IList<Email>>(
				new List<Email> {
					new Email { Address = "123@dsd.dss" }
				}
			);

			Order order = new Order {
				SelfDelivery = true
			};
			order.UpdateClient(client, _contractUpdater, out var message);

			// act
			var contact = order.GetContact();

			// assert
			Assert.That(contact, Is.EqualTo("123@dsd.dss"));
		}

		[Test(Description = "Возврат электронного адреса клиента если самовывоз и у клиента есть мобильный номер и эл.адрес")]
		public void GetContact_WhenSelfdeliveryAndClientHasMobilePhoneNumberAndEMail_ThenReturnsClientsEMail()
		{
			// arrange
			var client = Substitute.For<Counterparty>();
			client.Phones.Returns<IList<Phone>>(
				new List<Phone> {
					new Phone { Number = "9211234567" }
				}
			);
			client.Emails.Returns<IList<Email>>(
				new List<Email> {
					new Email { Address = "123@dsd.dss" }
				}
			);

			Order order = new Order {
				SelfDelivery = true
			};
			order.UpdateClient(client, _contractUpdater, out var message);

			// act
			var contact = order.GetContact();

			// assert
			Assert.That(contact, Is.EqualTo("+79211234567"));
		}

		[Test(Description = "Возврат мобильного телефона точки доставки если не самовывоз, у точки доставки есть мобильный номер и у клиента есть эл.адрес")]
		public void GetContact_WhenNotSelfdeliveryAndClientHasEMailAndDeliveryPointHasMobilePhoneNumber_ThenReturnsDeliveryPointsMobilePhoneNumber()
		{
			// arrange
			var client = Substitute.For<Counterparty>();
			client.Emails.Returns<IList<Email>>(
				new List<Email> {
					new Email { Address = "123@dsd.dss" }
				}
			);

			var dp = Substitute.For<DeliveryPoint>();
			dp.Phones.Returns<IList<Phone>>(
				new List<Phone> {
					new Phone { Number = "9211234567" }
				}
			);

			var order = new Order();
			order.UpdateClient(client, _contractUpdater, out var message);
			order.UpdateDeliveryPoint(dp, _contractUpdater);

			// act
			var contact = order.GetContact();

			// assert
			Assert.That(contact, Is.EqualTo("+79211234567"));
		}

		[Test(Description = "Возврат электронного адреса клиента если не самовывоз, у точки доставки есть НЕ мобильный номер и у клиента есть эл.адрес")]
		public void GetContact_WhenNotSelfdeliveryAndClientHasEMailAndDeliveryPointHasNotMobilePhoneNumber_ThenReturnsClientsEMail()
		{
			// arrange
			var client = Substitute.For<Counterparty>();
			client.Emails.Returns<IList<Email>>(
				new List<Email> {
					new Email { Address = "123@dsd.dss" }
				}
			);

			var dp = Substitute.For<DeliveryPoint>();
			dp.Phones.Returns<IList<Phone>>(
				new List<Phone> {
					new Phone { Number = "8121234567" }
				}
			);

			var order = new Order();
			order.UpdateClient(client, _contractUpdater, out var message);
			order.UpdateDeliveryPoint(dp, _contractUpdater);

			// act
			var contact = order.GetContact();

			// assert
			Assert.That(contact, Is.EqualTo("123@dsd.dss"));
		}

		[Test(Description = "Возврат любого номера из точки доставки если не самовывоз, у точки доставки есть НЕ мобильный номер и у клиента нет контактов")]
		public void GetContact_WhenNotSelfdeliveryAndClientHasNoContactsAndDeliveryPointHasNotMobilePhoneNumber_ThenReturnsDeliveryPointsNotMobilePhoneNumber()
		{
			// arrange
			var client = Substitute.For<Counterparty>();
			var dp = Substitute.For<DeliveryPoint>();
			dp.Phones.Returns<IList<Phone>>(
				new List<Phone> {
					new Phone { Number = "8121234567" }
				}
			);

			var order = new Order();
			order.UpdateClient(client, _contractUpdater, out var message);
			order.UpdateDeliveryPoint(dp, _contractUpdater);

			// act
			var contact = order.GetContact();

			// assert
			Assert.That(contact, Is.EqualTo("+78121234567"));
		}

		[Test(Description = "Возврат телефона для чеков точки доставки если он есть")]
		public void GetContact_WhenDeliveryPointNumberForReceiptsExist_ThenReturnsNumberForReceipts()
		{
			// arrange
			var client = Substitute.For<Counterparty>();

			var pt = Substitute.For<PhoneType>();
			pt.PhonePurpose = PhonePurpose.ForReceipts;

			var dp = Substitute.For<DeliveryPoint>();
			dp.Phones.Returns<IList<Phone>>(
				new List<Phone> {
					new Phone { Number = "1234567", PhoneType = pt}
				}
			);

			var order = new Order();
			order.UpdateClient(client, _contractUpdater, out var message);
			order.UpdateDeliveryPoint(dp, _contractUpdater);

			// act
			var contact = order.GetContact();

			// assert
			Assert.That(contact, Is.EqualTo("+71234567"));
		}

		[Test(Description = "Возврат e-mail не для чеков или счетов, если отсутствуют мобильные телефоны и телефоны и email для чеков и счетов")]
		public void GetContact_WhenNoAnyMobilePhonesANDNoAnyPhonesOREmailsForBillsORReceipts_ThenReturnsEmailNotForReceiptsORBills()
		{
			// arrange
			var client = Substitute.For<Counterparty>();

			var et = Substitute.For<EmailType>();
			et.EmailPurpose = EmailPurpose.Default;

			client.Emails.Returns<IList<Email>>(
			new List<Email> {
				new Email { Address = "123@dsd.dss",
					EmailType = et }
				}
			);

			client.Phones.Returns<IList<Phone>>(
			new List<Phone> {
				new Phone { Number = "8121234567",}
				}
			);

			var dp = Substitute.For<DeliveryPoint>();
			dp.Phones.Returns<IList<Phone>>(
				new List<Phone> {
					new Phone { Number = "8121234567",}
				}
			);

			var order = new Order();
			order.UpdateClient(client, _contractUpdater, out var message);
			order.UpdateDeliveryPoint(dp, _contractUpdater);

			// act
			var contact = order.GetContact();

			// assert
			Assert.That(contact, Is.EqualTo("123@dsd.dss"));
		}
	}
}
