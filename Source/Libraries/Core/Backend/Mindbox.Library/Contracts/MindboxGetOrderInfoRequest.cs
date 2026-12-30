using System.Text.Json.Serialization;

namespace Mindbox.Library.Contracts
{
	/// <summary>
	/// Запрос операции GetOrderInfo
	/// </summary>
	public sealed class MindboxGetOrderInfoRequest
	{
		/// <summary>
		/// Данные заказа
		/// </summary>
		[JsonPropertyName("order")]
		public MindboxGetOrderInfoRequestOrder Order { get; set; }
	}
}
