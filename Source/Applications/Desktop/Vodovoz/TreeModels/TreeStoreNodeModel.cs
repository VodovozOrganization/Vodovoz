using Gamma.Binding;
using Gtk;
using System;
using System.Collections.Generic;

namespace Vodovoz.TreeModels
{
	/// <summary>
	/// Модель дерева на основе <see cref="TreeStore"/>.
	/// В отличие от рекурсивной модели, все строки хранятся в нативном
	/// <see cref="TreeStore"/>, поэтому GTK корректно пересчитывает и перерисовывает
	/// дерево при раскрытии и сворачивании узлов.
	/// </summary>
	public class TreeStoreNodeModel<TNode> : GLib.Object, TreeModelImplementor, IyTreeModel
		where TNode : class
	{
		private const int NodeColumn = 0;

		private readonly TreeStore _store;
		private readonly Dictionary<TNode, TreeIter> _iterByNode = new Dictionary<TNode, TreeIter>();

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

		public event EventHandler RenewAdapter;

		public TreeModel Adapter => _store;

		public object NodeAtPath(TreePath path)
		{
			TreeIter iter;

			return path != null && _store.GetIter(out iter, path)
				? _store.GetValue(iter, NodeColumn)
				: null;
		}

		public object NodeFromIter(TreeIter iter)
		{
			return _store.GetValue(iter, NodeColumn);
		}

		public TreeIter IterFromNode(object node)
		{
			return node is TNode typedNode && _iterByNode.TryGetValue(typedNode, out var iter)
				? iter
				: TreeIter.Zero;
		}

		public TreePath PathFromNode(object node)
		{
			var iter = IterFromNode(node);

			return iter.UserData == IntPtr.Zero
				? new TreePath()
				: _store.GetPath(iter);
		}

		public void EmitModelChanged()
		{
			RenewAdapter?.Invoke(this, EventArgs.Empty);
		}

		public GLib.GType GetColumnType(int index)
		{
			return _store.GetColumnType(index);
		}

		public bool GetIter(out TreeIter iter, TreePath path)
		{
			return _store.GetIter(out iter, path);
		}

		public TreePath GetPath(TreeIter iter)
		{
			return _store.GetPath(iter);
		}

		public void GetValue(TreeIter iter, int column, ref GLib.Value value)
		{
			_store.GetValue(iter, column, ref value);
		}

		public bool IterNext(ref TreeIter iter)
		{
			return _store.IterNext(ref iter);
		}

		public bool IterChildren(out TreeIter iter, TreeIter parent)
		{
			return _store.IterChildren(out iter, parent);
		}

		public bool IterHasChild(TreeIter iter)
		{
			return _store.IterHasChild(iter);
		}

		public int IterNChildren(TreeIter iter)
		{
			return _store.IterNChildren(iter);
		}

		public bool IterNthChild(out TreeIter iter, TreeIter parent, int n)
		{
			return _store.IterNthChild(out iter, parent, n);
		}

		public bool IterParent(out TreeIter iter, TreeIter child)
		{
			return _store.IterParent(out iter, child);
		}

		public void RefNode(TreeIter iter)
		{
		}

		public void UnrefNode(TreeIter iter)
		{
		}

		public TreeModelFlags Flags => _store.Flags;

		public int NColumns => _store.NColumns;
	}
}
