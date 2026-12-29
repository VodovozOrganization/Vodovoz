using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Edo.Common;
using EdoNotifications.Application.Factories;
using EdoNotifications.Contracts;
using Notifications.Infrastructure;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.Edo.NotificationSettings;

namespace Edo.Problem.Routine.Services.ReceiptContactProblem
{
	public class ReceiptContactProblemNotificationService : IReceiptContactProblemNotificationService
	{
		private const string _contactNotFoundText = "не найден";

		private readonly INotificationPublisher<EdoNotificationMessage> _notificationPublisher;
		private readonly IEdoNotificationMessageFactory _notificationMessageFactory;
		private readonly IReceiptContactProblemSourceProvider _problemSourceProvider;
		private readonly IEdoOrderContactProvider _edoOrderContactProvider;

		public ReceiptContactProblemNotificationService(
			INotificationPublisher<EdoNotificationMessage> notificationPublisher,
			IEdoNotificationMessageFactory notificationMessageFactory,
			IReceiptContactProblemSourceProvider problemSourceProvider,
			IEdoOrderContactProvider edoOrderContactProvider)
		{
			_notificationPublisher = notificationPublisher
				?? throw new ArgumentNullException(nameof(notificationPublisher));
			_notificationMessageFactory = notificationMessageFactory
				?? throw new ArgumentNullException(nameof(notificationMessageFactory));
			_problemSourceProvider = problemSourceProvider
				?? throw new ArgumentNullException(nameof(problemSourceProvider));
			_edoOrderContactProvider = edoOrderContactProvider
				?? throw new ArgumentNullException(nameof(edoOrderContactProvider));
		}

		public Task<bool> TryNotifyAsync(
			IUnitOfWork unitOfWork,
			ReceiptEdoTask receiptTask,
			EdoTaskProblem problem,
			int orderId,
			int retryCount,
			CancellationToken cancellationToken)
		{
			if(unitOfWork == null)
			{
				throw new ArgumentNullException(nameof(unitOfWork));
			}

			if(receiptTask == null)
			{
				throw new ArgumentNullException(nameof(receiptTask));
			}

			if(problem == null)
			{
				throw new ArgumentNullException(nameof(problem));
			}

			var notification = _notificationMessageFactory.Create<ReceiptContactInvalidEdoNotificationSetting>(
				("ProblemName", _problemSourceProvider.GetNotificationName(problem.SourceName)),
				("Contact", GetContactText(receiptTask)),
				("OrderId", orderId.ToString(CultureInfo.InvariantCulture)),
				("EdoTaskId", receiptTask.Id.ToString(CultureInfo.InvariantCulture)),
				("ProblemId", problem.Id.ToString(CultureInfo.InvariantCulture)),
				("RetryCount", retryCount.ToString(CultureInfo.InvariantCulture)));

			return _notificationPublisher.TryPublishAsync(unitOfWork, notification, cancellationToken);
		}

		/// <summary>
		/// Возвращает текущий контакт заказа, для которого возникла проблема,
		/// или текст, если контакт не найден.
		/// </summary>
		private string GetContactText(ReceiptEdoTask receiptTask)
		{
			var order = receiptTask.FormalEdoRequest?.Order;
			if(order == null)
			{
				return _contactNotFoundText;
			}

			try
			{
				var contact = _edoOrderContactProvider.GetContact(order);
				var contactText = contact?.StringValue;

				if(string.IsNullOrWhiteSpace(contactText))
				{
					return _contactNotFoundText;
				}

				return contactText != contactText.Trim()
					? $"\"{contactText}\""
					: contactText;
			}
			catch(OrderContactMissingException)
			{
				return _contactNotFoundText;
			}
		}
	}
}
