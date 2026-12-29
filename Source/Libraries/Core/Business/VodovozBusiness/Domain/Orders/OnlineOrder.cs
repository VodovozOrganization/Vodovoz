using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Vodovoz.Core.Domain.Clients;
using Vodovoz.Core.Domain.Clients.Mindbox;
using QS.DomainModel.Entity;
using QS.DomainModel.Entity.EntityPermissions;
using QS.HistoryLog;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Core.Domain.Orders.OnlineOrders;
using Vodovoz.Domain.Client;
using Vodovoz.Domain.Employees;
using Vodovoz.Domain.Logistic;
using Vodovoz.Domain.Sale;
using VodovozBusiness.Domain.Orders;
using VodovozBusiness.Domain.Orders.Delivery;

namespace Vodovoz.Domain.Orders
{
	[Appellative(Gender = GrammaticalGender.Masculine,
		NominativePlural = "Онлайн заказы",
		Nominative = OnlineOrderName,
		Prepositional = "Онлайн заказе",
		PrepositionalPlural = "Онлайн заказах"
	)]
	[HistoryTrace]
	[EntityPermission]
	public abstract class OnlineOrder : PropertyChangedBase, IDomainObject, IValidatableObject, IFreeDeliveryPrice
	{
		/// <summary>
		/// Наименование сущности онлайн-заказа
		/// </summary>
		public const string OnlineOrderName = "Онлайн заказ";
		/// <summary>
		/// Имя колонки версии онлайн-заказа
		/// </summary>
		public const string OrderVersionColumn = "order_version";
		/// <summary>
		/// Максимальная длина комментария к онлайн-заказу
		/// </summary>
		public const int CommentMaxLength = 750;
		
		private DateTime _version;
		private DateTime _created;
		private Source _source;
		private int? _counterpartyId;
		private Counterparty _counterparty;
		private int? _deliveryPointId;
		private DeliveryPoint _deliveryPoint;
		private Guid _externalOrderId;
		private Guid? _externalCounterpartyId;
		private bool _isSelfDelivery;
		private int? _selfDeliveryGeoGroupId;
		private GeoGroup _selfDeliveryGeoGroup;
		private OnlineOrderPaymentType _onlineOrderPaymentType;
		private OnlineOrderPaymentStatus _onlineOrderPaymentStatus;
		private int? _onlinePayment;
		private OnlinePaymentSource? _onlinePaymentSource;
		private bool _isNeedConfirmationByCall;
		private DateTime _deliveryDate;
		private int? _deliveryScheduleId;
		private int? _callBeforeArrivalMinutes;
		private DeliverySchedule _deliverySchedule;
		private bool _isFastDelivery;
		private string _contactPhone;
		private string _onlineOrderComment;
		private string _unPaidReason;
		private int? _trifle;
		private int? _bottlesReturn;
		private decimal _onlineOrderSum;
		private bool _dontArriveBeforeInterval;
		private OnlineOrderStatus _onlineOrderStatus;
		private Employee _employeeWorkWith;
		private bool? _isDeliveryPointNotBelongCounterparty;
		private OnlineOrderCancellationReason _onlineOrderCancellationReason;
		private IList<Order> _orders = new List<Order>();
		private IList<OnlineOrderItem> _onlineOrderItems = new List<OnlineOrderItem>();
		private IList<OnlineFreeRentPackage> _onlineRentPackages = new List<OnlineFreeRentPackage>();
		private DateTime? _nextCallDate;
		private IList<OnlineOrderOperatorComments> _operatorComments = new List<OnlineOrderOperatorComments>();
		private DateTime? _nextCallDateChanged;
		private bool _hasService;
		private OnlineOrderMindboxState _mindboxState;

		/// <summary>
		/// Идентификатор онлайн-заказа
		/// </summary>
		public virtual int Id { get; set; }
		
		/// <summary>
		/// Версия онлайн-заказа
		/// </summary>
		[Display(Name = "Версия")]
		public virtual DateTime Version
		{
			get => _version;
			set => SetField(ref _version, value);
		}
		
