using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Timers;
using Core.Infrastructure;
using DateTimeHelpers;
using NHibernate;
using NHibernate.Criterion;
using NHibernate.Dialect.Function;
using NHibernate.Transform;
using QS.Dialog;
using QS.DomainModel.UoW;
using QS.Navigation;
using QS.Project.DB;
using QS.Project.Domain;
using QS.Project.Journal;
using QS.Project.Journal.DataLoader;
using QS.Project.Services.FileDialog;
using QS.Services;
using Vodovoz.Core.Domain.Interfaces;
using Vodovoz.Core.Domain.Orders.OnlineOrders;
using Vodovoz.Domain.Client;
using Vodovoz.Domain.Contacts;
using Vodovoz.Domain.Employees;
using Vodovoz.Domain.Logistic;
using Vodovoz.Domain.Orders;
using Vodovoz.Domain.Sale;
using Vodovoz.Filters.ViewModels;
using Vodovoz.TempAdapters;
using Vodovoz.ViewModels.Journals.FilterViewModels.Enums;
using Vodovoz.ViewModels.Journals.FilterViewModels.Orders;
using Vodovoz.ViewModels.Journals.JournalNodes.Orders;
using Vodovoz.ViewModels.ViewModels.Common;
using Vodovoz.ViewModels.ViewModels.Orders;
using Vodovoz.ViewModels.ViewModels.Reports.Orders;
using VodovozBusiness.Domain.Orders;
using VodovozBusiness.Domain.Sale.RequestsForCall;
using Order = Vodovoz.Domain.Orders.Order;

namespace Vodovoz.ViewModels.Journals.JournalViewModels.Orders
{
	public class OnlineOrdersJournalViewModel : JournalViewModelBase
	{
		private const int _minLengthLikeSearch = 3;
		
		private readonly OnlineOrdersJournalFilterViewModel _filterViewModel;
		private readonly ICommonServices _commonServices;
		private readonly IGtkTabsOpener _gtkTabsOpener;
		private readonly int _autoRefreshInterval = 30;
		private Timer _autoRefreshTimer;
		private bool _autoRefreshEnabled;
		private bool _isOnlineOrdersExportToExcelInProcess;
		private readonly IFileDialogService _fileDialogService;
		

		public OnlineOrdersJournalViewModel(
			OnlineOrdersJournalFilterViewModel journalFilterViewModel,
			IUnitOfWorkFactory unitOfWorkFactory,
			ICommonServices commonServices,
			INavigationManager navigation,
			IGtkTabsOpener gtkTabsOpener,
			IFileDialogService fileDialogService,
			Action<OnlineOrdersJournalFilterViewModel> filterParams = null
			)
			: base(unitOfWorkFactory, commonServices.InteractiveService, navigation)
		{
			_filterViewModel = journalFilterViewModel ?? throw new ArgumentNullException(nameof(journalFilterViewModel));
			_commonServices = commonServices ?? throw new ArgumentNullException(nameof(commonServices));
			_gtkTabsOpener = gtkTabsOpener ?? throw new ArgumentNullException(nameof(gtkTabsOpener));
			_fileDialogService = fileDialogService ?? throw new ArgumentNullException(nameof(fileDialogService));

			var dataLoader = new ThreadDataLoader<OnlineOrdersJournalNode>(unitOfWorkFactory);
			dataLoader.AddQuery(OnlineOrdersQuery);
			dataLoader.AddQuery(RequestsForCallQuery);
			
			dataLoader.MergeInOrderBy(x => x.OrderByStatusValue);
			dataLoader.MergeInOrderBy(x => x.CreationDate, true);
			DataLoader = dataLoader;

			Title = "Журнал онлайн заказов";

			SearchEnabled = false;
			UpdateOnChanges(typeof(OnlineOrder));
			ConfigureFilter(filterParams);
			CreateNodeActions();
			CreatePopupActions();
			StartAutoRefresh();
		}
		
