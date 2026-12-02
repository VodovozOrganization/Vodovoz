using System.Collections.Generic;

namespace Vodovoz.ViewModels.TrueMark
{
	/// <summary>
	/// Узел дерева текущей информации из ЧЗ
	/// </summary>
	public class TrueMarkCodeInfoNode
	{
		/// <summary>
		/// Родительский узел
		/// </summary>
		public TrueMarkCodeInfoNode Parent { get; set; }

		/// <summary>
		/// Дочерние узлы
		/// </summary>
		public IList<TrueMarkCodeInfoNode> Children { get; set; } = new List<TrueMarkCodeInfoNode>();

		/// <summary>
		/// Наименование параметра
		/// </summary>
		public string Name { get; set; }

		/// <summary>
		/// Значение параметра
		/// </summary>
		public string Value { get; set; }

		/// <summary>
		/// Код маркировки, которому соответствует узел
		/// </summary>
		public string Code { get; set; }
	}
}
