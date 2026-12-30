using System.Text.Json.Serialization;

namespace Mindbox.Library.Contracts
{
	/// <summary>
	/// Ответ операции GetOrderInfo
	/// </summary>
	public sealed class MindboxGetOrderInfoResponse
	{
		/// <summary>
		/// Статус ответа Mindbox
		/// </summary>
		[JsonPropertyName("status")]
		public string Status { get; set; }

		/// <summary>
		/// Данные заказа
		/// </summary>
		[JsonPropertyName("order")]
		public MindboxGetOrderInfoOrder Order { get; set; }
	}
}
