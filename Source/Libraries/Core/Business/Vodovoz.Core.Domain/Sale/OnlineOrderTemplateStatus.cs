using System.ComponentModel.DataAnnotations;

namespace Vodovoz.Core.Domain.Sale
{
	/// <summary>
	/// Статус шаблона автозаказа
	/// </summary>
	public enum OnlineOrderTemplateStatus
	{
		/// <summary>
		/// Только что создан
		/// </summary>
		[Display(Name = "Новый")]
		New,

		/// <summary>
		/// Ожидание привязки токена оплаты
		/// </summary>
		[Display(Name = "Ожидание привязки токена оплаты")]
		AwaitingPaymentToken,

		/// <summary>
		/// Активен
		/// </summary>
		[Display(Name = "Активен")]
		Active,

		/// <summary>
		/// Остановлен
		/// </summary>
		[Display(Name = "Остановлен")]
		Paused,

		/// <summary>
		/// Есть проблема с параметрами(интервал недоступен, номенклатура заархивирована и т.д.)
		/// </summary>
		[Display(Name = "Требуются изменения параметров шаблона автозаказа")]
		RequiresAttention,

		/// <summary>
		/// Архивирован
		/// </summary>
		[Display(Name = "Архивирован")]
		Archived
	}
}
