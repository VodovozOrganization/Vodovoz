using System.Collections.Generic;

namespace DiadocApi.Client.Models
{
	/// <summary>
	/// Документ, прикладываемый к сообщению
	/// </summary>
	public class DocumentAttachmentModel
	{
		public string TypeNamedId { get; set; }
		public string Function { get; set; }
		public string Version { get; set; }
		public string Comment { get; set; }
		public string CustomDocumentId { get; set; }
		public bool NeedRecipientSignature { get; set; }
		public bool NeedReceipt { get; set; }
		public string Content { get; set; }
		public string Signature { get; set; }
		public Dictionary<string, string> Metadata { get; set; } = new Dictionary<string, string>();
	}
}
