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

namespace Vodovoz.Core.Application.Payments.PaymentsByToken.AutoCharging
{
	/// <inheritdoc cref="IPaymentByTokenChargeSuccessHandler"/>
	public class PaymentByTokenChargeSuccessHandler : IPaymentByTokenChargeSuccessHandler
	{
		private readonly ILogger<PaymentByTokenChargeSuccessHandler> _logger;
		private readonly IOutboxNotificationPublisher<CustomerNotificationDomainEvent> _notificationPublisher;

		public PaymentByTokenChargeSuccessHandler(
			ILogger<PaymentByTokenChargeSuccessHandler> logger,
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

			// списание по токену выполняется из мобильного приложения (CloudPayments):
			// источник оплаты - FromMobileApp, номер оплаты - Id самого онлайн заказа
			onlineOrder.UpdateOnlineOrderPaymentData(
				uow,
				OnlineOrderPaymentType.PaidOnline,
				OnlinePaymentSource.FromMobileApp,
				OnlineOrderPaymentStatus.Paid,
				null,
				onlineOrder.Id);

			await uow.SaveAsync(onlineOrder, cancellationToken: cancellationToken);

			await TryRecoverTemplateAsync(uow, onlineOrder.Template, cancellationToken);

			await TryPublishOrderPaidNotificationAsync(uow, onlineOrder, cancellationToken);

			_logger.LogInformation(
				"Успешное списание по токену по автозаказу: заказ {OnlineOrderId}, шаблон {TemplateId}",
				onlineOrder.Id,
				onlineOrder.Template?.Id);

			// TODO-5904 [5696]: полный контракт "онлайн заказ оплачен" (статусы/суммы/timestamp) - уточнить у владельца 5696
		}

		private async Task TryRecoverTemplateAsync(
			IUnitOfWork uow,
			OnlineOrderTemplate template,
			CancellationToken cancellationToken
			)
		{
			if(template is null)
			{
				return;
			}

			// токен снова рабочий; RequiresAttention из-за оплаты снимается,
			// Paused остаётся Paused (токен при этом чинится)
			template.ResolvePaymentProblem();

			if(template.PaymentByToken is not null)
			{
				await uow.SaveAsync(template.PaymentByToken, cancellationToken: cancellationToken);
			}

			await uow.SaveAsync(template, cancellationToken: cancellationToken);

			_logger.LogInformation(
				"Шаблон {TemplateId} в статусе {TemplateStatus} после успешного списания по токену",
				template.Id,
				template.Status);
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
