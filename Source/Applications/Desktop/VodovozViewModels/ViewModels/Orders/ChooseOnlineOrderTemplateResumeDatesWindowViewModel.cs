using System;
using System.Collections.Generic;
using System.Text;
using System.Windows.Input;
using Core.Infrastructure;
using QS.Commands;
using QS.Dialog;
using QS.DomainModel.UoW;
using QS.Navigation;
using QS.ViewModels.Dialog;
using Vodovoz.Core.Domain.Extensions;
using Vodovoz.Core.Domain.Results;
using Vodovoz.Core.Domain.Sale;
using Vodovoz.Domain.Logistic;
using VodovozBusiness.Services.Sale;

namespace Vodovoz.ViewModels.ViewModels.Orders
{
	public class ChooseOnlineOrderTemplateResumeDatesWindowViewModel : WindowDialogViewModelBase
	{
		private readonly ITemplateNextDeliveryDateGenerator _nextDeliveryDateGenerator;
		private readonly OnlineOrderTemplate _template;
		private readonly IInteractiveService _interactiveService;
		private readonly IUnitOfWork _uow;

		public ChooseOnlineOrderTemplateResumeDatesWindowViewModel(
			IUnitOfWork uow,
			OnlineOrderTemplate template,
			INavigationManager navigationManager,
			IInteractiveService interactiveService,
			ITemplateNextDeliveryDateGenerator nextDeliveryDateGenerator
			) : base(navigationManager)
		{
			if(navigationManager is null)
			{
				throw new ArgumentNullException(nameof(navigationManager));
			}
			
			_uow = uow ?? throw new ArgumentNullException(nameof(uow));
			_template = template ??  throw new ArgumentNullException(nameof(template));
			_interactiveService = interactiveService ?? throw new ArgumentNullException(nameof(interactiveService));
			_nextDeliveryDateGenerator = nextDeliveryDateGenerator ?? throw new ArgumentNullException(nameof(nextDeliveryDateGenerator));

			Title = "Возобновить автозаказ";

			Initialize();
		}

		public IReadOnlyList<(DateTime DeliveryDate, string DeliveryScheduleText)> ResumeDates { get; private set; }
		public (DateTime DeliveryDate, string DeliveryScheduleText)? SelectedResumeDate { get; set; }
		
		public ICommand ResumeCommand { get; private set; }
		public ICommand CancelCommand { get; private set; }

		private void Initialize()
		{
			Resizable = false;
			Deletable = false;
			WindowPosition = WindowGravity.None;

			GenerateResumeDates();
			InitializeCommands();
		}

		private void GenerateResumeDates()
		{
			var resumeDatesText = new List<(DateTime, string)>();
			Result<IReadOnlyList<DateTime>> datesResult = null;
			var now = DateTime.Now;

			if(_template.Schedule.ScheduleType == TemplateDeliveryScheduleType.Weekly)
			{
				datesResult = _nextDeliveryDateGenerator.GetDatesForResumeTemplate(
					_uow,
					_template.Schedule.Weekday.Value.ToDayOfWeek(),
					now,
					_template.DeliveryPointId,
					_template.Schedule.DeliveryScheduleId
				);
				
			}
			else
			{
				datesResult = _nextDeliveryDateGenerator.GetDatesForResumeTemplate(
					_uow,
					_template.Schedule.DayOfMonth.Value,
					now,
					_template.DeliveryPointId,
					_template.Schedule.DeliveryScheduleId
				);
			}
			
			if(datesResult.IsFailure)
			{
				_interactiveService.ShowMessage(
					ImportanceLevel.Warning,
					datesResult.GetErrorsString(),
					"Не удалось получить даты для возобновления шаблона автозаказа");
				
				return;
			}
			
			var sb = new StringBuilder();
			var deliverySchedule = _uow.GetById<DeliverySchedule>(_template.Schedule.DeliveryScheduleId);

			foreach(var generatedDate in datesResult.Value)
			{
				var nextDateText = GenerateDateText(sb, deliverySchedule, generatedDate);
				resumeDatesText.Add((generatedDate, nextDateText));
			}
			
			ResumeDates = resumeDatesText;
		}
		
		private void InitializeCommands()
		{
			ResumeCommand = new DelegateCommand(Resume);
			CancelCommand = new DelegateCommand(Cancel);
		}

		private void Resume()
		{
			Close(false, CloseSource.Self);
		}

		private void Cancel()
		{
			Close(false, CloseSource.Cancel);
		}
		
		private string GenerateDateText(StringBuilder sb, DeliverySchedule deliverySchedule, DateTime generatedDate)
		{
			sb.Clear();

			sb.Append($"{generatedDate:dd.MM.yyyy}, ");
			sb.Append($"{generatedDate.DayOfWeek.ConvertToWeekDayName().GetEnumDisplayName().ToLower()} ");
			sb.Append($"{IntervalName.FromAndToWithHyphen(deliverySchedule.From, deliverySchedule.To)}");

			return sb.ToString();
		}
	}
}