		/// <summary>
		/// Дата создания онлайн-заказа
		/// </summary>
		[Display(Name = "Дата создания")]
		public virtual DateTime Created
		{
			get => _created;
			set => SetField(ref _created, value);
		}

		/// <summary>
		/// Источник онлайн-заказа
		/// </summary>
		[Display(Name = "Источник онлайн заказа")]
		public virtual Source Source
		{
			get => _source;
			set => SetField(ref _source, value);
		}

		/// <summary>
		/// Номер заказа из ИПЗ
		/// </summary>
		[Display(Name = "Номер заказа из ИПЗ")]
		public virtual Guid ExternalOrderId
		{
			get => _externalOrderId;
			set => SetField(ref _externalOrderId, value);
		}

		/// <summary>
		/// Идентификатор клиента, переданный из ИПЗ
		/// </summary>
		[Display(Name = "Переданный идентификатор клиента")]
		public virtual int? CounterpartyId
		{
			get => _counterpartyId;
			set => SetField(ref _counterpartyId, value);
		}
		
		/// <summary>
		/// Клиент
		/// </summary>
		[Display(Name = "Клиент")]
		public virtual Counterparty Counterparty
		{
			get => _counterparty;
			set => SetField(ref _counterparty, value);
		}

		/// <summary>
		/// Внешний идентификатор пользователя
		/// </summary>
		[Display(Name = "Внешний Id пользователя")]
		public virtual Guid? ExternalCounterpartyId
		{
			get => _externalCounterpartyId;
			set => SetField(ref _externalCounterpartyId, value);
		}
		
		/// <summary>
		/// Идентификатор точки доставки, переданный из ИПЗ
		/// </summary>
		[Display(Name = "Переданный идентификатор ТД")]
		public virtual int? DeliveryPointId
		{
			get => _deliveryPointId;
			set => SetField(ref _deliveryPointId, value);
		}
		
		/// <summary>
		/// Точка доставки
		/// </summary>
		[Display(Name = "Точка доставки")]
		public virtual DeliveryPoint DeliveryPoint
		{
			get => _deliveryPoint;
			set => SetField(ref _deliveryPoint, value);
		}

		/// <summary>
		/// Признак самовывоза
		/// </summary>
		[Display(Name = "Самовывоз")]
		public virtual bool IsSelfDelivery
		{
			get => _isSelfDelivery;
			set => SetField(ref _isSelfDelivery, value);
		}

		/// <summary>
		/// Идентификатор гео-группы для самовывоза
		/// </summary>
		[Display(Name = "Id гео группы для самовывоза")]
		public virtual int? SelfDeliveryGeoGroupId
		{
			get => _selfDeliveryGeoGroupId;
			set => SetField(ref _selfDeliveryGeoGroupId, value);
		}
		
		/// <summary>
		/// Гео-группа для самовывоза
		/// </summary>
		[Display(Name = "Гео группа для самовывоза")]
		public virtual GeoGroup SelfDeliveryGeoGroup
		{
			get => _selfDeliveryGeoGroup;
			set => SetField(ref _selfDeliveryGeoGroup, value);
		}

		/// <summary>
		/// Форма оплаты онлайн-заказа
		/// </summary>
		[Display(Name = "Форма оплаты")]
		public virtual OnlineOrderPaymentType OnlineOrderPaymentType
		{
			get => _onlineOrderPaymentType;
			set => SetField(ref _onlineOrderPaymentType, value);
		}
		
		/// <summary>
		/// Статус оплаты онлайн-заказа
		/// </summary>
		[Display(Name = "Статус оплаты")]
		public virtual OnlineOrderPaymentStatus OnlineOrderPaymentStatus
		{
			get => _onlineOrderPaymentStatus;
			set => SetField(ref _onlineOrderPaymentStatus, value);
		}
		
		/// <summary>
		/// Статус онлайн-заказа
		/// </summary>
		[Display(Name = "Статус онлайн заказа")]
		public virtual OnlineOrderStatus OnlineOrderStatus
		{
			get => _onlineOrderStatus;
			set => SetField(ref _onlineOrderStatus, value);
		}

