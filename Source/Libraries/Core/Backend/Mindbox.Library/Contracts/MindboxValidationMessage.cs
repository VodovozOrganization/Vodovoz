using System.Text.Json.Serialization;

namespace Mindbox.Library.Contracts
{
	/// <summary>
	/// Сообщение валидации Mindbox
	/// </summary>
	public sealed class MindboxValidationMessage
	{
		/// <summary>
		/// Текст сообщения
		/// </summary>
		[JsonPropertyName("message")]
		public string Message { get; set; }

		/// <summary>
		/// Расположение поля с ошибкой
		/// </summary>
		[JsonPropertyName("location")]
		public string Location { get; set; }
	}
}
