using System;
using System.Threading;
using System.Threading.Tasks;
using Notifications.Delivery;
using QS.DomainModel.UoW;

namespace Vodovoz.Services.Notifications
{
	/// <summary>
	/// Привязка клиентов к мессенджерам и отписка от уведомлений
	/// </summary>
	public interface IMessengerBindingService
	{
		/// <summary>
		/// Привязывает мессенджер по одноразовому токену из ссылки
		/// </summary>
		Task<MessengerBindingResult> BindByTokenAsync(
			IUnitOfWork unitOfWork,
			NotificationChannelKind channelKind,
			string externalUserId,
			string token,
			string consentVersion,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Привязывает мессенджер по номеру телефона, которым поделился клиент
		/// </summary>
		Task<MessengerBindingResult> BindByPhoneAsync(
			IUnitOfWork unitOfWork,
			NotificationChannelKind channelKind,
			string externalUserId,
			string phone,
			string consentVersion,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Есть ли у пользователя действующая привязка в канале
		/// </summary>
		bool HasActiveBinding(
			IUnitOfWork unitOfWork,
			NotificationChannelKind channelKind,
			string externalUserId);

		/// <summary>
		/// Отписывает клиента от уведомлений в канале
		/// </summary>
		Task UnbindAsync(
			IUnitOfWork unitOfWork,
			NotificationChannelKind channelKind,
			string externalUserId,
			CancellationToken cancellationToken = default);
	}
}
