namespace DiadocApi.Client.Models
{
	/// <summary>
	/// Ящик организации в Диадоке
	/// </summary>
	public class OrganizationBoxResponse
	{
		/// <summary>
		/// Полный идентификатор ящика
		/// </summary>
		public string BoxId { get; set; }

		/// <summary>
		/// GUID ящика
		/// </summary>
		public string BoxIdGuid { get; set; }

		/// <summary>
		/// Название ящика
		/// </summary>
		public string Title { get; set; }
	}
}
