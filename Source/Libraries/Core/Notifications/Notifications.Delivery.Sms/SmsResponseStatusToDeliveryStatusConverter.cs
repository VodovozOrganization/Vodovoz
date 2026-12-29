using Notifications.Delivery;
using Sms.External.Interface;

namespace Notifications.Delivery.Sms
{
	/// <summary>
	/// Переводит статус смс-провайдера в статус канала каскада.
	/// </summary>
	/// <remarks>
	/// Смс-провайдер возвращает статус приёма сообщения, а не факт доставки,
	/// поэтому успешный ответ трактуется как <see cref="NotificationDeliveryStatus.Accepted"/>:
	/// финальный статус доставки приходит отдельно и в каскаде не используется.
	/// </remarks>
	public static class SmsResponseStatusToDeliveryStatusConverter
	{
		/// <summary>
		/// Преобразует статус смс-провайдера в результат попытки доставки
		/// </summary>
		public static NotificationDeliveryResult Convert(SmsResponseStatus status)
		{
			if(status.IsSuccefullStatus())
			{
				return NotificationDeliveryResult.Accepted();
			}

			if(IsTemporaryError(status))
			{
				return NotificationDeliveryResult.RetryLater(GetDescription(status));
			}

			return NotificationDeliveryResult.Failed(GetDescription(status));
		}

		/// <summary>
		/// Ошибки, которые имеет смысл повторить позже: кончились деньги, временная недоступность сервиса,
		/// сработали лимиты на отправку
		/// </summary>
		private static bool IsTemporaryError(SmsResponseStatus status)
		{
			switch(status)
			{
				case SmsResponseStatus.Error:
				case SmsResponseStatus.OutOfMoney:
				case SmsResponseStatus.DayMessageLimit:
				case SmsResponseStatus.ServiceIsUnavailable:
				case SmsResponseStatus.DayMessagGeneralLimitToNumberPerDay:
				case SmsResponseStatus.DayMessageLimitToNumberPerMinute:
				case SmsResponseStatus.DayMessageLimitToNumber:
				case SmsResponseStatus.DayMessagGeneralLimitToNumberPerShortTime:
				case SmsResponseStatus.TooManyVerificationCodesSent:
				case SmsResponseStatus.TooManyIncorrectCodesSent:
				case SmsResponseStatus.ServerErro:
				case SmsResponseStatus.TorIp:
				case SmsResponseStatus.WrongCountryIp:
				case SmsResponseStatus.TooManyCountrySent:
				case SmsResponseStatus.TooManyAbroadSent:
				case SmsResponseStatus.TooManyOneIpSent:
				case SmsResponseStatus.SubnetIsBlocked:
				case SmsResponseStatus.LocalIp:
					return true;

				default:
					return false;
			}
		}

		private static string GetDescription(SmsResponseStatus status) =>
			$"Смс-провайдер вернул статус {(int)status}: {status}";
	}
}
