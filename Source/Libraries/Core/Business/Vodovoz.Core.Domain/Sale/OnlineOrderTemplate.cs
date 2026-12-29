using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using QS.DomainModel.Entity;
using QS.DomainModel.Entity.EntityPermissions;
using QS.Extensions.Observable.Collections.List;
using QS.HistoryLog;
using Vodovoz.Core.Domain.Clients;
using Vodovoz.Core.Domain.Logistics;
using Vodovoz.Core.Domain.Payments.PaymentsByToken;

namespace Vodovoz.Core.Domain.Sale
{
	[Appellative(Gender = GrammaticalGender.Masculine,
		NominativePlural = "Шаблоны автозаказов с ИПЗ",
		Nominative = TemplateTitle,
		Prepositional = "Шаблонe автозаказа с ИПЗ",
		PrepositionalPlural = "Шаблонах автозаказов с ИПЗ"
	)]
	[HistoryTrace]
	[EntityPermission]
	public class OnlineOrderTemplate : PropertyChangedBase, IDomainObject
	{
		public const string TemplateTitle = "Шаблон автозаказа с ИПЗ";

		private DateTime _version;
		private DateTime _createdAt;
		private Source _source;
		private Guid? _externalCounterpartyId;
		private bool _isSelfDelivery;
		private bool _isFastDelivery;
		private string _contactPhone;
		private OnlineOrderTemplatePaymentType _paymentType;
		private bool _isNeedConfirmationByCall;
		private bool _dontArriveBeforeInterval;
		private int _counterpartyId;
		private int _deliveryPointId;
		private int _authorId;
		private int? _selfDeliveryGeoGroupId;
		private int? _callBeforeArrivalMinutes;
		private int? _bottlesReturn;
		private decimal? _trifle;
		private string _comment;
		private DateTime _expectedDeliveryDate;
		private DateTime _nextDeliveryDate;
		private IObservableList<int> _saleItems = new ObservableList<int>();
		private IObservableList<int> _promoSets = new ObservableList<int>();
		private IObservableList<int> _freeRentPackages = new ObservableList<int>();
		private TemplateDeliveryScheduleData _schedule;
		private OnlineOrderTemplateStatus _status;
		private bool _hasDiscrepancies;
		private OnlinePaymentByToken _paymentByToken;
		private LogisticsRequirements _logisticsRequirements;

		public OnlineOrderTemplate() { }
		
		protected OnlineOrderTemplate(
			Source source,
			int authorId,
			Guid? externalCounterpartyId,
			int counterpartyId,
			int deliveryPointId,
			bool isSelfDelivery,
			int? selfDeliveryGeoGroupId,
			bool isFastDelivery,
			bool isNeedConfirmationByCall,
			bool dontArriveBeforeInterval,
			int? callBeforeArrivalMinutes,
			int? bottlesReturn,
			OnlineOrderTemplatePaymentType paymentType,
			string contactPhone,
			string comment,
			TemplateDeliveryScheduleData schedule,
			int? trifle,
			int? sourceOnlineOrderId = null
			)
		{
			Source = source;
			AuthorId = authorId;
			ExternalCounterpartyId = externalCounterpartyId;
			CreatedAt = DateTime.Now;
			IsSelfDelivery = isSelfDelivery;
			SelfDeliveryGeoGroupId = selfDeliveryGeoGroupId;
			IsFastDelivery = isFastDelivery;
			IsNeedConfirmationByCall = isNeedConfirmationByCall;
			DontArriveBeforeInterval = dontArriveBeforeInterval;
			CounterpartyId = counterpartyId;
			DeliveryPointId = deliveryPointId;
			CallBeforeArrivalMinutes = callBeforeArrivalMinutes;
			BottlesReturn = bottlesReturn;
			PaymentType = paymentType;
			ContactPhone = contactPhone;
			Comment = comment;
			Schedule = schedule;
			Trifle = trifle;
			SourceOnlineOrderId = sourceOnlineOrderId;
			Status = OnlineOrderTemplateStatus.New;
		}

		/// <summary>
		/// Идентификатор
		/// </summary>
		public virtual int Id { get; set; }
		
		/// <summary>
		/// Версия (время последнего изменения)
		/// </summary>
		[Display(Name = "Версия")]
		public virtual DateTime Version
		{
			get => _version;
			set => SetField(ref _version, value);
		}

