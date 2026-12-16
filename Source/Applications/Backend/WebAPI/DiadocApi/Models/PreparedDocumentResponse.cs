namespace DiadocApi.Models
{
	/// <summary>
	/// Подготовленный к отправке документ
	/// </summary>
	public class PreparedDocumentResponse
	{
		/// <summary>
		/// Имя файла
		/// </summary>
		public string FileName { get; set; }

		/// <summary>
		/// Содержимое в base-64
		/// </summary>
		public string Content { get; set; }

		/// <summary>
		/// Подпись в base-64
		/// </summary>
		public string Signature { get; set; }
	}
}
