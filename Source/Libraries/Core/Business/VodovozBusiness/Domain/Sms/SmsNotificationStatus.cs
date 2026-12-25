using System.ComponentModel.DataAnnotations;

namespace Vodovoz.Domain.Sms
{
	public enum SmsNotificationStatus
	{
		[Display(Name = "Новое")]
		New,
		[Display(Name = "Приятно")]
		Accepted,
		[Display(Name = "Ошибка")]
		Error,
		[Display(Name = "Отправка просрочена")]
		SendExpired,

		/// <summary>
		/// Канал ответил временной ошибкой, попытку нужно повторить позже тем же каналом
		/// </summary>
		[Display(Name = "Отложена до повтора")]
		Deferred
	}
}
