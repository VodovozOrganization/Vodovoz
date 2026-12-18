namespace DiadocApi.Client.Models
{
	/// <summary>
	/// Данные документа Диадока
	/// </summary>
	public class DocumentResponse
	{
		public string MessageId { get; set; }
		public string EntityId { get; set; }
		public string TypeNamedId { get; set; }
		public string Function { get; set; }
		public string Version { get; set; }
		public string Title { get; set; }
		public string FileName { get; set; }
		public string DocumentDirection { get; set; }
		public bool IsDeleted { get; set; }
	}
}
