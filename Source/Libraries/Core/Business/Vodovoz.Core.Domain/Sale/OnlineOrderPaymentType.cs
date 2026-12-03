using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Vodovoz.Core.Domain.Sale
{
	/// <summary>
	/// Формы оплат онлайн заказа
	/// </summary>
	[JsonConverter(typeof(JsonStringEnumConverter))]
	public enum OnlineOrderTemplatePaymentType
	{
		/// <summary>
		/// Наличная
		/// </summary>
		[Display(Name = "Наличная")]
		Cash,

		/// <summary>
		/// Терминал
		/// </summary>
		[Display(Name = "Терминал")]
		Terminal,

		/// <summary>
		/// Оплачено онлайн
		/// </summary>
		[Display(Name = "Оплата онлайн")]
		PaidOnline,

		/// <summary>
		/// СБП
		/// </summary>
		[Display(Name = "СБП")]
		Sbp
	}
}