		/// <summary>
		/// Дата и время создания
		/// </summary>
		[Display(Name = "Дата и время создания")]
		public virtual DateTime CreatedAt
		{
			get => _createdAt;
			set => SetField(ref _createdAt, value);
		}
		
		/// <summary>
		/// Источник шаблона
		/// </summary>
		[Display(Name = "Источник шаблона")]
		public virtual Source Source
		{
			get => _source;
			set => SetField(ref _source, value);
		}

		/// <summary>
		/// Идентификатор онлайн заказа из которого был создан шаблон автозаказа
		/// </summary>
		[Display(Name = "Идентификатор онлайн заказа(источника шаблона)")]
		public virtual int? SourceOnlineOrderId { get; set; }
		
		/// <summary>
		/// Идентификатор последнего созданного онлайн заказа
		/// </summary>
		[Display(Name = "Идентификатор последнего созданного онлайн заказа")]
		public virtual int? LastOnlineOrderId { get; set; }
		
		/// <summary>
		/// Внешний Id пользователя
		/// </summary>
		[Display(Name = "Внешний Id пользователя")]
		public virtual Guid? ExternalCounterpartyId
		{
			get => _externalCounterpartyId;
			set => SetField(ref _externalCounterpartyId, value);
		}
		
		/// <summary>
		/// Самовывоз
		/// </summary>
		[Display(Name = "Самовывоз")]
		public virtual bool IsSelfDelivery
		{
			get => _isSelfDelivery;
			set => SetField(ref _isSelfDelivery, value);
		}
		
		/// <summary>
		/// Доставка за час
		/// </summary>
		[Display(Name = "Доставка за час")]
		public virtual bool IsFastDelivery
		{
			get => _isFastDelivery;
			set => SetField(ref _isFastDelivery, value);
		}
		
		/// <summary>
		/// Тип оплаты
		/// </summary>
		[Display(Name = "Тип оплаты")]
		public virtual OnlineOrderTemplatePaymentType PaymentType
		{
			get => _paymentType;
			set => SetField(ref _paymentType, value);
		}

		/// <summary>
		/// Данные по доставке автозаказа
		/// </summary>
		[Display(Name = "Данные по доставке автозаказа")]
		public virtual TemplateDeliveryScheduleData Schedule
		{
			get => _schedule;
			set => SetField(ref _schedule, value);
		}

		/// <summary>
		/// Отзвон за
		/// </summary>
		[Display(Name = "Отзвон за")]
		public virtual int? CallBeforeArrivalMinutes
		{
			get => _callBeforeArrivalMinutes;
			set => SetField(ref _callBeforeArrivalMinutes, value);
		}

		/// <summary>
		/// Подтверждение по телефону
		/// </summary>
		[Display(Name = "Подтверждение по телефону")]
		public virtual bool IsNeedConfirmationByCall
		{
			get => _isNeedConfirmationByCall;
			set => SetField(ref _isNeedConfirmationByCall, value);
		}
		
		/// <summary>
		/// Не приезжать раньше интервала
		/// </summary>
		[Display(Name = "Не приезжать раньше интервала")]
		public virtual bool DontArriveBeforeInterval
		{
			get => _dontArriveBeforeInterval;
			set => SetField(ref _dontArriveBeforeInterval, value);
		}
		
		/// <summary>
		/// Бутылей на возврат
		/// </summary>
		[Display(Name = "Бутылей на возврат")]
		public virtual int? BottlesReturn
		{
			get => _bottlesReturn;
			set => SetField(ref _bottlesReturn, value);
		}
		
		/// <summary>
		/// Комментарий
		/// </summary>
		[Display(Name = "Комментарий")]
		public virtual string Comment
		{
			get => _comment;
			set => SetField(ref _comment, value);
		}

		/// <summary>
		/// Идентификатор клиента
		/// </summary>
		[Display(Name = "Идентификатор клиента")]
		public virtual int CounterpartyId
		{
			get => _counterpartyId;
			set => SetField(ref _counterpartyId, value);
		}

		/// <summary>
		/// Идентификатор ТД
		/// </summary>
		[Display(Name = "Идентификатор ТД")]
		public virtual int DeliveryPointId
		{
			get => _deliveryPointId;
			set => SetField(ref _deliveryPointId, value);
		}
		