		public override string FooterInfo
		{
			get
			{
				var autoRefreshInfo = GetAutoRefreshInfo();
				return $"{autoRefreshInfo} | {base.FooterInfo}";
			}
		}

		public bool IsOnlineOrdersExportToExcelInProcess
		{
			get => _isOnlineOrdersExportToExcelInProcess;
			set => SetField(ref _isOnlineOrdersExportToExcelInProcess, value);
		}

		protected override void CreateNodeActions()
		{
			NodeActionsList.Clear();
			CreateDefaultEditAction();
			CreateStartAutoRefresh();
			CreateStopAutoRefresh();
			CreateExportToExcel();
		}

		public IQueryOver<OnlineOrder> OnlineOrdersQuery(IUnitOfWork uow)
		{
			OnlineOrder onlineOrderAlias = null;
			Order orderAlias = null;
			Counterparty counterpartyAlias = null;
			DeliveryPoint deliveryPointAlias = null;
			DeliverySchedule deliveryScheduleAlias = null;
			Employee employeeWorkWithAlias = null;
			OnlineOrdersJournalNode resultAlias = null;
			District districtAlias = null;
			GeoGroup geographicalGroupAlias = null;
			GeoGroup selfDeliveryGeographicalGroupAlias = null;
			OnlineOrderCancellationReason cancellationReasonAlias = null;
			OnlineOrderMindboxState mindboxStateAlias = null;

			var query = uow.Session.QueryOver(() => onlineOrderAlias)
				.Left.JoinAlias(o => o.Counterparty, () => counterpartyAlias)
				.Left.JoinAlias(o => o.DeliveryPoint, () => deliveryPointAlias)
				.Left.JoinAlias(o => o.DeliverySchedule, () => deliveryScheduleAlias)
				.Left.JoinAlias(o => o.OnlineOrderCancellationReason, () => cancellationReasonAlias)
				.Left.JoinAlias(o => o.MindboxState, () => mindboxStateAlias)
				.Left.JoinAlias(o => o.EmployeeWorkWith, () => employeeWorkWithAlias)
				.Left.JoinAlias(o => o.Orders, () => orderAlias)
				.Left.JoinAlias(() => deliveryPointAlias.District, () => districtAlias)
				.Left.JoinAlias(() => districtAlias.GeographicGroup, () => geographicalGroupAlias)
				.Left.JoinAlias(() => orderAlias.SelfDeliveryGeoGroup, () => selfDeliveryGeographicalGroupAlias);

			query.Where(() => mindboxStateAlias.AwaitingClientSince == null);
			
			var employeeWorkWithProjection = Projections.SqlFunction(
				new SQLFunctionTemplate(NHibernateUtil.String, "GET_PERSON_NAME_WITH_INITIALS(?1, ?2, ?3)"),
				NHibernateUtil.String,
				Projections.Property(() => employeeWorkWithAlias.LastName),
				Projections.Property(() => employeeWorkWithAlias.Name),
				Projections.Property(() => employeeWorkWithAlias.Patronymic)
			);

			var ordersIdsProjection = CustomProjections.GroupConcat(() => orderAlias.Id);

			var orderByStatusProjection =
				Projections.Conditional(
					new[]
					{
						new ConditionalProjectionCase(
							Restrictions.Where(() => onlineOrderAlias.OnlineOrderStatus == OnlineOrderStatus.New),
							Projections.Constant((int)OnlineOrderStatus.New)),
						new ConditionalProjectionCase(
							Restrictions.Where(() => onlineOrderAlias.OnlineOrderStatus == OnlineOrderStatus.OrderPerformed),
							Projections.Constant((int)OnlineOrderStatus.OrderPerformed)),
						new ConditionalProjectionCase(
							Restrictions.Where(() => onlineOrderAlias.OnlineOrderStatus == OnlineOrderStatus.Canceled),
							Projections.Constant((int)OnlineOrderStatus.Canceled))
					},
					Projections.Constant(int.MaxValue)
				);

			var onlineOrderTypeProjection = Projections.Conditional(
				new[]
				{
					new ConditionalProjectionCase(
						Restrictions.Where(() => onlineOrderAlias.OrderVersion == OnlineOrderVersion.V2),
						Projections.Select(() => typeof(OnlineOrderV2)))
				},
				Projections.Select(() => typeof(OnlineOrderV1)));

			#region Фильтрация

			if(_filterViewModel.OnlineRequestsType.HasValue
				&& _filterViewModel.OnlineRequestsType == OnlineRequestsType.RequestsForCall)
			{
				query.Where(o => o.Id == null);
			}

			if(_filterViewModel.RestrictStatus.HasValue)
			{
				query.Where(o => o.OnlineOrderStatus == _filterViewModel.RestrictStatus);
			}
			
			if(_filterViewModel.OnlineOrderPaymentStatus.HasValue)
			{
				query.Where(o => o.OnlineOrderPaymentStatus == _filterViewModel.OnlineOrderPaymentStatus.Value);
			}
			
			if(_filterViewModel.RestrictPaymentType.HasValue)
			{
				query.Where(o => o.OnlineOrderPaymentType == _filterViewModel.RestrictPaymentType);
			}
			
			if(_filterViewModel.RestrictOnlinePaymentSource.HasValue)
			{
				query.Where(o => o.OnlinePaymentSource == _filterViewModel.RestrictOnlinePaymentSource);
			}

			if(_filterViewModel.EmployeeWorkWith != null)
			{
				query.Where(o => o.EmployeeWorkWith == _filterViewModel.EmployeeWorkWith);
			}
			
			if(_filterViewModel.RestrictCounterparty != null)
			{
				query.Where(o => o.Counterparty == _filterViewModel.RestrictCounterparty);
			}
			
			if(_filterViewModel.DeliveryPoint != null)
			{
				query.Where(o => o.DeliveryPoint == _filterViewModel.DeliveryPoint);
			}
			
			if(_filterViewModel.RestrictSource.HasValue)
			{
				query.Where(o => o.Source == _filterViewModel.RestrictSource.Value);
			}
			
			if(_filterViewModel.RestrictSelfDelivery.HasValue)
			{
				if(_filterViewModel.RestrictSelfDelivery.Value)
				{
					query.Where(o => o.IsSelfDelivery);
				}
				else
				{
					query.Where(o => !o.IsSelfDelivery);
				}
			}
			
			if(_filterViewModel.RestrictNeedConfirmationByCall.HasValue)
			{
				if(_filterViewModel.RestrictNeedConfirmationByCall.Value)
				{
					query.Where(o => o.IsNeedConfirmationByCall);
				}
				else
				{
					query.Where(o => !o.IsNeedConfirmationByCall);
				}
			}
			
			if(_filterViewModel.RestrictFastDelivery.HasValue)
			{
				if(_filterViewModel.RestrictFastDelivery.Value)
				{
					query.Where(o => o.IsFastDelivery);
				}
				else
				{
					query.Where(o => !o.IsFastDelivery);
				}
			}

			var startDate = _filterViewModel.StartDate;
			var endDate = _filterViewModel.EndDate;

			switch(_filterViewModel.FilterDateType)
			{
				case OrdersDateFilterType.DeliveryDate:
					if(startDate.HasValue)
					{
						query.Where(o => o.DeliveryDate >= startDate);
					}
					
					if(endDate.HasValue)
					{
						query.Where(o => o.DeliveryDate <= endDate); 
					}
					break;
				case OrdersDateFilterType.CreationDate:
					if(startDate.HasValue)
					{
						query.Where(o => o.Created >= startDate);
					}
					
					if(endDate.HasValue)
					{
						query.Where(o => o.Created <= endDate.Value.LatestDayTime()); 
					}
					break;
			}
			
			if(_filterViewModel.OrderId.HasValue)
			{
				query.Where(() => orderAlias.Id == _filterViewModel.OrderId.Value);
			}

			if(_filterViewModel.OnlineOrderId.HasValue)
			{
				query.Where(o => o.Id == _filterViewModel.OnlineOrderId);
			}
			
			if(!string.IsNullOrWhiteSpace(_filterViewModel.CounterpartyPhone))
			{
				Phone counterpartyPhoneAlias = null;

				var counterpartyPhonesSubquery = QueryOver.Of<Phone>(() => counterpartyPhoneAlias)
					.Where(() => counterpartyPhoneAlias.Counterparty.Id == counterpartyAlias.Id)
					.And(() => counterpartyPhoneAlias.DigitsNumber == _filterViewModel.CounterpartyPhone)
					.And(() => !counterpartyPhoneAlias.IsArchive)
					.Select(x => x.Id);

				query.Where(Subqueries.Exists(counterpartyPhonesSubquery.DetachedCriteria));
			}

			var nextCallStartDate = _filterViewModel.NextCallStartDate;
			var nextCallEndDate = _filterViewModel.NextCallEndDate;
			
			if(nextCallStartDate.HasValue)
			{
				query.Where(o => o.NextCallDate >= nextCallStartDate);
			}
					
			if(nextCallEndDate.HasValue)
			{
				query.Where(o => o.NextCallDate <= nextCallEndDate); 
			}

			if(_filterViewModel.CancellationReason != null)
			{
				query.Where(() => cancellationReasonAlias.Id == _filterViewModel.CancellationReason.Id);
			}
			
			if(!string.IsNullOrWhiteSpace(_filterViewModel.CounterpartyNameLike)
				&& _filterViewModel.CounterpartyNameLike.Length >= _minLengthLikeSearch)
			{
				query.Where(Restrictions.Like(
					Projections.Property(() => counterpartyAlias.FullName),
					_filterViewModel.CounterpartyNameLike, MatchMode.Anywhere));
			}

			if(!string.IsNullOrWhiteSpace(_filterViewModel.CounterpartyInn))
			{
				query.Where(() => counterpartyAlias.INN == _filterViewModel.CounterpartyInn);
			}
			
			if (_filterViewModel.GeographicGroup != null)
			{
				query.Where(() => (!orderAlias.SelfDelivery && geographicalGroupAlias.Id == _filterViewModel.GeographicGroup.Id)
					|| (orderAlias.SelfDelivery && selfDeliveryGeographicalGroupAlias.Id == _filterViewModel.GeographicGroup.Id));
			}

			if(_filterViewModel.WithoutDeliverySchedule)
			{
				query.Where(() => onlineOrderAlias.DeliverySchedule.Id == null);
			}

			#endregion

			query.Where(_filterViewModel.SearchByAddressViewModel?.GetSearchCriterion(
				() => deliveryPointAlias.CompiledAddress
			));
			
			query.SelectList(list => list
					.SelectGroup(o => o.Id).WithAlias(() => resultAlias.Id)
					.Select(onlineOrderTypeProjection).WithAlias(() => resultAlias.EntityType)
					.Select(() => OnlineOrder.OnlineOrderName).WithAlias(() => resultAlias.EntityTypeString)
					.Select(orderByStatusProjection).WithAlias(() => resultAlias.OrderByStatusValue)
					.Select(() => counterpartyAlias.Name).WithAlias(() => resultAlias.CounterpartyName)
					.Select(() => deliveryPointAlias.CompiledAddress).WithAlias(() => resultAlias.CompiledAddress)
					.Select(o => o.DeliveryDate).WithAlias(() => resultAlias.DeliveryDate)
					.Select(o => o.Created).WithAlias(() => resultAlias.CreationDate)
					.Select(o => o.IsSelfDelivery).WithAlias(() => resultAlias.IsSelfDelivery)
					.Select(o => o.IsFastDelivery).WithAlias(() => resultAlias.IsFastDelivery)
					.Select(() => deliveryScheduleAlias.Name).WithAlias(() => resultAlias.DeliveryTime)
					.Select(o => o.OnlineOrderStatus).WithAlias(() => resultAlias.OnlineOrderStatus)
					.Select(employeeWorkWithProjection).WithAlias(() => resultAlias.ManagerWorkWith)
					.Select(o => o.Source).WithAlias(() => resultAlias.Source)
					.Select(o => o.OnlineOrderSum).WithAlias(() => resultAlias.OnlineOrderSum)
					.Select(() => mindboxStateAlias.BonusesWrittenOff).WithAlias(() => resultAlias.BonusesWrittenOff)
					.Select(o => o.OnlineOrderPaymentStatus).WithAlias(() => resultAlias.OnlineOrderPaymentStatus)
					.Select(o => o.OnlinePayment).WithAlias(() => resultAlias.OnlinePayment)
					.Select(o => o.OnlineOrderPaymentType).WithAlias(() => resultAlias.OnlineOrderPaymentType)
					.Select(o => o.IsNeedConfirmationByCall).WithAlias(() => resultAlias.IsNeedConfirmationByCall)
					.Select(o => o.NextCallDate).WithAlias(() => resultAlias.NextCallDate)
					.Select(() => cancellationReasonAlias.Name).WithAlias(() => resultAlias.CancelReason)
					.Select(ordersIdsProjection).WithAlias(() => resultAlias.OrdersIds)
					.Select(o => o.HasService).WithAlias(() => resultAlias.HasService)
				)
				.OrderBy(o => o.OnlineOrderStatus).Asc()
				.ThenBy(o => o.Created).Desc()
				.TransformUsing(Transformers.AliasToBean<OnlineOrdersJournalNode>());

			return query;
		}