		/// <summary>
		/// Номер оплаты
		/// </summary>
		[Display(Name = "Номер оплаты")]
		public virtual int? OnlinePayment
		{
			get => _onlinePayment;
			set => SetField(ref _onlinePayment, value);
		}
		
		/// <summary>
		/// Источник оплаты
		/// </summary>
		[Display(Name = "Источник оплаты")]
		public virtual OnlinePaymentSource? OnlinePaymentSource
		{
			get => _onlinePaymentSource;
			set => SetField(ref _onlinePaymentSource, value);
		}
		
		/// <summary>
		/// Признак необходимости подтверждения заказа по телефону
		/// </summary>
		[Display(Name = "Нужно подтверждение по телефону?")]
		public virtual bool IsNeedConfirmationByCall
		{
			get => _isNeedConfirmationByCall;
			set => SetField(ref _isNeedConfirmationByCall, value);
		}
		
		/// <summary>
		/// Дата доставки
		/// </summary>
		[Display(Name = "Дата доставки")]
		public virtual DateTime DeliveryDate
		{
			get => _deliveryDate;
			set => SetField(ref _deliveryDate, value);
		}
		
		/// <summary>
		/// Идентификатор времени доставки
		/// </summary>
		[Display(Name = "Id времени доставки")]
		public virtual int? DeliveryScheduleId
		{
			get => _deliveryScheduleId;
			set => SetField(ref _deliveryScheduleId, value);
		}
		
		/// <summary>
		/// За сколько минут позвонить клиенту перед приездом
		/// </summary>
		[Display(Name = "Отзвон за")]
		public virtual int? CallBeforeArrivalMinutes
		{
			get => _callBeforeArrivalMinutes;
			set => SetField(ref _callBeforeArrivalMinutes, value);
		}
		
		/// <summary>
		/// Время доставки
		/// </summary>
		[Display(Name = "Время доставки")]
		public virtual DeliverySchedule DeliverySchedule
		{
			get => _deliverySchedule;
			set => SetField(ref _deliverySchedule, value);
		}
		
		/// <summary>
		/// Признак доставки за час
		/// </summary>
		[Display(Name = "Доставка за час")]
		public virtual bool IsFastDelivery
		{
			get => _isFastDelivery;
			set => SetField(ref _isFastDelivery, value);
		}
		
		/// <summary>
		/// Номер телефона для связи
		/// </summary>
		[Display(Name = "Номер для связи")]
		public virtual string ContactPhone
		{
			get => _contactPhone;
			set => SetField(ref _contactPhone, value);
		}
		
		/// <summary>
		/// Причина неоплаты онлайн-заказа
		/// </summary>
		[Display(Name = "Причина неоплаты(если заказ не был оплачен онлайн)")]
		public virtual string UnPaidReason
		{
			get => _unPaidReason;
			set => SetField(ref _unPaidReason, value);
		}
		
		/// <summary>
		/// Комментарий к онлайн-заказу
		/// </summary>
		[Display(Name = "Комментарий к заказу")]
		public virtual string OnlineOrderComment
		{
			get => _onlineOrderComment;
			set => SetField(ref _onlineOrderComment, value);
		}
		
		/// <summary>
		/// Сдача с
		/// </summary>
		[Display(Name = "Сдача с")]
		public virtual int? Trifle
		{
			get => _trifle;
			set => SetField(ref _trifle, value);
		}
		
		/// <summary>
		/// Количество бутылей на возврат
		/// </summary>
		[Display(Name = "Бутылей на возврат")]
		public virtual int? BottlesReturn
		{
			get => _bottlesReturn;
			set => SetField(ref _bottlesReturn, value);
		}
		
		/// <summary>
		/// Сумма онлайн-заказа
		/// </summary>
		[Display(Name = "Сумма онлайн заказа")]
		public virtual decimal OnlineOrderSum
		{
			get => _onlineOrderSum;
			set => SetField(ref _onlineOrderSum, value);
		}
		