		/// <summary>
		/// Идентификатор автора шаблона
		/// </summary>
		[Display(Name = "Идентификатор автора шаблона")]
		public virtual int AuthorId
		{
			get => _authorId;
			set => SetField(ref _authorId, value);
		}
		
		/// <summary>
		/// Идентификатор гео группы для самовывоза
		/// </summary>
		[Display(Name = "Id гео группы для самовывоза")]
		public virtual int? SelfDeliveryGeoGroupId
		{
			get => _selfDeliveryGeoGroupId;
			set => SetField(ref _selfDeliveryGeoGroupId, value);
		}
		
		/// <summary>
		/// Номер для связи
		/// </summary>
		[Display(Name = "Номер для связи")]
		public virtual string ContactPhone
		{
			get => _contactPhone;
			set => SetField(ref _contactPhone, value);
		}
		
		/// <summary>
		/// Сдача с
		/// </summary>
		[Display(Name = "Сдача с")]
		public virtual decimal? Trifle
		{
			get => _trifle;
			set => SetField(ref _trifle, value);
		}
		
		/// <summary>
		/// Список идентификаторов товаров
		/// </summary>
		[Display(Name = "Список идентификаторов товаров")]
		public virtual IObservableList<int> SaleItems
		{
			get => _saleItems;
			set => SetField(ref _saleItems, value);
		}

		/// <summary>
		/// Список идентификаторов промонаборов шаблона
		/// </summary>
		[Display(Name = "Список идентификаторов товаров")]
		public virtual IObservableList<int> PromoSets
		{
			get => _promoSets;
			set => SetField(ref _promoSets, value);
		}

		/// <summary>
		/// Список идентификаторов пакетов аренды шаблона
		/// </summary>
		[Display(Name = "Список идентификаторов товаров")]
		public virtual IObservableList<int> FreeRentPackages
		{
			get => _freeRentPackages;
			set => SetField(ref _freeRentPackages, value);
		}

		/// <summary>
		/// Платеж по токену
		/// </summary>
		[Display(Name = "Данные для платежа по токену")]
		public virtual OnlinePaymentByToken PaymentByToken
		{
			get => _paymentByToken;
			set => SetField(ref _paymentByToken, value);
		}
		
		/// <summary>
		/// Требования к логистике
		/// </summary>
		[Display(Name = "Требования к логистике")]
		public virtual LogisticsRequirements LogisticsRequirements
		{
			get => _logisticsRequirements;
			set => SetField(ref _logisticsRequirements, value);
		}

		/// <summary>
		/// Статус
		/// </summary>
		[Display(Name = "Статус")]
		public virtual OnlineOrderTemplateStatus Status
		{
			get => _status;
			set => SetField(ref _status, value);
		}
		
		/// <summary>
		/// Есть расхождения
		/// </summary>
		[Display(Name = "Есть расхождения")]
		public virtual bool HasDiscrepancies
		{
			get => _hasDiscrepancies;
			set => SetField(ref _hasDiscrepancies, value);
		}

		public virtual bool CanPause =>
			Id > 0
			&& Status == OnlineOrderTemplateStatus.Active;

		public virtual bool CanResume =>
			Id > 0
			&& Status == OnlineOrderTemplateStatus.Paused;

		public virtual bool IsArchive => Status == OnlineOrderTemplateStatus.Archived;

		/// <summary>
		/// Можно перевести на оплату клиентом
		/// </summary>
		public virtual bool CanMoveToPay =>
			NeedAdvancePayment()
			&& HasTokenProblem()
			&& Status == OnlineOrderTemplateStatus.New;
		
		/// <summary>
		/// Получение ближайшей даты доставки
		/// </summary>
		public virtual DateTime GetNearestDeliveryDate =>
			DateTime.Today > Schedule.NearestDeliveryDate
				? Schedule.NextDeliveryDate
				: Schedule.NearestDeliveryDate;
		
		public override string ToString()
		{
			if(Id == 0)
			{
				return $"Новый {TemplateTitle.ToLower()}";
			}

			return $"{TemplateTitle} №{Id}";
		}
		
		/// <summary>
		/// Перевод в "требует внимания" из-за расхождений параметров (интервал, номенклатура и т.п.).
		/// Токен не трогаем
		/// </summary>
		public virtual void ToRequiresAttention()
		{
			HasDiscrepancies = true;
			Status = OnlineOrderTemplateStatus.RequiresAttention;
		}
		