		public IQueryOver<RequestForCallBase> RequestsForCallQuery(IUnitOfWork uow)
		{
			RequestForCallBase requestForCallAlias = null;
			Order orderAlias = null;
			Counterparty counterpartyAlias = null;
			Employee employeeWorkWithAlias = null;
			OnlineOrdersJournalNode resultAlias = null;

			var query = uow.Session.QueryOver(() => requestForCallAlias)
				.Left.JoinAlias(o => o.Counterparty, () => counterpartyAlias)
				.Left.JoinAlias(o => o.EmployeeWorkWith, () => employeeWorkWithAlias)
				.Left.JoinAlias(o => o.Order, () => orderAlias);
			
			var employeeWorkWithProjection = Projections.SqlFunction(
				new SQLFunctionTemplate(NHibernateUtil.String, "GET_PERSON_NAME_WITH_INITIALS(?1, ?2, ?3)"),
				NHibernateUtil.String,
				Projections.Property(() => employeeWorkWithAlias.LastName),
				Projections.Property(() => employeeWorkWithAlias.Name),
				Projections.Property(() => employeeWorkWithAlias.Patronymic)
			);
			
			var orderByStatusProjection =
				Projections.Conditional(
					new[]
					{
						new ConditionalProjectionCase(
							Restrictions.Where(() => requestForCallAlias.RequestForCallStatus == RequestForCallStatus.New),
							Projections.Constant((int)RequestForCallStatus.New)),
						new ConditionalProjectionCase(
							Restrictions.Where(() => requestForCallAlias.RequestForCallStatus == RequestForCallStatus.OrderPerformed),
							Projections.Constant((int)RequestForCallStatus.OrderPerformed)),
						new ConditionalProjectionCase(
							Restrictions.Where(() => requestForCallAlias.RequestForCallStatus == RequestForCallStatus.Closed),
							Projections.Constant((int)RequestForCallStatus.Closed))
					},
					Projections.Constant(int.MaxValue)
				);
			
			var ordersIdsProjection = CustomProjections.GroupConcat(() => orderAlias.Id);
			
			var isServiceProjection = Projections.Conditional(
				Restrictions.Where(() => requestForCallAlias.Type == RequestForCallType.Service),
				Projections.Constant(true),
				Projections.Constant(false));

			#region Фильтрация
			
			if((_filterViewModel.OnlineRequestsType.HasValue
				&& _filterViewModel.OnlineRequestsType == OnlineRequestsType.OnlineOrders)
				|| _filterViewModel.OnlineOrderPaymentStatus.HasValue
				|| _filterViewModel.RestrictPaymentType.HasValue
				|| _filterViewModel.RestrictOnlinePaymentSource.HasValue
				|| _filterViewModel.DeliveryPoint != null
				|| _filterViewModel.RestrictSelfDelivery.HasValue
				|| _filterViewModel.RestrictNeedConfirmationByCall.HasValue
				|| _filterViewModel.RestrictFastDelivery.HasValue
				|| _filterViewModel.OnlineOrderId.HasValue
				|| _filterViewModel.GeographicGroup != null
				|| _filterViewModel.WithoutDeliverySchedule)
			{
				query.Where(r => r.Id == null);
			}

			if(_filterViewModel.RestrictStatus.HasValue)
			{
				switch(_filterViewModel.RestrictStatus)
				{
					case OnlineOrderStatus.New:
						query.Where(r => r.RequestForCallStatus == RequestForCallStatus.New);
						break;
					case OnlineOrderStatus.OrderPerformed:
						query.Where(r => r.RequestForCallStatus == RequestForCallStatus.OrderPerformed);
						break;
					case OnlineOrderStatus.Canceled:
						query.Where(r => r.RequestForCallStatus == RequestForCallStatus.Closed);
						break;
				}
			}

			if(_filterViewModel.EmployeeWorkWith != null)
			{
				query.Where(r => r.EmployeeWorkWith == _filterViewModel.EmployeeWorkWith);
			}
			
			if(_filterViewModel.RestrictCounterparty != null)
			{
				query.Where(r => r.Counterparty == _filterViewModel.RestrictCounterparty);
			}
			
			if(_filterViewModel.RestrictSource.HasValue)
			{
				query.Where(r => r.Source == _filterViewModel.RestrictSource.Value);
			}

			var startDate = _filterViewModel.StartDate;
			var endDate = _filterViewModel.EndDate;

			//т.к. у заявок на звонок нет даты доставки как у онлайн заказа, а они должны отображаться вместе, то поиск ведем всегда по созданию
			switch(_filterViewModel.FilterDateType)
			{
				case OrdersDateFilterType.DeliveryDate:
				case OrdersDateFilterType.CreationDate:
					if(startDate.HasValue)
					{
						query.Where(r => r.Created >= startDate);
					}
					
					if(endDate.HasValue)
					{
						query.Where(r => r.Created <= endDate.Value.LatestDayTime()); 
					}
					break;
			}
			
			if(_filterViewModel.OrderId.HasValue)
			{
				query.Where(r => r.Order.Id == _filterViewModel.OrderId.Value);
			}
			
			if(!string.IsNullOrWhiteSpace(_filterViewModel.CounterpartyPhone))
			{
				Phone counterpartyPhoneAlias = null;

				var counterpartyPhonesSubquery = QueryOver.Of<Phone>(() => counterpartyPhoneAlias)
					.Where(() => counterpartyPhoneAlias.Counterparty.Id == counterpartyAlias.Id)
					.And(() => counterpartyPhoneAlias.DigitsNumber == _filterViewModel.CounterpartyPhone)
					.And(() => !counterpartyPhoneAlias.IsArchive)
					.Select(x => x.Id);

				query.Where(Subqueries.Exists(counterpartyPhonesSubquery.DetachedCriteria));
			}
			
			if(!string.IsNullOrWhiteSpace(_filterViewModel.CounterpartyNameLike)
				&& _filterViewModel.CounterpartyNameLike.Length >= _minLengthLikeSearch)
			{
				query.Where(Restrictions.Like(
					Projections.Property(() => counterpartyAlias.FullName),
					_filterViewModel.CounterpartyNameLike, MatchMode.Anywhere));
			}

			if(!string.IsNullOrWhiteSpace(_filterViewModel.CounterpartyInn))
			{
				query.Where(() => counterpartyAlias.INN == _filterViewModel.CounterpartyInn);
			}

			#endregion
			
			query.SelectList(list => list
					.SelectGroup(r => r.Id).WithAlias(() => resultAlias.Id)
					.Select(() => typeof(RequestForCallBase)).WithAlias(() => resultAlias.EntityType)
					.Select(() => RequestForCallBase.RequestForCallName).WithAlias(() => resultAlias.EntityTypeString)
					.Select(orderByStatusProjection).WithAlias(() => resultAlias.OrderByStatusValue)
					.Select(r => r.Created).WithAlias(() => resultAlias.CreationDate)
					.Select(r => r.RequestForCallStatus).WithAlias(() => resultAlias.RequestForCallStatus)
					.Select(() => counterpartyAlias.Name).WithAlias(() => resultAlias.CounterpartyName)
					.Select(employeeWorkWithProjection).WithAlias(() => resultAlias.ManagerWorkWith)
					.Select(r => r.Source).WithAlias(() => resultAlias.Source)
					.Select(ordersIdsProjection).WithAlias(() => resultAlias.OrdersIds)
					.Select(isServiceProjection).WithAlias(() => resultAlias.HasService)
				)
				.OrderBy(r => r.RequestForCallStatus).Asc()
				.ThenBy(r => r.Created).Desc()
				.TransformUsing(Transformers.AliasToBean<OnlineOrdersJournalNode>());

			return query;
		}

