using System;
using System.Collections.Generic;
using System.Linq;
using DateTimeHelpers;
using QS.Project.Filter;
using Vodovoz.Core.Domain.Sale;

namespace Vodovoz.ViewModels.Journals.FilterViewModels.Sales
{
	public class OnlineOrderTemplatesStatusChangedJournalFilterViewModel
		: FilterViewModelBase<OnlineOrderTemplatesStatusChangedJournalFilterViewModel>
	{
		private DateTime? _startDate;
		private DateTime? _endDate;
		private IEnumerable<OnlineOrderTemplateStatusChangedType> _selectedStatusChangedTypes;

		public OnlineOrderTemplatesStatusChangedJournalFilterViewModel()
		{
			var today = DateTime.Today;
			var daysInMonth = DateTime.DaysInMonth(today.Year, today.Month);
			
			_startDate = new DateTime(today.Year, today.Month, 1);
			_endDate = new DateTime(today.Year, today.Month, daysInMonth);
			
			_selectedStatusChangedTypes = new List<OnlineOrderTemplateStatusChangedType>
			{
				OnlineOrderTemplateStatusChangedType.ToPause,
				OnlineOrderTemplateStatusChangedType.ToArchive
			};
		}
		
		public DateTime? StartDate
		{
			get => _startDate;
			set => UpdateFilterField(ref _startDate, value);
		}

		public DateTime? EndDate
		{
			get => _endDate;
			set => UpdateFilterField(ref _endDate, value);
		}

		public IEnumerable<OnlineOrderTemplateStatusChangedType> SelectedStatusChangedTypes
		{
			get => _selectedStatusChangedTypes;
			set => UpdateFilterField(ref _selectedStatusChangedTypes, value);
		}
	}
}
