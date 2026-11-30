using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NUnit.Framework;
using QS.DomainModel.UoW;
using Vodovoz.Core.Application.Orders.Services;
using Vodovoz.Domain.Client;
using Vodovoz.EntityRepositories.Operations;
using Vodovoz.Nodes;
using VodovozBusiness.EntityRepositories.Orders;

namespace VodovozBusinessTests.Domain.Orders
{
	[TestFixture]
	public class FreeLoaderCheckerTests
	{
		[TestCase(1, 1, true, 1, false)]
		[TestCase(2, 1, true, 0, false)]
		[TestCase(3, 1, false, 1, false)]
		[TestCase(4, 1, false, 0, true)]
		[TestCase(5, 0, true, 1, true)]
		[TestCase(6, 0, true, 0, true)]
		[TestCase(7, 0, false, 1, true)]
		[TestCase(8, 0, false, 0, true)]
		[TestCase(9, 2, true, 1, false)]
		[TestCase(10, 2, true, 0, false)]
		[TestCase(11, 2, false, 1, true)]
		[TestCase(12, 2, false, 0, true)]
		public void CanOrderPromoSetForNewClients_ByScenarioTable_ReturnsExpectedResult(
			int scenarioNumber,
			int counterpartyCardsCount,
			bool addressAlreadyUsed,
			int bottlesDebt,
			bool expectedResult)
		{
			// arrange
			var uow = Substitute.For<IUnitOfWork>();
			var deliveryPoint = Substitute.For<DeliveryPoint>();

			var freeLoaderRepository = Substitute.For<IFreeLoaderRepository>();
			freeLoaderRepository
				.GetCounterpartyIdsByPhones(uow, Arg.Any<IEnumerable<string>>())
				.Returns(Enumerable.Range(1, counterpartyCardsCount).ToArray());

			freeLoaderRepository
				.GetPossibleFreeLoadersByAddress(
					uow,
					Arg.Any<int>(),
					deliveryPoint,
					Arg.Any<bool?>())
				.Returns(
					addressAlreadyUsed
						? new[] { Substitute.For<FreeLoaderInfoNode>() }
						: Array.Empty<FreeLoaderInfoNode>());

			var bottlesRepository = Substitute.For<IBottlesRepository>();
			bottlesRepository
				.GetBottlesDebtAtCounterparty(uow, Arg.Any<int?>(), Arg.Any<DateTime?>())
				.Returns(bottlesDebt);

			var checker = new FreeLoaderChecker(
				Substitute.For<ILogger<FreeLoaderChecker>>(),
				freeLoaderRepository,
				bottlesRepository);

			// act
			var result = checker.CanOrderPromoSetForNewClients(
				uow,
				0,
				false,
				deliveryPoint,
				new[] { "9643424080" });

			// assert
			Assert.That(
				result.IsSuccess,
				Is.EqualTo(expectedResult),
				$"Неверный результат для сценария №{scenarioNumber}");
		}

		[Test(Description = "Для самовывоза промонабор для новых клиентов всегда недоступен")]
		public void CanOrderPromoSetForNewClients_WhenSelfDelivery_ReturnsFailure()
		{
			// arrange
			var uow = Substitute.For<IUnitOfWork>();
			var deliveryPoint = Substitute.For<DeliveryPoint>();

			var freeLoaderRepository = Substitute.For<IFreeLoaderRepository>();
			freeLoaderRepository
				.GetCounterpartyIdsByPhones(uow, Arg.Any<IEnumerable<string>>())
				.Returns(Array.Empty<int>());

			var checker = new FreeLoaderChecker(
				Substitute.For<ILogger<FreeLoaderChecker>>(),
				freeLoaderRepository,
				Substitute.For<IBottlesRepository>());

			// act
			var result = checker.CanOrderPromoSetForNewClients(
				uow,
				0,
				true,
				deliveryPoint,
				new[] { "9643424080" });

			// assert
			Assert.That(result.IsFailure, Is.True);
			Assert.That(
				result.Errors.Single(),
				Is.EqualTo(Vodovoz.Errors.Orders.OrderErrors.UnableToShipPromoSetForNewClientsFromSelfDelivery));
		}
	}
}
