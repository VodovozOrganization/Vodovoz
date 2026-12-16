using Gamma.Utilities;
using QS.Extensions.Observable.Collections.List;
using QS.ViewModels.Widgets;
using System;
using System.Collections.Generic;
using System.Linq;
using Vodovoz.Models.Cash;

namespace Vodovoz.ViewModels.Cash.Reports
{
	/// <summary>
	/// Выбор и порядок группировок отчёта ДДС и ДДР
	/// </summary>
	public sealed class CashFlowReportGroupingsViewModel : LeftRightListViewModel
	{
		private readonly IReadOnlyList<LeftRightListItemViewModel> _orderedItems;

		/// <summary>
		/// Создаёт модель с доступными группировками
		/// </summary>
		/// <param name="groupings">Доступные группировки в исходном порядке</param>
		public CashFlowReportGroupingsViewModel(IEnumerable<CashFlowReportGrouping> groupings)
		{
			_orderedItems = (groupings ?? throw new ArgumentNullException(nameof(groupings)))
				.Select(x => new LeftRightListItemViewModel<CashFlowReportGrouping>(x, grouping => grouping.GetEnumTitle()))
				.ToArray();

			LeftItems = new ObservableList<LeftRightListItemViewModel>(_orderedItems);
		}

		/// <summary>
		/// Возможность перенести все выделенные группировки в выбранные
		/// </summary>
		public override bool CanMoveRight
		{
			get
			{
				var movingItems = SelectedLeftItems.ToArray();

				return movingItems.Length > 0
					&& movingItems.All(x => LeftItems.Contains(x))
					&& CanSelectTogether(GetGroupings(RightItems.Concat(movingItems)).ToArray());
			}
		}

		/// <summary>
		/// Выбранные группировки в порядке вложенности
		/// </summary>
		/// <returns>Выбранные группировки</returns>
		public IEnumerable<CashFlowReportGrouping> GetRightItems() => GetGroupings(RightItems);

		/// <inheritdoc/>
		protected override void MoveLeft()
		{
			foreach(var item in SelectedRightItems.ToArray())
			{
				RightItems.Remove(item);
				LeftItems.Insert(_orderedItems.TakeWhile(x => x != item).Count(x => LeftItems.Contains(x)), item);
			}

			OnPropertyChanged(nameof(CanMoveRight));
		}

		private static IEnumerable<CashFlowReportGrouping> GetGroupings(IEnumerable<LeftRightListItemViewModel> items)
		{
			return items.Cast<LeftRightListItemViewModel<CashFlowReportGrouping>>().Select(x => x.Content);
		}

		private bool CanSelectTogether(IReadOnlyCollection<CashFlowReportGrouping> groupings)
		{
			return groupings.Count <= RightItemsMaximum
				&& !(groupings.Contains(CashFlowReportGrouping.CfoSubdivision) && groupings.Contains(CashFlowReportGrouping.CfzSubdivision));
		}
	}
}
