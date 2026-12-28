using System.Text.Json.Serialization;

namespace Mindbox.Library.Contracts
{
	/// <summary>
	/// Идентификаторы клиента Mindbox
	/// </summary>
	public sealed class MindboxCustomerIds
	{
		/// <summary>
		/// Внешний идентификатор
		/// </summary>
		[JsonPropertyName("externalid")]
		[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
		public string ExternalId { get; set; }

		/// <summary>
		/// Идентификатор контрагента в тестовом контуре ERP
		/// </summary>
		[JsonPropertyName("erptestID")]
		[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
		public string ErpTestId { get; set; }
	}
}
