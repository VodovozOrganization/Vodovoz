using System;
using System.Collections.Generic;

namespace Vodovoz.Core.Data.Repositories
{
	/// <summary>
	/// Признаки прохождения документа ЭДО через ЧЗ
	/// </summary>
	public class EdoDocumentSignNode
	{
		/// <summary>
		/// Id документа
		/// </summary>
		public int Id { get; set; }

		/// <summary>
		/// Время подписания клиентом
		/// </summary>
		public DateTime? AcceptTime { get; set; }

		/// <summary>
		/// Документообороты документа, дошедшие до Такскома
		/// </summary>
		public IList<DocflowSignNode> Docflows { get; set; } = new List<DocflowSignNode>();
	}
}