		protected override void CreatePopupActions()
		{
			PopupActionsList.Clear();
			
			PopupActionsList.Add(
				new JournalAction(
					"Перейти в оформленный заказ(ы)",
					sensitiveSelected =>
						sensitiveSelected.All(x => !string.IsNullOrWhiteSpace((x as OnlineOrdersJournalNode).OrdersIds)),
					visibleSelected => true,
					selectedItems =>
					{
						var selectedNodes = selectedItems.Cast<OnlineOrdersJournalNode>();

						foreach(var selectedNode in selectedNodes)
						{
							var ordersIds = selectedNode.OrdersIds.ParseNumbers();

							foreach(var orderId in ordersIds)
							{
								_gtkTabsOpener.OpenOrderDlgFromViewModelByNavigator(this, orderId);
							}
						}
					}
				)
			);
		}

		private void CreateStartAutoRefresh()
		{
			var journalAction = new JournalAction(
				"Вкл автообновление",
				objects => true,
				objects => !_autoRefreshEnabled,
				objects =>
				{
					_autoRefreshTimer.Start();
					_autoRefreshEnabled = true;
					OnPropertyChanged(nameof(FooterInfo));
					UpdateJournalActions?.Invoke();
				}
			);
			
			NodeActionsList.Add(journalAction);
		}
		