		/// <summary>
		/// Проблема с оплатой: статус шаблона + пометка токена.
		/// Вызывать только при жёстком отказе / требовании 3-D Secure — мягкий отказ токен не портит.
		/// Сохранение PaymentByToken остаётся на вызывающей стороне (каскада нет)
		/// </summary>
		public virtual void ToPaymentProblemAttention()
		{
			Status = OnlineOrderTemplateStatus.RequiresAttention;
			
			if(PaymentByToken != null)
			{
				PaymentByToken.State = TokenState.Problem;
			}
		}
		
		/// <summary>
		/// Снятие проблемы с оплатой: токен снова рабочий;
		/// статус возвращается в Active, если RequiresAttention был из-за оплаты.
		/// Paused не трогаем — токен при этом чинится
		/// </summary>
		public virtual void ResolvePaymentProblem()
		{
			if(PaymentByToken != null
				&& PaymentByToken.State == TokenState.Problem)
			{
				PaymentByToken.State = TokenState.Attached;
			}
			
			if(Status == OnlineOrderTemplateStatus.RequiresAttention
				&& !HasDiscrepancies)
			{
				Status = OnlineOrderTemplateStatus.Active;
			}
		}

		public virtual void Resume(DateTime nextDeliveryDate)
		{
			if(Status != OnlineOrderTemplateStatus.Paused)
			{
				throw new InvalidOperationException("Нельзя возобновлять автозаказ не в остановленном статусе! Проверьте логику");
			}
			
			Status = OnlineOrderTemplateStatus.Active;
			Schedule.FirstDeliveryDate = nextDeliveryDate;
		}
		
		public virtual bool NeedAdvancePayment()
		{
			return !PostPaymentTypes.Contains(PaymentType);
		}

		public virtual bool HasTokenProblem()
		{
			if(NeedAdvancePayment()
				&& (PaymentByToken is null
					|| string.IsNullOrWhiteSpace(PaymentByToken.Token)
					|| PaymentByToken.State == TokenState.Problem))
			{
				return true;
			}
			
			return false;
		}
		
		public virtual void UpdateDeliveryDates(IReadOnlyList<DateTime> nextDeliveryDates)
		{
			Schedule.NearestDeliveryDate = nextDeliveryDates[0];
			Schedule.NextDeliveryDate = nextDeliveryDates[1];
		}

		public static OnlineOrderTemplatePaymentType[] PostPaymentTypes => new OnlineOrderTemplatePaymentType[]
		{
			OnlineOrderTemplatePaymentType.Cash,
			OnlineOrderTemplatePaymentType.Terminal
		};

		public static OnlineOrderTemplateStatus[] CanArchiveStatuses { get; } =
		{
			OnlineOrderTemplateStatus.Active,
			OnlineOrderTemplateStatus.Paused,
			OnlineOrderTemplateStatus.RequiresAttention
		};

		public static OnlineOrderTemplate Create(
			Source source,
			int authorId,
			Guid? externalCounterpartyId,
			int counterpartyId,
			int deliveryPointId,
			bool isSelfDelivery,
			int? selfDeliveryGeoGroupId,
			bool isFastDelivery,
			bool isNeedConfirmationByCall,
			bool dontArriveBeforeInterval,
			int? callBeforeArrivalMinutes,
			int? bottlesReturn,
			OnlineOrderTemplatePaymentType paymentType,
			string contactPhone,
			string comment,
			TemplateDeliveryScheduleData schedule,
			int? trifle,
			int? sourceOnlineOrderId = null
			) => new OnlineOrderTemplate(
				source,
				authorId,
				externalCounterpartyId,
				counterpartyId,
				deliveryPointId,
				isSelfDelivery,
				selfDeliveryGeoGroupId,
				isFastDelivery,
				isNeedConfirmationByCall,
				dontArriveBeforeInterval,
				callBeforeArrivalMinutes,
				bottlesReturn,
				paymentType,
				contactPhone,
				comment,
				schedule,
				trifle,
				sourceOnlineOrderId
				);

		public static OnlinePaymentByToken CreatePaymentByToken(
			Source source,
			int templateId,
			int organizationId,
			Guid? externalCounterpartyId,
			TemplatePaymentByTokenData paymentByTokenData)
			=> OnlinePaymentByToken.Create(source, templateId, organizationId, externalCounterpartyId, paymentByTokenData);
	}
}
