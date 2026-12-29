using System;
using System.Linq;
using System.Windows.Input;
using CustomerNotifications.Contracts;
using Microsoft.Extensions.Logging;
using QS.Commands;
using QS.Extensions.Observable.Collections.List;
using QS.Navigation;
using QS.Tdi;
using Vodovoz.Core.Domain.Interfaces;
using Vodovoz.Core.Domain.Orders.OrderEnums;
using Vodovoz.Core.Domain.Sale;
using Vodovoz.ViewModels.ViewModels.Common;
using VodovozBusiness.Nodes;

namespace Vodovoz.ViewModels.ViewModels.Orders
{
	public abstract partial class OnlineOrderViewModel
	{
		/// <summary>
		/// Автозаказ
		/// </summary>
		public bool IsTemplateOrder => Entity.Template != null;
		
		public bool IsAutoOrderOrSourceTemplateAutoOrder => Entity.IsAutoOrderEnabled || Entity.Template != null;
		
		public bool CanOpenTemplate => Entity.Template != null;
		
		public bool CanArchiveTemplate => IsTemplateOrder;
		
		public bool CanMoveToSetupTemplate => IsAutoOrderOrSourceTemplateAutoOrder;
		
		public bool CanMoveToPayTemplate => IsAutoOrderOrSourceTemplateAutoOrder;
		
		/// <summary>
		/// Идентификатор шаблона автозаказа
		/// </summary>
		public string TemplateIdString => IsTemplateOrder ? Entity.Template.Id.ToString() : string.Empty;
		
		/// <summary>
		/// Время на оплату шаблона автозаказа в минутах
		/// </summary>
		public int AutoOrderPayTimeByOperatorMinutes { get; private set; }
		
		/// <summary>
		/// Список попыток списаний по автозаказу
		/// </summary>
		public IObservableList<OnlineOrderPaymentByTokenChargeAttemptNode> AutoOrderChargeAttempts { get; protected set; }

		/// <summary>
		/// Команда открытия шаблона автозаказа
		/// </summary>
		public ICommand OpenTemplateCommand { get; private set; }
		
		/// <summary>
		/// Команда архивации шаблона автозаказа
		/// </summary>
		public ICommand ArchiveTemplateCommand { get; private set; }

		/// <summary>
		/// Команда перевода в настройку шаблона автозаказа 
		/// </summary>
		public ICommand ToSetupTemplateCommand { get; private set; }

		/// <summary>
		/// Команда перевода в оплату шаблона автозаказа 
		/// </summary>
		public ICommand ToPayTemplateCommand { get; private set; }
		
		/// <summary>
		/// Пуш клиенту о том, что менеджер обработал автозаказ и создал на его основе заказ (ТЗ 6115).
		/// Вызывается при выставлении заказа по онлайн заказу.
		/// </summary>
		public void TryPublishManagerProcessedAutoOrderNotification()
		{
			if(!IsTemplateOrder)
			{
				return;
			}
			
			TryPublishAutoOrderNotification(CustomerNotificationEventType.ManagerProcessedAutoOrder);
		}
		
		private void CreateArchiveTemplateCommand()
		{
			ArchiveTemplateCommand = new DelegateCommand(ArchiveTemplate);
		}

		private void ArchiveTemplate()
		{
			//TODO подумать над возможностью разархивации сущности, если не было закрытия вкладки/сохранения
			UoW.Session.Refresh(Entity);

			if(Entity.Template is null)
			{
				ShowWarningMessage("Невозможно архивировать шаблон автозаказа, т.к. он не привязан к онлайн заказу!");
				return;
			}

			if(!OnlineOrderTemplate.CanArchiveStatuses.Contains(Entity.Template.Status))
			{
				ShowWarningMessage("Нельзя архивировать шаблон автозаказа в текущем состоянии");
				return;
			}

			NavigationManager.OpenViewModel<OnlineOrderTemplateViewModel, IEntityViewModelContext>(
				this,
				EntityViewModelContext.Create(typeof(OnlineOrderTemplate), UnitOfWorkFactory, Entity.Template.Id),
				OpenPageOptions.AsSlave,
				conf => conf.EntitySaved += OnTemplateSavedFromArchiving
				);
		}

