using Microsoft.Extensions.DependencyInjection;
using QS.DomainModel.UoW;
using System;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Vodovoz.Core.Domain.Edo;

namespace Edo.Problems.Validation.Sources
{
	/// <summary>
	/// Проверяет наличие других незавершённых задач ЭДО по текущему заказу.
	/// </summary>
	public class DuplicateOrderEdoTaskValidator : OrderEdoValidatorBase
	{
		[Display(Name = "Дубликат ЭДО задачи")]
		public override string Name => "Order.DuplicateEdoTask";

		public override EdoProblemImportance Importance => EdoProblemImportance.Problem;

		public override string Message => "По заказу уже существует другая незавершённая задача ЭДО";

		public override string Description =>
			"Проверяет наличие других незавершённых задач ЭДО по текущему заказу (все статусы, кроме Отменена, Завершена, Отменяется)";

		public override string Recommendation => "Проверьте задачи ЭДО по заказу и отмените дублирующую задачу";

		public override string GetTemplatedMessage(EdoTask edoTask)
		{
			var orderEdoRequest = GetEdoRequest(edoTask);

			if(orderEdoRequest?.Order == null)
			{
				return Message;
			}

			return $"По заказу №{orderEdoRequest.Order.Id} уже существует другая незавершённая задача ЭДО";
		}

		public override bool IsApplicable(EdoTask edoTask)
		{
			if(!base.IsApplicable(edoTask)
				|| EdoTaskStatuses.Inactive.Contains(edoTask.Status)
				|| GetEdoRequest(edoTask)?.Order == null)
			{
				return false;
			}

			switch(edoTask)
			{
				case ReceiptEdoTask receiptTask:
					return receiptTask.ReceiptStatus == EdoReceiptStatus.New;
				case DocumentEdoTask documentTask:
					return documentTask.Stage == DocumentEdoTaskStage.New;
				case TenderEdoTask tenderTask:
					return tenderTask.Stage == TenderEdoTaskStage.New;
				default:
					return false;
			}
		}

		public override Task<EdoValidationResult> ValidateAsync(
			EdoTask edoTask,
			IServiceProvider serviceProvider,
			CancellationToken cancellationToken)
		{
			var orderEdoRequest = GetEdoRequest(edoTask);

			if(orderEdoRequest?.Order == null)
			{
				return Task.FromResult(EdoValidationResult.Valid(this));
			}

			var uowFactory = serviceProvider.GetRequiredService<IUnitOfWorkFactory>();

			using(var uow = uowFactory.CreateWithoutRoot(nameof(DuplicateOrderEdoTaskValidator)))
			{
				var orderId = orderEdoRequest.Order.Id;
				var hasOtherUnfinishedTask = uow.GetAll<FormalEdoRequest>()
					.Any(x =>
						x.Order.Id == orderId
						&& x.Task.Id != edoTask.Id
						&& !EdoTaskStatuses.Inactive.Contains(x.Task.Status));

				return Task.FromResult(
					hasOtherUnfinishedTask
						? EdoValidationResult.Invalid(this)
						: EdoValidationResult.Valid(this));
			}
		}
	}
}
