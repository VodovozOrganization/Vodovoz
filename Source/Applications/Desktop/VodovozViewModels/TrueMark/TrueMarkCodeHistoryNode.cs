using System.Collections.Generic;
using Vodovoz.Core.Data.Repositories;

namespace Vodovoz.ViewModels.TrueMark
{
	/// <summary>
	/// Узел дерева истории кода маркировки в ДВ
	/// </summary>
	public class TrueMarkCodeHistoryNode
	{
		/// <summary>
		/// Родительский узел
		/// </summary>
		public TrueMarkCodeHistoryNode Parent { get; set; }

		/// <summary>
		/// Дочерние узлы
		/// </summary>
		public IList<TrueMarkCodeHistoryNode> Children { get; set; } = new List<TrueMarkCodeHistoryNode>();

		/// <summary>
		/// Наименование события
		/// </summary>
		public string Title { get; set; }

		/// <summary>
		/// Подробности события
		/// </summary>
		public string Details { get; set; }

		/// <summary>
		/// Дата события
		/// </summary>
		public string Date { get; set; }

		/// <summary>
		/// Тип узла
		/// </summary>
		public TrueMarkCodeHistoryNodeType NodeType { get; set; }

		/// <summary>
		/// Номер связанного заказа
		/// </summary>
		public int? OrderId { get; set; }

		/// <summary>
		/// Номер связанной задачи ЭДО
		/// </summary>
		public int? TaskId { get; set; }

		/// <summary>
		/// Номер документа, в котором использован код
		/// </summary>
		public int? SourceDocumentId { get; set; }

		/// <summary>
		/// Тип документа, в котором использован код
		/// </summary>
		public TrueMarkCodeHistoryProductCodeDocumentType SourceDocumentType { get; set; }

		/// <summary>
		/// Код маркировки для копирования
		/// </summary>
		public string Code { get; set; }
	}
}