		private void CreateStopAutoRefresh()
		{
			var journalAction = new JournalAction(
				"Выкл автообновление",
				objects => true,
				objects => _autoRefreshEnabled,
				objects =>
				{
					_autoRefreshTimer.Stop();
					_autoRefreshEnabled = false;
					OnPropertyChanged(nameof(FooterInfo));
					UpdateJournalActions?.Invoke();
				}
			);
			
			NodeActionsList.Add(journalAction);
		}

		private void CreateExportToExcel()
		{
			var journalAction = new JournalAction(
				"Экспорт в Excel",
				objects => true,
				objects => true,
				objects =>
				{
					ExportToExcel();
				}
			);
			
			NodeActionsList.Add(journalAction);
		}

		private void ConfigureFilter(Action<OnlineOrdersJournalFilterViewModel> filterParams)
		{
			if(_filterViewModel is null) return;
			_filterViewModel.Journal = this;
			filterParams?.Invoke(_filterViewModel);
			_filterViewModel.OnFiltered += OnFilterViewModelFiltered;
			JournalFilter = _filterViewModel;
		}

		private void OnFilterViewModelFiltered(object sender, EventArgs e)
		{
			Refresh();
		}
		
		private void CreateDefaultEditAction()
		{
			var permissionResult = _commonServices.CurrentPermissionService.ValidateEntityPermission(typeof(OnlineOrder));
			var editAction = new JournalAction("Изменить",
				selected =>
				{
					var selectedNodes = selected.OfType<OnlineOrdersJournalNode>();
					if(selectedNodes == null || selectedNodes.Count() != 1)
					{
						return false;
					}
					
					return permissionResult.CanRead;
				},
				selected => true,
				selected =>
				{
					var selectedNodes = selected.OfType<OnlineOrdersJournalNode>();
					
					if(selectedNodes == null || selectedNodes.Count() != 1)
					{
						return;
					}

					var selectedNode = selectedNodes.First();

					if(selectedNode.EntityType == typeof(OnlineOrderV2))
					{
						NavigationManager.OpenViewModel<OnlineOrderV2ViewModel, IEntityViewModelContext>(
							this, EntityViewModelContext.Create(selectedNode.EntityType, UnitOfWorkFactory, selectedNode.Id));
					}
					else if(selectedNode.EntityType == typeof(OnlineOrderV1))
					{
						NavigationManager.OpenViewModel<OnlineOrderV1ViewModel, IEntityViewModelContext>(
							this, EntityViewModelContext.Create(selectedNode.EntityType, UnitOfWorkFactory, selectedNode.Id));
					}
					else if(selectedNode.EntityType == typeof(RequestForCallBase))
					{
						NavigationManager.OpenViewModel<RequestForCallViewModel, IEntityViewModelContext>(
							this, EntityViewModelContext.Create(selectedNode.EntityType, UnitOfWorkFactory, selectedNode.Id));
					}
				}
			);
			
			if(SelectionMode == JournalSelectionMode.None)
			{
				RowActivatedAction = editAction;
			}
			NodeActionsList.Add(editAction);
		}
		