		/// <summary>
		/// Признак запрета приезжать раньше интервала
		/// </summary>
		[Display(Name = "Не приезжать раньше интервала")]
		public virtual bool DontArriveBeforeInterval
		{
			get => _dontArriveBeforeInterval;
			set => SetField(ref _dontArriveBeforeInterval, value);
		}
		
		/// <summary>
		/// Выставленные ERP-заказы
		/// </summary>
		[Display(Name = "Выставленные заказы")]
		public virtual IList<Order> Orders
		{
			get => _orders;
			set => SetField(ref _orders, value);
		}
		
		/// <summary>
		/// Сотрудник, у которого в работе заявка
		/// </summary>
		[Display(Name = "У кого в работе заявка")]
		public virtual Employee EmployeeWorkWith
		{
			get => _employeeWorkWith;
			set => SetField(ref _employeeWorkWith, value);
		}
		
		/// <summary>
		/// Причина отмены онлайн-заказа
		/// </summary>
		[Display(Name = "Причина отмены онлайн заказа")]
		public virtual OnlineOrderCancellationReason OnlineOrderCancellationReason
		{
			get => _onlineOrderCancellationReason;
			set => SetField(ref _onlineOrderCancellationReason, value);
		}
		
		/// <summary>
		/// Строки онлайн-заказа
		/// </summary>
		[Display(Name = "Строки онлайн заказа")]
		public virtual IList<OnlineOrderItem> OnlineOrderItems
		{
			get => _onlineOrderItems;
			set => SetField(ref _onlineOrderItems, value);
		}
		
		/// <summary>
		/// Пакеты аренды
		/// </summary>
		[Display(Name = "Пакеты аренды")]
		public virtual IList<OnlineFreeRentPackage> OnlineRentPackages
		{
			get => _onlineRentPackages;
			set => SetField(ref _onlineRentPackages, value);
		}

		/// <summary>
		/// Признак того, что точка доставки не принадлежит контрагенту
		/// </summary>
		public virtual bool? IsDeliveryPointNotBelongCounterparty
		{
			get => _isDeliveryPointNotBelongCounterparty;
			protected set => SetField(ref _isDeliveryPointNotBelongCounterparty, value);
		}

		/// <summary>
		/// Дата следующего звонка
		/// </summary>
		[Display(Name = "Дата следующего звонка")]
		public virtual DateTime? NextCallDate
		{
			get => _nextCallDate;
			set
			{
				if(NextCallDate != null && NextCallDate != value)
				{
					NextCallDateChanged = DateTime.Now;
				}

				SetField(ref _nextCallDate, value);
			}
		}

		/// <summary>
		/// Дата изменения следующего звонка
		/// </summary>
		[Display(Name = "Дата изменения следующего звонка")]
		public virtual DateTime? NextCallDateChanged
		{
			get => _nextCallDateChanged;
			set => SetField(ref _nextCallDateChanged, value);
		}

		/// <summary>
		/// Комментарии оператора
		/// </summary>
		[Display(Name = "Комментарии оператора")]
		public virtual IList<OnlineOrderOperatorComments> OperatorComments
		{
			get => _operatorComments;
			set => SetField(ref _operatorComments, value);
		}

		/// <summary>
		/// Есть услуги СЦ
		/// </summary>
		[Display(Name = "Есть услуги СЦ")]
		public virtual bool HasService
		{
			get => _hasService;
			set => SetField(ref _hasService, value);
		}

				/// <summary>
		/// Состояние интеграции онлайн-заказа с Mindbox
		/// </summary>
		public virtual OnlineOrderMindboxState MindboxState
		{
			get => _mindboxState;
			set
			{
				if(_mindboxState == value)
				{
					return;
				}

				_mindboxState = value;

				if(_mindboxState != null)
				{
					_mindboxState.OnlineOrder = this;
				}

				OnPropertyChanged(nameof(MindboxState));
			}
		}

		private OnlineOrderMindboxState GetOrCreateMindboxState()
		{
			if(_mindboxState is null)
			{
				MindboxState = new OnlineOrderMindboxState();
			}

			return _mindboxState;
		}

