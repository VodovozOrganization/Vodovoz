using System.Text.Json.Serialization;

namespace Mindbox.Library.Contracts
{
	/// <summary>
	/// Дополнительные поля клиента Mindbox
	/// </summary>
	public sealed class MindboxCustomerCustomFields
	{
		/// <summary>
		/// Форма контрагента
		/// </summary>
		[JsonPropertyName("CounterpartyForm")]
		public string CounterpartyForm { get; set; }

		/// <summary>
		/// Признак тестового клиента
		/// </summary>
		[JsonPropertyName("Customertest")]
		[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
		public bool? CustomerTest { get; set; }
	}
}
