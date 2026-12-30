using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Mindbox.Library.Contracts
{
	/// <summary>
	/// Ответ Mindbox на операцию
	/// </summary>
	public sealed class MindboxResponse
	{
		/// <summary>
		/// Статус ответа Mindbox
		/// </summary>
		[JsonPropertyName("status")]
		public string Status { get; set; }

		/// <summary>
		/// Текст ошибки Mindbox
		/// </summary>
		[JsonPropertyName("errorMessage")]
		public string ErrorMessage { get; set; }

		/// <summary>
		/// Идентификатор ошибки Mindbox
		/// </summary>
		[JsonPropertyName("errorId")]
		public string ErrorId { get; set; }

		/// <summary>
		/// HTTP-код ответа Mindbox
		/// </summary>
		[JsonPropertyName("httpStatusCode")]
		public string HttpStatusCode { get; set; }

		/// <summary>
		/// Сообщения валидации Mindbox
		/// </summary>
		[JsonPropertyName("validationMessages")]
		public List<MindboxValidationMessage> ValidationMessages { get; set; }
	}
}