		/// <summary>
		/// Идентификатор заказа в Mindbox
		/// </summary>
		[Display(Name = "ID заказа в Mindbox")]
		public virtual long? MindboxOrderId
		{
			get => _mindboxState?.MindboxOrderId;
			set => GetOrCreateMindboxState().MindboxOrderId = value;
		}

		/// <summary>
		/// Ключ идемпотентности операции Mindbox
		/// </summary>
		[Display(Name = "Ключ идемпотентности Mindbox")]
		public virtual Guid? MindboxTransactionId
		{
			get => _mindboxState?.MindboxTransactionId;
			set => GetOrCreateMindboxState().MindboxTransactionId = value;
		}

		/// <summary>
		/// Количество списанных бонусов
		/// </summary>
		[Display(Name = "Списано бонусов")]
		public virtual int BonusesWrittenOff
		{
			get => _mindboxState?.BonusesWrittenOff ?? 0;
			set => GetOrCreateMindboxState().BonusesWrittenOff = value;
		}

		/// <summary>
		/// Количество бонусов к начислению
		/// </summary>
		[Display(Name = "Бонусов к начислению")]
		public virtual int? BonusesToEarn
		{
			get => _mindboxState?.BonusesToEarn;
			set => GetOrCreateMindboxState().BonusesToEarn = value;
		}

		/// <summary>
		/// Списание бонусов подтверждено Mindbox либо не зависит от Mindbox
		/// </summary>
		public virtual bool AreBonusesWrittenOffConfirmed =>
			BonusesWrittenOff <= 0
			|| !MindboxTransactionId.HasValue
			|| MindboxStatus == MindboxCounterpartyOutboxStatus.Sent;

		/// <summary>
		/// Заказ ожидает повторного обращения клиента после ошибки списания бонусов
		/// </summary>
		public virtual bool IsAwaitingClient =>
			MindboxState?.AwaitingClientSince != null;

		/// <summary>
		/// Дата, с которой заказ ожидает повторного обращения клиента
		/// </summary>
		[Display(Name = "Ожидает клиента с")]
		public virtual DateTime? AwaitingClientSince
		{
			get => _mindboxState?.AwaitingClientSince;
			set => GetOrCreateMindboxState().AwaitingClientSince = value;
		}

		/// <summary>
		/// Статус отправки онлайн-заказа в Mindbox
		/// </summary>
		[Display(Name = "Статус отправки в Mindbox")]
		public virtual MindboxCounterpartyOutboxStatus MindboxStatus
		{
			get => _mindboxState?.MindboxStatus ?? MindboxCounterpartyOutboxStatus.Unknown;
			set => GetOrCreateMindboxState().MindboxStatus = value;
		}

		/// <summary>
		/// Текст последней ошибки Mindbox
		/// </summary>
		[Display(Name = "Последняя ошибка Mindbox")]
		public virtual string MindboxLastError
		{
			get => _mindboxState?.MindboxLastError;
			set => GetOrCreateMindboxState().MindboxLastError = value;
		}

		/// <summary>
		/// Дата последней попытки отправки в Mindbox
		/// </summary>
		[Display(Name = "Дата последней попытки Mindbox")]
		public virtual DateTime? MindboxLastAttemptAt
		{
			get => _mindboxState?.MindboxLastAttemptAt;
			set => GetOrCreateMindboxState().MindboxLastAttemptAt = value;
		}

		/// <summary>
		/// Количество попыток отправки в Mindbox
		/// </summary>
		[Display(Name = "Количество попыток Mindbox")]
		public virtual int MindboxAttempts
		{
			get => _mindboxState?.MindboxAttempts ?? 0;
			set => GetOrCreateMindboxState().MindboxAttempts = value;
		}

		/// <summary>
		/// HTTP-код последнего ответа Mindbox
		/// </summary>
		[Display(Name = "HTTP-код последнего ответа Mindbox")]
		public virtual int? MindboxLastHttpStatusCode
		{
			get => _mindboxState?.MindboxLastHttpStatusCode;
			set => GetOrCreateMindboxState().MindboxLastHttpStatusCode = value;
		}

