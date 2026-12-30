using System.Text.Json.Serialization;

namespace Mindbox.Library.Contracts
{
	/// <summary>
	/// Данные клиента Mindbox
	/// </summary>
	public sealed class MindboxCustomer
	{
		/// <summary>
		/// Идентификаторы сущности в Mindbox
		/// </summary>
		[JsonPropertyName("ids")]
		public MindboxCustomerIds Ids { get; set; }

		/// <summary>
		/// Фамилия клиента
		/// </summary>
		[JsonPropertyName("lastName")]
		public string LastName { get; set; }

		/// <summary>
		/// Имя клиента
		/// </summary>
		[JsonPropertyName("firstName")]
		public string FirstName { get; set; }

		/// <summary>
		/// Отчество клиента
		/// </summary>
		[JsonPropertyName("middleName")]
		public string MiddleName { get; set; }

		/// <summary>
		/// Полное имя клиента
		/// </summary>
		[JsonPropertyName("fullName")]
		public string FullName { get; set; }

		/// <summary>
		/// Мобильный телефон клиента
		/// </summary>
		[JsonPropertyName("mobilePhone")]
		public string MobilePhone { get; set; }

		/// <summary>
		/// Электронная почта клиента
		/// </summary>
		[JsonPropertyName("email")]
		public string Email { get; set; }

		/// <summary>
		/// Дополнительные поля клиента
		/// </summary>
		[JsonPropertyName("customFields")]
		public MindboxCustomerCustomFields CustomFields { get; set; }
	}
}
