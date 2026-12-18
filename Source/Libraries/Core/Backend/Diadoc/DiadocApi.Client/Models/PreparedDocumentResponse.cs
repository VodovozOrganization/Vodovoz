namespace DiadocApi.Client.Models
{
	/// <summary>
	/// Подготовленный к отправке документ
	/// </summary>
	public class PreparedDocumentResponse
	{
		public string FileName { get; set; }
		public string Content { get; set; }
		public string Signature { get; set; }
	}
}