		/// <summary>
		/// Статус последнего ответа Mindbox
		/// </summary>
		[Display(Name = "Статус последнего ответа Mindbox")]
		public virtual string MindboxLastStatus
		{
			get => _mindboxState?.MindboxLastStatus;
			set => GetOrCreateMindboxState().MindboxLastStatus = value;
		}

		/// <summary>
		/// Идентификатор последней ошибки Mindbox
		/// </summary>
		[Display(Name = "ID последней ошибки Mindbox")]
		public virtual string MindboxLastErrorId
		{
			get => _mindboxState?.MindboxLastErrorId;
			set => GetOrCreateMindboxState().MindboxLastErrorId = value;
		}

		/// <summary>
		/// Снимок состава и статусов онлайн-заказа в Mindbox
		/// </summary>
		[Display(Name = "Снимок состава и статусов Mindbox")]
		public virtual string MindboxSnapshot
		{
			get => _mindboxState?.MindboxSnapshot;
			set => GetOrCreateMindboxState().MindboxSnapshot = value;
		}

		/// <summary>
		/// Дата обновления снимка Mindbox
		/// </summary>
		[Display(Name = "Дата обновления снимка Mindbox")]
		public virtual DateTime? MindboxSnapshotUpdatedAt
		{
			get => _mindboxState?.MindboxSnapshotUpdatedAt;
			set => GetOrCreateMindboxState().MindboxSnapshotUpdatedAt = value;
		}

		/// <summary>
		/// Дата последнего изменения для Mindbox
		/// </summary>
		[Display(Name = "Дата последнего изменения для Mindbox")]
		public virtual DateTime? MindboxLastChangeAt
		{
			get => _mindboxState?.MindboxLastChangeAt;
			set => GetOrCreateMindboxState().MindboxLastChangeAt = value;
		}

		/// <summary>
		/// Дата постановки онлайн-заказа в очередь Mindbox
		/// </summary>
		[Display(Name = "Дата постановки в очередь Mindbox")]
		public virtual DateTime? MindboxSyncRequestedAt
		{
			get => _mindboxState?.MindboxSyncRequestedAt;
			set => GetOrCreateMindboxState().MindboxSyncRequestedAt = value;
		}

		/// <summary>
		/// Признак доступности бонусов клиенту
		/// </summary>
		[Display(Name = "Бонусы доступны клиенту")]
		public virtual bool BonusesAvailable
		{
			get => _mindboxState?.BonusesAvailable ?? false;
			set => GetOrCreateMindboxState().BonusesAvailable = value;
		}
/// <summary>
		/// Версия онлайн заказа
		/// </summary>
		public abstract OnlineOrderVersion OrderVersion { get; }
		
		/// <summary>
		/// Позиции онлайн-заказа как элементы продажи
		/// </summary>
		public virtual IEnumerable<ISaleItem> SaleItems => OnlineOrderItems;

		/// <summary>
		/// Заказ не оплачен онлайн и время на оплату не истекло
		/// </summary>
		/// <param name="timeToPayInSeconds">Общее время на оплату в секундах</param>
		/// <returns></returns>
		public virtual bool IsNeedOnlinePayment(double timeToPayInSeconds) =>
			OnlineOrderPaymentType == OnlineOrderPaymentType.PaidOnline
				&& OnlineOrderStatus == OnlineOrderStatus.WaitingForPayment
				&& OnlineOrderPaymentStatus != OnlineOrderPaymentStatus.Paid
				&& (DateTime.Now - Created).TotalSeconds < timeToPayInSeconds;
		
		/// <summary>
		/// Заказ не оплачен онлайн и время на оплату истекло, но он еще не переведен на ручную обработку
		/// </summary>
		/// <param name="timeToPayInSeconds">Общее время на оплату в секундах</param>
		/// <param name="timeToTransferToManualProcessing">Общее время на перевод на ручную обработку</param>
		/// <returns></returns>
		public virtual bool IsNeedOnlinePaymentButTimeIsUp(double timeToPayInSeconds, double timeToTransferToManualProcessing)
		{
			var secondsFromCreated = (DateTime.Now - Created).TotalSeconds;
			return OnlineOrderPaymentType == OnlineOrderPaymentType.PaidOnline
				&& OnlineOrderStatus == OnlineOrderStatus.WaitingForPayment
				&& OnlineOrderPaymentStatus != OnlineOrderPaymentStatus.Paid
				&& secondsFromCreated >= timeToPayInSeconds
				&& secondsFromCreated < timeToTransferToManualProcessing;
		}
		
