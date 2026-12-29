using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Core.Domain.Results;
using Vodovoz.Core.Domain.Sale;
using Vodovoz.Domain.Orders;
using Vodovoz.Errors.Orders;
using Vodovoz.Settings.OnlineOrders;
using VodovozBusiness.Services.Orders;

namespace Vodovoz.Core.Application.Orders.Services
{
	public class OnlineOrderStateHandler : IOnlineOrderStateHandler
	{
		private readonly IOnlineOrderCancellationReasonSettings _onlineOrderCancellationReasonSettings;

		public OnlineOrderStateHandler(
			IOnlineOrderCancellationReasonSettings onlineOrderCancellationReasonSettings
			)
		{
			_onlineOrderCancellationReasonSettings =
				onlineOrderCancellationReasonSettings ?? throw new ArgumentNullException(nameof(onlineOrderCancellationReasonSettings));
		}
		
		public void New(
			IUnitOfWork uow,
			OnlineOrder onlineOrder,
			bool isAutoOrderEnabled
		)
		{
			if(isAutoOrderEnabled)
			{
				var onlineOrderTimers = uow.GetAll<OnlineOrderTimers>()
					.FirstOrDefault();

				if(onlineOrderTimers is null)
				{
					throw new InvalidOperationException($"Не найдены временные метки для онлайн заказа, проверьте {nameof(OnlineOrderTimers)}");
				}

				ToSetupTemplate(
					uow,
					onlineOrder,
					(int)onlineOrderTimers.AutoOrderSettingsTime.TotalSeconds,
					OnlineOrderTimestampType.AutoOrderSettingsTime,
					onlineOrder.Created
				);
			}
			else
			{
				if(onlineOrder.OnlineOrderPaymentStatus == OnlineOrderPaymentStatus.UnPaid
					&& onlineOrder.OnlineOrderPaymentType == OnlineOrderPaymentType.PaidOnline)
				{
					onlineOrder.OnlineOrderStatus = OnlineOrderStatus.WaitingForPayment;
				}
				else
				{
					onlineOrder.OnlineOrderStatus = OnlineOrderStatus.New;
				}
			}
		}
		
		public void NewFromTemplate(
			OnlineOrder onlineOrder
		)
		{
			var template = onlineOrder.Template;
			
			if(template is null)
			{
				throw new InvalidOperationException("Нельзя использовать этот метод для обработки онлайн заказа без шаблона!");
			}

			onlineOrder.OnlineOrderStatus = OnlineOrderStatus.NewFromTemplate;
		}

		public void ToAutoOrderDeductionFunds(
			OnlineOrder onlineOrder
		)
		{
			var template = onlineOrder.Template;
			
			if(template is null)
			{
				throw new InvalidOperationException("Нельзя использовать этот метод для обработки онлайн заказа без шаблона!");
			}

			onlineOrder.OnlineOrderStatus = OnlineOrderStatus.AutoOrderDeductionFunds;
		}
		
		public Result ToSetupTemplate(
			IUnitOfWork uow,
			OnlineOrder onlineOrder,
			int timeToSetupInSeconds,
			OnlineOrderTimestampType onlineOrderTimestampType,
			DateTime? startTime = null
			)
		{
			if(!onlineOrder.CanMoveToPendingAutoOrderSettings)
			{
				return Result.Failure(OnlineOrderErrors.CantChangePaymentType);
			}
			
			onlineOrder.OnlineOrderStatus = OnlineOrderStatus.PendingAutoOrderSettings;
			onlineOrder.ClearTimestamps();
			onlineOrder.TemplateSetupTimestamp =
				OnlineOrderTimestamp.Create(startTime ?? DateTime.Now, timeToSetupInSeconds, onlineOrderTimestampType);
			
			uow.Save(onlineOrder.TemplateSetupTimestamp);
			return Result.Success();
		}
		
		public virtual Result ToPayTemplateByCustomer(
			IUnitOfWork uow,
			OnlineOrder onlineOrder,
			int timeToPayInSeconds,
			OnlineOrderTimestampType onlineOrderTimestampType)
		{
			var template = onlineOrder.Template;
			
			if(template is null)
			{
				throw new InvalidOperationException("Нельзя использовать этот метод для обработки онлайн заказа без шаблона!");
			}

			if(!onlineOrder.CanMoveToPayTemplate)
			{
				return Result.Failure(OnlineOrderErrors.CantMoveToPayTemplate());
			}

			template.Status = OnlineOrderTemplateStatus.AwaitingPaymentToken;
			onlineOrder.OnlineOrderStatus = OnlineOrderStatus.WaitingForPayment;
			onlineOrder.ClearTimestamps();
			onlineOrder.TemplatePayTimestamp = OnlineOrderTimestamp.Create(DateTime.Now, timeToPayInSeconds, onlineOrderTimestampType);
			
			uow.Save(onlineOrder.TemplatePayTimestamp);
			return Result.Success();
		}
		
		public void AutoOrderToRequiresAttention(
			IUnitOfWork uow,
			OnlineOrder onlineOrder
			)
		{
			var template = onlineOrder.Template;

			if(template is null)
			{
				throw new InvalidOperationException("Нельзя использовать этот метод для обработки онлайн заказа без шаблона!");
			}

			template.ToRequiresAttention();
			onlineOrder.OnlineOrderStatus = OnlineOrderStatus.New;

			uow.Save(template);
		}

		public async Task CancelAsync(IUnitOfWork uow, OnlineOrder onlineOrder, CancellationToken cancellationToken)
		{
			onlineOrder.OnlineOrderStatus = OnlineOrderStatus.Canceled;

			var cancellationReasonId = _onlineOrderCancellationReasonSettings.GetDuplicateOnlineOrderCancellationReasonId;
			onlineOrder.OnlineOrderCancellationReason = await uow.Session
				.GetAsync<OnlineOrderCancellationReason>(cancellationReasonId, cancellationToken);
		}
	}
}
