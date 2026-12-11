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
		/// Есть документ задачи, подписанный клиентом
		/// </summary>
		public bool HasAcceptedDocument { get; set; }

		/// <summary>
		/// Документообороты документов задачи, дошедшие до Такскома
		/// </summary>
		public IList<DocflowSignNode> Docflows { get; set; } = new List<DocflowSignNode>();
	}
}
