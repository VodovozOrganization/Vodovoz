using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Sale;
using Vodovoz.Services.Logistics;
using VodovozBusiness.Domain.Sale;
using VodovozBusiness.EntityRepositories.Sale;
using VodovozBusiness.Factories;
using VodovozBusiness.Nodes;
using VodovozBusiness.Services.Orders;
using VodovozBusiness.Services.Sale;

namespace Vodovoz.Core.Application.Sale
{
	public class OnlineOrdersFromTemplatesCreator : IOnlineOrdersFromTemplatesCreator
	{
		private readonly ILogger<OnlineOrdersFromTemplatesCreator> _logger;
		private readonly IOnlineOrderFactory _onlineOrderFactory;
		private readonly IOnlineOrderTemplateRepository _onlineOrderTemplateRepository;
		private readonly IOnlineOrderValidatorCreator _onlineOrderValidatorCreator;
		private readonly IOnlineOrderStateHandler _onlineOrderStateHandler;
		private readonly IOnlineOrderTemplatePriceUpdater _templatePriceUpdater;
		private readonly IOrderService _orderService;
		private readonly IRouteListService _routeListService;
		private readonly ITemplateNextDeliveryDateGenerator _deliveryDateGenerator;

		public OnlineOrdersFromTemplatesCreator(
			ILogger<OnlineOrdersFromTemplatesCreator> logger,
			IOnlineOrderFactory onlineOrderFactory,
			IOnlineOrderTemplateRepository onlineOrderTemplateRepository,
			IOnlineOrderValidatorCreator onlineOrderValidatorCreator,
			IOnlineOrderStateHandler onlineOrderStateHandler,
			IOnlineOrderTemplatePriceUpdater templatePriceUpdater,
			IOrderService orderService,
			IRouteListService routeListService,
			ITemplateNextDeliveryDateGenerator deliveryDateGenerator
			)
		{
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_onlineOrderFactory = onlineOrderFactory ?? throw new ArgumentNullException(nameof(onlineOrderFactory));
			_onlineOrderTemplateRepository = onlineOrderTemplateRepository ?? throw new ArgumentNullException(nameof(onlineOrderTemplateRepository));
			_onlineOrderValidatorCreator = onlineOrderValidatorCreator ?? throw new ArgumentNullException(nameof(onlineOrderValidatorCreator));
			_onlineOrderStateHandler = onlineOrderStateHandler ?? throw new ArgumentNullException(nameof(onlineOrderStateHandler));
			_templatePriceUpdater = templatePriceUpdater ?? throw new ArgumentNullException(nameof(templatePriceUpdater));
			_orderService = orderService ?? throw new ArgumentNullException(nameof(orderService));
			_routeListService = routeListService ?? throw new ArgumentNullException(nameof(routeListService));
			_deliveryDateGenerator = deliveryDateGenerator ?? throw new ArgumentNullException(nameof(deliveryDateGenerator));
		}

		public async Task CreateAsync(IUnitOfWork uow, CancellationToken cancellationToken)
		{
			_logger.LogInformation("Начинаем работу по созданию онлайн заказов из шаблонов");
			
			//TODO-5696 создание заказов за два дня. Заменить на параметр
			var deliveryDate = DateTime.Today.AddDays(2);
			var activeTemplateIds =
				await _onlineOrderTemplateRepository.GetActiveOnlineOrdersTemplatesForCreateOrdersAsync(uow, deliveryDate, cancellationToken);

			if(!activeTemplateIds.Any())
			{
				_logger.LogInformation("Нет активных шаблонов на обработку...");
				return;
			}

			var templatesWithItems = await _onlineOrderTemplateRepository.GetOnlineOrdersTemplatesDataAsync(
				uow, activeTemplateIds);

			_logger.LogInformation("Всего шаблонов на обработку: {TemplatesCount}", templatesWithItems.Templates.Count());

			foreach(var template in templatesWithItems.Templates)
			{
				var schedule = template.Schedule;
				var nextDeliveryDates = _deliveryDateGenerator.GetTemplateNextDeliveryDates(
					schedule.ScheduleType, schedule.FirstDeliveryDate, schedule.RepeatEveryWeeks, schedule.DayOfMonth);
				template.UpdateDeliveryDates(nextDeliveryDates);
				var templateSumAndSaleItemInfo = await ProcessItems(uow, template, templatesWithItems, cancellationToken);

				var onlineOrder = _onlineOrderFactory.Create(
					uow,
					template,
					templateSumAndSaleItemInfo.TemplateSum,
					deliveryDate,
					templateSumAndSaleItemInfo.SaleItemsWithSum,
					templatesWithItems.PromoSetsLookup[template.Id],
					templatesWithItems.RentPackagesLookup[template.Id]
					);
				
				_onlineOrderStateHandler.NewFromTemplate(onlineOrder);

				var validator = _onlineOrderValidatorCreator.Create(onlineOrder);

				if(validator
					.Validate(uow, true)
					.IsFailure)
				{
					_logger.LogInformation(
						"Автозаказ {OnlineOrderId} не прошел проверки, отправляем на ручное...",
						onlineOrder.Id);
					
					_onlineOrderStateHandler.AutoOrderToRequiresAttention(uow, onlineOrder);
				}
				else if(!onlineOrder.Template.NeedAdvancePayment())
				{
					_logger.LogInformation("Проводим заказ на основе онлайн заказа {OnlineOrderId}", onlineOrder.Id);
					await _orderService.TryCreateOrderFromOnlineOrderAndAcceptAsync(
						uow,
						onlineOrder,
						_routeListService,
						cancellationToken
					);
				}
				else
				{
					_onlineOrderStateHandler.ToAutoOrderDeductionFunds(onlineOrder);
				}
				
				await uow.SaveAsync(onlineOrder, cancellationToken: cancellationToken);
				
				template.LastOnlineOrderId = onlineOrder.Id;
				await uow.SaveAsync(template, cancellationToken: cancellationToken);
				
				await uow.CommitAsync(cancellationToken);
			}
		}

		/// <summary>
		/// Обновление позиций шаблона на момент цен, доставки и скидки за автозаказ.
		/// Т.к. шаблон может находиться активным сколь угодно долго, то за это время могут поменяться цены, условия доставки,
		/// поэтому эти данные нужно обновлять при создании из него онлайн заказа
		/// </summary>
		/// <param name="uow">unit of work</param>
		/// <param name="template">Шаблон автозаказа</param>
		/// <param name="templatesWithItems">Данные по шаблонам и их товарам</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Итоговая сумма шаблона и позиции с их суммами</returns>
		private async Task<(decimal TemplateSum, IEnumerable<(decimal Sum, OnlineOrderTemplateSaleItem SaleItem)> SaleItemsWithSum)> ProcessItems(
			IUnitOfWork uow,
			OnlineOrderTemplate template,
			OnlineOrdersTemplatesData templatesWithItems,
			CancellationToken cancellationToken
			)
		{
			return await _templatePriceUpdater.UpdateTemplatePricesAsync(uow, template, templatesWithItems, cancellationToken);
		}
	}
}