		private void OnTemplateSavedFromArchiving(object sender, EntitySavedEventArgs e)
		{
			(sender as OnlineOrderTemplateViewModel).EntitySaved -= OnTemplateSavedFromOpening;
			
			var template = UoW.GetById<OnlineOrderTemplate>(Entity.Template.Id);

			if(template.Status == OnlineOrderTemplateStatus.Archived)
			{
				Save();
			}
		}

		private void CreateOpenTemplateCommand()
		{
			OpenTemplateCommand = new DelegateCommand(OpenTemplate);
		}
		
		private void OpenTemplate()
		{
			if(Entity.Template is null)
			{
				return;
			}
			
			NavigationManager.OpenViewModel<OnlineOrderTemplateViewModel, IEntityViewModelContext>(
				this,
				EntityViewModelContext.Create(typeof(OnlineOrderTemplate), UnitOfWorkFactory, Entity.Template.Id),
				OpenPageOptions.AsSlave,
				conf => conf.EntitySaved += OnTemplateSavedFromOpening
				);
		}

		private void OnTemplateSavedFromOpening(object sender, EntitySavedEventArgs e)
		{
			(sender as OnlineOrderTemplateViewModel).EntitySaved -= OnTemplateSavedFromOpening;
			
			var template = UoW.GetById<OnlineOrderTemplate>(Entity.Template.Id);

			if(template.Status != OnlineOrderTemplateStatus.RequiresAttention)
			{
				Save();
			}
		}

		private void CreateToSetupTemplateCommand()
		{
			ToSetupTemplateCommand = new DelegateCommand(ToSetupTemplate);
		}
		
		private void ToSetupTemplate()
		{
			var toPendingSettingsResult = _onlineOrderStateHandler.ToSetupTemplate(
				UoW,
				Entity,
				_onlineOrderTimers.AutoOrderSettingsTimeByOperator.Seconds,
				OnlineOrderTimestampType.AutoOrderSettingsTimeByOperator
			);
			
			if(toPendingSettingsResult.IsFailure)
			{
				ShowWarningMessage(toPendingSettingsResult.GetErrorsString(), "Не удалось перевести в ожидание настройки автозаказа");
			}
			else
			{
				TryPublishAutoOrderNotification(CustomerNotificationEventType.AutoOrderSettingsOpenedByManager);
			}

			Save();
		}

		private void CreateToPayTemplateCommand()
		{
			ToPayTemplateCommand = new DelegateCommand(ToPayTemplate);
		}

		private void ToPayTemplate()
		{
			var toPayTemplateResult = _onlineOrderStateHandler.ToPayTemplateByCustomer(
				UoW,
				Entity,
				_onlineOrderTimers.AutoOrderPayTimeByOperator.Seconds,
				OnlineOrderTimestampType.AutoOrderPayTimeByOperator
			);

			if(toPayTemplateResult.IsFailure)
			{
				ShowWarningMessage(toPayTemplateResult.GetErrorsString(), "Не удалось перевести в оплату");
			}
			else
			{
				TryPublishAutoOrderNotification(CustomerNotificationEventType.PaymentOpenedByManager);
			}

			Save();
		}
		
		/// <summary>
		/// Публикация пуша клиенту по событию автозаказа (ТЗ 6115).
		/// Сбой публикации не должен прерывать работу менеджера.
		/// </summary>
		private void TryPublishAutoOrderNotification(CustomerNotificationEventType eventType)
		{
			try
			{
				CustomerNotificationPublisher.TryPublish(UoW, new CustomerNotificationDomainEvent(eventType, Entity.Source, Entity.Id));
			}
			catch(Exception ex)
			{
				Logger.LogError(ex, "Не удалось отправить пуш {EventType} по онлайн заказу {OnlineOrderId}", eventType, Entity.Id);
			}
		}
		
		private void GetAutoOrderChargeAttempts()
		{
			if(Entity.Id > 0 && IsTemplateOrder)
			{
				AutoOrderChargeAttempts = 
					new ObservableList<OnlineOrderPaymentByTokenChargeAttemptNode>(
						_autoOrderChargeAttemptsRepository.GetPaymentsByTokenChargeAttempts(UoW, Entity.Id));
				
				return;
			}

			AutoOrderChargeAttempts = new ObservableList<OnlineOrderPaymentByTokenChargeAttemptNode>();
		}
	}
}