		/// <summary>
		/// Заказ не оплачен онлайн и не наступило время для перевода на ручную обработку
		/// </summary>
		/// <param name="timeToTransferToManualProcessing">Общее время на перевод на ручную обработку</param>
		/// <returns></returns>
		public virtual bool IsNeedOnlinePaymentAndTimeToTransferToManualHasNotCome(double timeToTransferToManualProcessing)
		{
			var secondsFromCreated = (DateTime.Now - Created).TotalSeconds;
			return OnlineOrderPaymentType == OnlineOrderPaymentType.PaidOnline
				&& OnlineOrderStatus == OnlineOrderStatus.WaitingForPayment
				&& OnlineOrderPaymentStatus != OnlineOrderPaymentStatus.Paid
				&& secondsFromCreated < timeToTransferToManualProcessing;
		}

		/// <summary>
		/// Переводит онлайн-заказ в статус «Заказ оформлен» и связывает его с выставленными ERP-заказами
		/// </summary>
		/// <param name="orders">Выставленные ERP-заказы</param>
		/// <param name="employee">Сотрудник, у которого в работе заявка</param>
		public virtual void SetOrderPerformed(IEnumerable<Order> orders, Employee employee = null)
		{
			if(employee != null)
			{
				EmployeeWorkWith = employee;
			}

			foreach(var order in orders)
			{
				Orders.Add(order);
			}

			OnlineOrderStatus = OnlineOrderStatus.OrderPerformed;
		}

		/// <summary>
		/// Обновляет платёжные и доставочные данные онлайн-заказа по запросу на изменение
		/// </summary>
		/// <param name="deliverySchedule">Новое время доставки</param>
		/// <param name="data">Данные запроса на изменение онлайн-заказа</param>
		public virtual void UpdateOnlineOrder(DeliverySchedule deliverySchedule, UpdateOnlineOrderFromChangeRequest data)
		{
			UpdateOnlineOrderPaymentData(
					data.OnlineOrderPaymentType, data.OnlinePaymentSource, data.PaymentStatus, data.UnPaidReason, data.OnlinePayment);
			UpdateOnlineOrderDeliveryData(deliverySchedule, data.DeliveryScheduleId, data.DeliveryDate, data.IsFastDelivery);
		}
		
		/// <summary>
		/// Обновляет данные об оплате онлайн-заказа
		/// </summary>
		/// <param name="paymentType">Форма оплаты</param>
		/// <param name="paymentSource">Источник оплаты</param>
		/// <param name="paymentStatus">Статус оплаты</param>
		/// <param name="unPaidReason">Причина неоплаты</param>
		/// <param name="onlinePayment">Номер оплаты</param>
		public virtual void UpdateOnlineOrderPaymentData(
			OnlineOrderPaymentType? paymentType,
			OnlinePaymentSource? paymentSource,
			OnlineOrderPaymentStatus? paymentStatus,
			string unPaidReason,
			int? onlinePayment
		)
		{
			if(paymentType is null || paymentStatus is null)
			{
				return;
			}
			
			OnlineOrderPaymentType = paymentType.Value;
			OnlinePaymentSource = paymentSource;
			OnlineOrderPaymentStatus = paymentStatus.Value;
			OnlinePayment = onlinePayment;

			if(OnlineOrderPaymentType != OnlineOrderPaymentType.PaidOnline && OnlineOrderStatus == OnlineOrderStatus.WaitingForPayment)
			{
				OnlineOrderStatus = OnlineOrderStatus.New;
				ClearPaymentDataWithReason();
				return;
			}
			
			if(paymentStatus == OnlineOrderPaymentStatus.Paid)
			{
				if(OnlineOrderStatus == OnlineOrderStatus.WaitingForPayment)
				{
					OnlineOrderStatus = OnlineOrderStatus.New;
				}
				UnPaidReason = null;
			}
			else
			{
				UnPaidReason = unPaidReason;
			}
		}
		