		private void StartAutoRefresh()
		{
			if(_autoRefreshEnabled)
			{
				return;
			}
			
			_autoRefreshTimer = new Timer(_autoRefreshInterval * 1000);
			_autoRefreshTimer.Elapsed += OnFilterViewModelFiltered;
			_autoRefreshTimer.Start();
			_autoRefreshEnabled = true;
		}
		
		private string GetAutoRefreshInfo()
		{
			return _autoRefreshEnabled ? $"Автообновление каждые {_autoRefreshInterval} сек." : "Автообновление выключено";
		}

		private async Task ExportToExcel()
		{
			if(_filterViewModel.StartDate == null || _filterViewModel.EndDate == null)
			{
				_commonServices.InteractiveService.ShowMessage(
					ImportanceLevel.Warning,
					"Выберете временной диапазон для формирования выгрузки");

				return;
			}

			var dialogSettings = new DialogSettings();
			dialogSettings.Title = "Сохранить";
			dialogSettings.DefaultFileExtention = ".xlsx";
			dialogSettings.FileName = $"{Title} {DateTime.Now:yyyy-MM-dd-HH-mm}.xlsx";

			var saveDialogResul = _fileDialogService.RunSaveFileDialog(dialogSettings);
			if(!saveDialogResul.Successful)
			{
				return;
			}

			IsOnlineOrdersExportToExcelInProcess = true;

			await Task.Run(() =>
			{
				var nodes = GetReportData();

				var ordersReport = new OnlineOrdersReport(
					_filterViewModel.StartDate.Value,
					_filterViewModel.EndDate.Value,
					nodes);

				ordersReport.Export(saveDialogResul.Path);
			});

			IsOnlineOrdersExportToExcelInProcess = false;
		}

		private IEnumerable<OnlineOrdersJournalNode> GetReportData()
		{
			return OnlineOrdersQuery(UoW).List<OnlineOrdersJournalNode>();
		}
		
		public override void Dispose()
		{
			if(_autoRefreshTimer != null)
			{
				_autoRefreshTimer.Stop();
				_autoRefreshTimer.Elapsed -= OnFilterViewModelFiltered;
				_autoRefreshTimer.Close();
				_autoRefreshTimer = null;
			}
			base.Dispose();
		}
	}
}
