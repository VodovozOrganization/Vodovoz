using System.Collections.Generic;

namespace DiadocApi.Models
{
	/// <summary>
	/// Документ, прикладываемый к сообщению
	/// </summary>
	public class DocumentAttachmentModel
	{
		/// <summary>
		/// Тип документа
		/// </summary>
		public string TypeNamedId { get; set; }

		/// <summary>
		/// Функция документа
		/// </summary>
		public string Function { get; set; }

		/// <summary>
		/// Версия формата документа
		/// </summary>
		public string Version { get; set; }

		/// <summary>
		/// Комментарий
		/// </summary>
		public string Comment { get; set; }

		/// <summary>
		/// Внешний идентификатор документа
		/// </summary>
		public string CustomDocumentId { get; set; }

		/// <summary>
		/// Требуется ли подпись получателя
		/// </summary>
		public bool NeedRecipientSignature { get; set; }

		/// <summary>
		/// Требуется ли извещение о получении
		/// </summary>
		public bool NeedReceipt { get; set; }

		/// <summary>
		/// Содержимое документа в base-64
		/// </summary>
		public string Content { get; set; }

		/// <summary>
		/// Подпись документа в base-64
		/// </summary>
		public string Signature { get; set; }

		/// <summary>
		/// Метаданные документа
		/// </summary>
		public Dictionary<string, string> Metadata { get; set; } = new Dictionary<string, string>();
	}
}