		/// <summary>
		/// Обновляет данные о доставке онлайн-заказа
		/// </summary>
		/// <param name="deliverySchedule">Новое время доставки</param>
		/// <param name="deliveryScheduleId">Идентификатор времени доставки</param>
		/// <param name="deliveryDate">Новая дата доставки</param>
		/// <param name="isFastDelivery">Признак доставки за час</param>
		public virtual void UpdateOnlineOrderDeliveryData(
			DeliverySchedule deliverySchedule,
			int? deliveryScheduleId,
			DateTime? deliveryDate,
			bool isFastDelivery
		)
		{
			if(deliverySchedule is null || deliveryDate is null)
			{
				return;
			}
			
			UpdateDeliverySchedule(deliverySchedule, deliveryScheduleId);
			DeliveryDate = deliveryDate.Value;
			IsFastDelivery = isFastDelivery;
		}

		/// <summary>
		/// Пытается перевести неоплаченный онлайн-заказ на ручную обработку по истечении времени ожидания
		/// </summary>
		/// <param name="timeToTransferInSeconds">Время ожидания до перевода на ручную обработку в секундах</param>
		/// <param name="message">Сообщение о причине перевода</param>
		/// <returns>true, если заказ переведён на ручную обработку; иначе false</returns>
		public virtual bool TryMoveToManualProcessingWithoutPaymentByUnPaidReason(
			double timeToTransferInSeconds,
			string message)
		{
			if((DateTime.Now - Created).TotalSeconds >= timeToTransferInSeconds)
			{
				if(OnlineOrderPaymentStatus != OnlineOrderPaymentStatus.Paid)
				{
					ClearPaymentData();
				}
				
				OnlineOrderStatus = OnlineOrderStatus.New;
				UnPaidReason = string.IsNullOrWhiteSpace(_unPaidReason) ? $"\n{message}" : $"\n{message}. Причина : {_unPaidReason}";
				return true;
			}
			
			return false;
		}

		/// <summary>
		/// Устанавливает признак того, что точка доставки не принадлежит контрагенту
		/// </summary>
		/// <param name="value">Признак несоответствия точки доставки контрагенту</param>
		public virtual void SetDeliveryPointNotBelongCounterparty(bool value) => IsDeliveryPointNotBelongCounterparty = value;

		/// <summary>
		/// Возвращает строковое представление онлайн-заказа
		/// </summary>
		/// <returns>Строковое представление онлайн-заказа</returns>
		public override string ToString()
		{
			return Id > 0 ? $"{OnlineOrderName} №{Id} от {_deliveryDate:d}" : $"Новый {OnlineOrderName.ToLower()}";
		}

		/// <summary>
		/// Проверяет корректность данных онлайн-заказа
		/// </summary>
		/// <param name="validationContext">Контекст валидации</param>
		/// <returns>Результаты валидации</returns>
		public virtual IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
		{
			if(NextCallDateChanged != null && NextCallDate < NextCallDateChanged.Value.Date)
			{
				yield return new ValidationResult("Нельзя ставить дату следующего звонка раньше сегодняшнего дня");
			}
		}

		private void UpdateDeliverySchedule(DeliverySchedule deliverySchedule, int? deliveryScheduleId)
		{
			DeliveryScheduleId = deliveryScheduleId;
			DeliverySchedule = deliverySchedule;
		}
		
		private void ClearPaymentData()
		{
			OnlinePayment = null;
			OnlinePaymentSource = null;
		}
		
		private void ClearPaymentDataWithReason()
		{
			ClearPaymentData();
			UnPaidReason = null;
		}
		
		/// <summary>
		/// Необходимо чтобы Nhibernate мог привести Proxy базового класса (OnlineOrder)
		/// к конкретному классу наследнику
		/// </summary>
		public virtual T As<T>() where T : OnlineOrder
		{
			return this as T;
		}
	}
}
