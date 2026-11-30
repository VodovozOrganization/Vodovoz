using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.Logging;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Extensions;
using Vodovoz.Core.Domain.Results;
using Vodovoz.Domain.Client;
using Vodovoz.EntityRepositories.Operations;
using VodovozBusiness.EntityRepositories.Orders;
using VodovozBusiness.Services.Orders;

namespace Vodovoz.Core.Application.Orders.Services
{
	public class FreeLoaderChecker : IFreeLoaderChecker
	{
		private readonly ILogger<FreeLoaderChecker> _logger;
		private readonly IFreeLoaderRepository _freeLoaderRepository;
		private readonly IBottlesRepository _bottlesRepository;

		public FreeLoaderChecker(
			ILogger<FreeLoaderChecker> logger,
			IFreeLoaderRepository freeLoaderRepository,
			IBottlesRepository bottlesRepository)
		{
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_freeLoaderRepository = freeLoaderRepository ?? throw new ArgumentNullException(nameof(freeLoaderRepository));
			_bottlesRepository = bottlesRepository ?? throw new ArgumentNullException(nameof(bottlesRepository));
		}

		public Result CanOrderPromoSetForNewClients(
			IUnitOfWork uow,
			int orderId,
			bool isSelfDelivery,
			DeliveryPoint deliveryPoint,
			IEnumerable<string> phoneNumbers)
		{
			if(isSelfDelivery)
			{
				_logger.LogInformation("UnableToShipPromoSetForNewClientsFromSelfDelivery");
				return Result.Failure(Vodovoz.Errors.Orders.OrderErrors.UnableToShipPromoSetForNewClientsFromSelfDelivery);
			}

			var normalizedPhoneNumbers = NormalizePhoneNumbers(phoneNumbers);

			var counterpartyIds = _freeLoaderRepository
				.GetCounterpartyIdsByPhones(uow, normalizedPhoneNumbers)
				.ToList();

			// Телефона нет в справочнике - считаем клиента новым
			if(!counterpartyIds.Any())
			{
				return Result.Success();
			}

			// Адрес доставки уже использовался для промонабора для новых клиентов
			if(deliveryPoint != null
				&& _freeLoaderRepository
					.GetPossibleFreeLoadersByAddress(uow, orderId, deliveryPoint, true)
					.Any())
			{
				_logger.LogInformation("UnableToShipPromoSetForNewClientsByUsedDeliveryPoint");
				return Result.Failure(Vodovoz.Errors.Orders.OrderErrors.UnableToShipPromoSet);
			}

			// Долг по таре учитывается, только если телефон однозначно определяет одного клиента
			if(counterpartyIds.Count == 1
				&& _bottlesRepository.GetBottlesDebtAtCounterparty(uow, counterpartyIds[0]) > 0)
			{
				_logger.LogInformation("UnableToShipPromoSetForNewClientsByBottlesDebt");
				return Result.Failure(Vodovoz.Errors.Orders.OrderErrors.UnableToShipPromoSetForNewClientsByBottlesDebt);
			}

			return Result.Success();
		}

		public Result CanOrderPromoSetForNewClientsFromOnline(
			IUnitOfWork uow,
			bool isSelfDelivery,
			int? counterpartyId,
			int? deliveryPointId,
			string digitsNumber = null)
		{
			var counterparty = uow.GetById<Counterparty>(counterpartyId ?? 0);
			var deliveryPoint = uow.GetById<DeliveryPoint>(deliveryPointId ?? 0);

			var phoneNumbers = new List<string>();

			if(counterparty != null)
			{
				phoneNumbers.AddRange(counterparty.Phones.Select(x => x.DigitsNumber));
			}

			if(deliveryPoint != null)
			{
				phoneNumbers.AddRange(deliveryPoint.Phones.Select(x => x.DigitsNumber));
			}

			if(!string.IsNullOrWhiteSpace(digitsNumber))
			{
				phoneNumbers.Add(digitsNumber);
			}

			return CanOrderPromoSetForNewClients(uow, 0, isSelfDelivery, deliveryPoint, phoneNumbers);
		}

		private static List<string> NormalizePhoneNumbers(IEnumerable<string> phoneNumbers)
		{
			if(phoneNumbers == null)
			{
				return new List<string>();
			}

			return phoneNumbers
				.Where(x => !string.IsNullOrWhiteSpace(x))
				.Select(x => x.NormalizePhone())
				.Where(x => !string.IsNullOrWhiteSpace(x))
				.Distinct()
				.ToList();
		}
	}
}
