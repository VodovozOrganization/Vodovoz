using System;
using System.Threading;
using System.Threading.Tasks;
using CustomerNotifications.Contracts;
using Microsoft.Extensions.Logging;
using Notifications.Infrastructure;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Core.Domain.Orders.OrderEnums;
using Vodovoz.Core.Domain.Sale;
using Vodovoz.Domain.Orders;

namespace Vodovoz.Core.Application.Payments.RecurrentPayments.AutoCharging
{
	/// <inheritdoc cref="IRecurrentPaymentChargeSuccessHandler"/>
	public class RecurrentPaymentChargeSuccessHandler : IRecurrentPaymentChargeSuccessHandler
	{
		private readonly ILogger<RecurrentPaymentChargeSuccessHandler> _logger;
		private readonly IOutboxNotificationPublisher<CustomerNotificationDomainEvent> _notificationPublisher;

		public RecurrentPaymentChargeSuccessHandler(
			ILogger<RecurrentPaymentChargeSuccessHandler> logger,
			IOutboxNotificationPublisher<CustomerNotificationDomainEvent> notificationPublisher)
		{
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_notificationPublisher = notificationPublisher
				?? throw new ArgumentNullException(nameof(notificationPublisher));
		}

		/// <inheritdoc/>
		public async Task HandleAsync(
			IUnitOfWork uow,
			OnlineOrder onlineOrder,
			CancellationToken cancellationToken)
		{
			if(onlineOrder is null)
			{
				throw new ArgumentNullException(nameof(onlineOrder));
			}

			onlineOrder.UpdateOnlineOrderPaymentData(
				uow,
				OnlineOrderPaymentType.PaidOnline,
				onlineOrder.OnlinePaymentSource,
				OnlineOrderPaymentStatus.Paid,
				null,
				onlineOrder.OnlinePayment,
				null);

			await uow.SaveAsync(onlineOrder, cancellationToken: cancellationToken);

			TryRecoverTemplateFromPaymentProblem(onlineOrder.Template);

			await TryPublishOrderPaidNotificationAsync(uow, onlineOrder, cancellationToken);

			_logger.LogInformation(
				"Успешное рекуррентное списание по автозаказу: заказ {OnlineOrderId}, шаблон {TemplateId}",
				onlineOrder.Id,
				onlineOrder.Template?.Id);

			// TODO-5904 [5696]: полный контракт "онлайн заказ оплачен" (статусы/суммы/timestamp) - уточнить у владельца 5696
		}

		private void TryRecoverTemplateFromPaymentProblem(OnlineOrderTemplate template)
		{
			if(template is null || template.Status != OnlineOrderTemplateStatus.PaymentProblem)
			{
				return;
			}

			template.Status = OnlineOrderTemplateStatus.Active;

			_logger.LogInformation(
				"Возобновлен шаблон автозаказа {TemplateId} после успешного списания по токену",
				template.Id);
		}

		private async Task TryPublishOrderPaidNotificationAsync(
			IUnitOfWork uow,
			OnlineOrder onlineOrder,
			CancellationToken cancellationToken)
		{
			try
			{
				var notificationEvent = new CustomerNotificationDomainEvent(
					CustomerNotificationEventType.OrderPaid,
					onlineOrderId: onlineOrder.Id);

				await _notificationPublisher.TryPublishAsync(uow, notificationEvent, cancellationToken);
			}
			catch(OperationCanceledException)
			{
				throw;
			}
			catch(Exception ex)
			{
				_logger.LogError(
					ex,
					"Не удалось поставить пуш OrderPaid по заказу {OnlineOrderId}",
					onlineOrder.Id);
			}
		}
	}
}
