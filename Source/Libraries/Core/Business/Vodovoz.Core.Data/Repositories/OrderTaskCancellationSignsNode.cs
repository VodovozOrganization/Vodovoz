using System.Collections.Generic;

namespace Vodovoz.Core.Data.Repositories
{
	/// <summary>
	/// Признаки прохождения документов задачи ЭДО через ЧЗ
	/// </summary>
	public class OrderTaskCancellationSignsNode
	{
		/// <summary>
		/// Есть успешный вывод из оборота по задаче
		/// </summary>
		public bool HasSuccessfulWithdrawal { get; set; }

		/// <summary>
		/// Документы задачи
		/// </summary>
		public IList<EdoDocumentSignNode> Documents { get; set; } = new List<EdoDocumentSignNode>();
	}
}
