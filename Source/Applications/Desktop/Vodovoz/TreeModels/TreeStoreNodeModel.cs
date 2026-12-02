using Gamma.Binding;
using Gtk;
using System;
using System.Collections.Generic;

namespace Vodovoz.TreeModels
{
	/// <summary>
	/// Модель дерева на основе <see cref="TreeStore"/>
	/// </summary>
	/// <typeparam name="TNode">Тип узла дерева</typeparam>
	public class TreeStoreNodeModel<TNode> : GLib.Object, TreeModelImplementor, IyTreeModel
		where TNode : class
	{
		private const int NodeColumn = 0;

		private readonly TreeStore _store;
		private readonly Dictionary<TNode, TreeIter> _iterByNode = new Dictionary<TNode, TreeIter>();

		/// <summary>
		/// Создаёт модель дерева
		/// </summary>
		/// <param name="roots">Корневые узлы</param>
		/// <param name="childrenSelector">Функция получения дочерних узлов</param>
		public TreeStoreNodeModel(
			IEnumerable<TNode> roots,
			Func<TNode, IEnumerable<TNode>> childrenSelector)
		{
			if(roots is null)
			{
				throw new ArgumentNullException(nameof(roots));
			}

			if(childrenSelector is null)
			{
				throw new ArgumentNullException(nameof(childrenSelector));
			}

			_store = new TreeStore(typeof(object));

			foreach(var root in roots)
			{
				AppendNode(TreeIter.Zero, root, childrenSelector);
			}
		}

		/// <summary>
		/// Событие обновления адаптера модели
		/// </summary>
		public event EventHandler RenewAdapter;

		/// <summary>
		/// Адаптер модели дерева
		/// </summary>
		public TreeModel Adapter => _store;

		/// <summary>
		/// Возвращает узел по пути в дереве
		/// </summary>
		/// <param name="path">Путь в дереве</param>
		/// <returns>Узел дерева</returns>
		public object NodeAtPath(TreePath path)
		{
			TreeIter iter;

			return path != null && _store.GetIter(out iter, path)
				? _store.GetValue(iter, NodeColumn)
				: null;
		}

		/// <summary>
		/// Возвращает узел по итератору
		/// </summary>
		/// <param name="iter">Итератор</param>
		/// <returns>Узел дерева</returns>
		public object NodeFromIter(TreeIter iter)
		{
			return _store.GetValue(iter, NodeColumn);
		}

		/// <summary>
		/// Возвращает итератор по узлу
		/// </summary>
		/// <param name="node">Узел дерева</param>
		/// <returns>Итератор</returns>
		public TreeIter IterFromNode(object node)
		{
			return node is TNode typedNode && _iterByNode.TryGetValue(typedNode, out var iter)
				? iter
				: TreeIter.Zero;
		}

		/// <summary>
		/// Возвращает путь по узлу
		/// </summary>
		/// <param name="node">Узел дерева</param>
		/// <returns>Путь в дереве</returns>
		public TreePath PathFromNode(object node)
		{
			var iter = IterFromNode(node);

			return iter.UserData == IntPtr.Zero
				? new TreePath()
				: _store.GetPath(iter);
		}

		/// <summary>
		/// Сообщает об изменении модели
		/// </summary>
		public void EmitModelChanged()
		{
			RenewAdapter?.Invoke(this, EventArgs.Empty);
		}

		/// <summary>
		/// Возвращает тип колонки
		/// </summary>
		/// <param name="index">Индекс колонки</param>
		/// <returns>Тип колонки</returns>
		public GLib.GType GetColumnType(int index)
		{
			return _store.GetColumnType(index);
		}

		/// <summary>
		/// Возвращает итератор по пути
		/// </summary>
		/// <param name="iter">Итератор</param>
		/// <param name="path">Путь в дереве</param>
		/// <returns>Признак успешного получения</returns>
		public bool GetIter(out TreeIter iter, TreePath path)
		{
			return _store.GetIter(out iter, path);
		}

		/// <summary>
		/// Возвращает путь по итератору
		/// </summary>
		/// <param name="iter">Итератор</param>
		/// <returns>Путь в дереве</returns>
		public TreePath GetPath(TreeIter iter)
		{
			return _store.GetPath(iter);
		}

		/// <summary>
		/// Возвращает значение колонки
		/// </summary>
		/// <param name="iter">Итератор</param>
		/// <param name="column">Индекс колонки</param>
		/// <param name="value">Значение</param>
		public void GetValue(TreeIter iter, int column, ref GLib.Value value)
		{
			_store.GetValue(iter, column, ref value);
		}

		/// <summary>
		/// Переходит к следующему итератору
		/// </summary>
		/// <param name="iter">Итератор</param>
		/// <returns>Признак успешного перехода</returns>
		public bool IterNext(ref TreeIter iter)
		{
			return _store.IterNext(ref iter);
		}

		/// <summary>
		/// Возвращает первый дочерний итератор
		/// </summary>
		/// <param name="iter">Итератор</param>
		/// <param name="parent">Родительский итератор</param>
		/// <returns>Признак успешного получения</returns>
		public bool IterChildren(out TreeIter iter, TreeIter parent)
		{
			return _store.IterChildren(out iter, parent);
		}

		/// <summary>
		/// Проверяет наличие дочерних узлов
		/// </summary>
		/// <param name="iter">Итератор</param>
		/// <returns>Признак наличия дочерних узлов</returns>
		public bool IterHasChild(TreeIter iter)
		{
			return _store.IterHasChild(iter);
		}

		/// <summary>
		/// Возвращает количество дочерних узлов
		/// </summary>
		/// <param name="iter">Итератор</param>
		/// <returns>Количество дочерних узлов</returns>
		public int IterNChildren(TreeIter iter)
		{
			return _store.IterNChildren(iter);
		}

		/// <summary>
		/// Возвращает дочерний итератор по индексу
		/// </summary>
		/// <param name="iter">Итератор</param>
		/// <param name="parent">Родительский итератор</param>
		/// <param name="n">Индекс дочернего узла</param>
		/// <returns>Признак успешного получения</returns>
		public bool IterNthChild(out TreeIter iter, TreeIter parent, int n)
		{
			return _store.IterNthChild(out iter, parent, n);
		}

		/// <summary>
		/// Возвращает родительский итератор
		/// </summary>
		/// <param name="iter">Итератор</param>
		/// <param name="child">Дочерний итератор</param>
		/// <returns>Признак успешного получения</returns>
		public bool IterParent(out TreeIter iter, TreeIter child)
		{
			return _store.IterParent(out iter, child);
		}

		/// <summary>
		/// Увеличивает счётчик ссылок узла
		/// </summary>
		/// <param name="iter">Итератор</param>
		public void RefNode(TreeIter iter)
		{
		}

		/// <summary>
		/// Уменьшает счётчик ссылок узла
		/// </summary>
		/// <param name="iter">Итератор</param>
		public void UnrefNode(TreeIter iter)
		{
		}

		/// <summary>
		/// Флаги модели
		/// </summary>
		public TreeModelFlags Flags => _store.Flags;

		/// <summary>
		/// Количество колонок
		/// </summary>
		public int NColumns => _store.NColumns;

		private void AppendNode(TreeIter parent, TNode node, Func<TNode, IEnumerable<TNode>> childrenSelector)
		{
			var iter = parent.UserData == IntPtr.Zero
				? _store.AppendValues(node)
				: _store.AppendValues(parent, node);

			_iterByNode[node] = iter;

			var children = childrenSelector(node);

			if(children is null)
			{
				return;
			}

			foreach(var child in children)
			{
				AppendNode(iter, child, childrenSelector);
			}
		}
	}
}
