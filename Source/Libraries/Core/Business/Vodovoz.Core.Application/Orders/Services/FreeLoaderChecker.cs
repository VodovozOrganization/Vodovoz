using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.Extensions.Logging;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Extensions;
using Vodovoz.Core.Domain.Results;
using Vodovoz.Domain.Client;
using Vodovoz.EntityRepositories.Operations;
using Vodovoz.Nodes;
using VodovozBusiness.EntityRepositories.Orders;
using VodovozBusiness.Services.Orders;

namespace Vodovoz.Core.Application.Orders.Services
{
	public class FreeLoaderChecker : IFreeLoaderChecker
	{
		private const int MaxOrdersInMessage = 10;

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

		public Result CheckFreeLoaderOrder(FreeLoaderCheckRequest request)
		{
			if(request is null)
			{
				throw new ArgumentNullException(nameof(request));
			}

			if(request.IsSelfDelivery)
			{
				_logger.LogInformation("UnableToShipPromoSetForNewClientsFromSelfDelivery");

				var message = Vodovoz.Errors.Orders.OrderErrors
					.UnableToShipPromoSetForNewClientsFromSelfDelivery.Message;

				return Result.Failure(CreateError(
					nameof(Vodovoz.Errors.Orders.OrderErrors.UnableToShipPromoSetForNewClientsFromSelfDelivery),
					message));
			}

			var normalizedPhoneNumbers = NormalizePhoneNumbers(request.PhoneNumbers);

			var counterpartyIds = _freeLoaderRepository
				.GetCounterpartyIdsByPhones(request.UnitOfWork, normalizedPhoneNumbers)
				.ToList();

			// Телефона нет в справочнике - считаем клиента новым
			if(!counterpartyIds.Any())
			{
				return Result.Success();
			}

			var addressPromoOrders = request.DeliveryPoint != null
				? _freeLoaderRepository
					.GetPossibleFreeLoadersByAddress(
						request.UnitOfWork,
						request.OrderId,
						request.DeliveryPoint,
						true)
					.ToList()
				: new List<FreeLoaderInfoNode>();

			// Адрес доставки уже использовался для промонабора для новых клиентов
			if(addressPromoOrders.Any())
			{
				var phonePromoOrders = GetPhonePromoOrders(request, normalizedPhoneNumbers);
				var message = BuildMessage(addressPromoOrders, phonePromoOrders, 0);

				_logger.LogInformation(
					"UnableToShipPromoSetForNewClientsByUsedDeliveryPoint: {Details}",
					message);

				return Result.Failure(
					CreateError(nameof(Vodovoz.Errors.Orders.OrderErrors.UnableToShipPromoSet), message));
			}

			// Долг по таре учитывается, только если телефон однозначно определяет одного клиента
			if(counterpartyIds.Count == 1)
			{
				var bottlesDebt = _bottlesRepository
					.GetBottlesDebtAtCounterparty(request.UnitOfWork, counterpartyIds[0]);

				if(bottlesDebt > 0)
				{
					var phonePromoOrders = GetPhonePromoOrders(request, normalizedPhoneNumbers);
					var message = BuildMessage(
						Array.Empty<FreeLoaderInfoNode>(),
						phonePromoOrders,
						bottlesDebt);

					_logger.LogInformation(
						"UnableToShipPromoSetForNewClientsByBottlesDebt: {Details}",
						message);

					return Result.Failure(
						CreateError(
							nameof(Vodovoz.Errors.Orders.OrderErrors.UnableToShipPromoSetForNewClientsByBottlesDebt),
							message));
				}
			}

			return Result.Success();
		}

		public bool CanOverride(Result result)
		{
			if(result is null)
			{
				throw new ArgumentNullException(nameof(result));
			}

			if(result.IsSuccess)
			{
				return true;
			}

			return !result.Errors.Any(error =>
				error.Code == Vodovoz.Errors.Orders.OrderErrors
					.UnableToShipPromoSetForNewClientsFromSelfDelivery.Code);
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

			var result = CheckFreeLoaderOrder(new FreeLoaderCheckRequest
			{
				UnitOfWork = uow,
				OrderId = 0,
				IsSelfDelivery = isSelfDelivery,
				DeliveryPoint = deliveryPoint,
				PhoneNumbers = phoneNumbers
			});

			if(result.IsSuccess)
			{
				return result;
			}

			_logger.LogInformation(
				"UnableToShipPromoSetForNewClientsFromOnline: {Details}",
				result.GetErrorsString());

			return result;
		}

		private List<FreeLoaderInfoNode> GetPhonePromoOrders(
			FreeLoaderCheckRequest request,
			IEnumerable<string> phoneNumbers)
		{
			var phoneResultByCounterparty = (_freeLoaderRepository
					.GetPossibleFreeLoadersInfoByCounterpartyPhones(
						request.UnitOfWork,
						request.OrderId,
						phoneNumbers)
					?? Enumerable.Empty<FreeLoaderInfoNode>())
				.ToList();

			var excludeOrderIds = phoneResultByCounterparty
				.Select(x => x.OrderId)
				.Concat(new[] { request.OrderId });

			var phoneResultByDeliveryPoint = (_freeLoaderRepository
					.GetPossibleFreeLoadersInfoByDeliveryPointPhones(
						request.UnitOfWork,
						excludeOrderIds,
						phoneNumbers)
					?? Enumerable.Empty<FreeLoaderInfoNode>())
				.ToList();

			return phoneResultByCounterparty
				.Concat(phoneResultByDeliveryPoint)
				.GroupBy(x => x.OrderId)
				.Select(x => x.First())
				.ToList();
		}

		private static string BuildMessage(
			IReadOnlyCollection<FreeLoaderInfoNode> addressPromoOrders,
			IReadOnlyCollection<FreeLoaderInfoNode> phonePromoOrders,
			int bottlesDebt)
		{
			var message = new StringBuilder();

			AppendOrders(
				message,
				"По адресу уже были отгрузки промонаборов:",
				addressPromoOrders);

			AppendOrders(
				message,
				"По телефону уже были промонаборы:",
				phonePromoOrders);

			if(bottlesDebt > 0)
			{
				if(message.Length > 0)
				{
					message.AppendLine();
				}

				message.Append($"Долг по таре: {bottlesDebt} бут.");
			}

			return message.ToString().Trim();
		}

		private static void AppendOrders(
			StringBuilder message,
			string title,
			IReadOnlyCollection<FreeLoaderInfoNode> orders)
		{
			if(orders is null || !orders.Any())
			{
				return;
			}

			if(message.Length > 0)
			{
				message.AppendLine();
			}

			message.AppendLine(title);

			var index = 1;

			foreach(var order in orders.Take(MaxOrdersInMessage))
			{
				var date = order.Date.HasValue
					? $"{order.Date.Value:dd.MM.yyyy}, "
					: string.Empty;

				message.AppendLine($"{index++}. {date}{order.Client}, {order.Address}, {order.Phone}");
			}

			if(orders.Count > MaxOrdersInMessage)
			{
				message.AppendLine($"... и ещё {orders.Count - MaxOrdersInMessage}");
			}
		}

		private static Error CreateError(string fieldName, string message)
		{
			return new Error(typeof(Vodovoz.Errors.Orders.OrderErrors), fieldName, message);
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
