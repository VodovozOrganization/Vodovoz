using System;

namespace Vodovoz.Settings.Notifications
{
	/// <summary>
	/// Настройки отправки уведомлений в Битрикс24
	/// </summary>
	public interface IBitrixNotificationsSendSettings
	{
		/// <summary>
		/// Наши организации по которымм отправляются уведомлений по долгам по безналу в Битрикс24
		/// </summary>
		int[] CashlessDebtsOrganizations { get; }
		/// <summary>
		/// Интервал отправки уведомлений по долгам по безналу в Битрикс24
		/// </summary>
		TimeSpan CashlessDebtsNotificationsSendInterval { get; }

		/// <summary>
		/// Адрес базового URL Битрикс24
		/// </summary>
		string BitrixBaseUrl { get; }

		/// <summary>
		/// Токен для доступа к API Битрикс24
		/// </summary>
		string BitrixToken { get; }

		/// <summary>
		/// Таймаут клиента отправки уведомлений в Битрикс24
		/// </summary>
		TimeSpan ClientTimeout { get; }

		/// <summary>
		/// Адрес базового URL Битрикс24 для создания сделок
		/// </summary>
		string BitrixDealsBaseUrl { get; }

		/// <summary>
		/// Id пользователя Битрикс24 для создания сделок
		/// </summary>
		string BitrixDealsUser { get; }

		/// <summary>
		/// Токен доступа Битрикс24 для создания сделок
		/// </summary>
		string BitrixDealsToken { get; }

		/// <summary>
		/// Интервал проверки необходимости создания сделок по плановым заказам в Битрикс24
		/// </summary>
		TimeSpan PlannedOrdersNotificationsSendInterval { get; }

		/// <summary>
		/// Время начала интервала для создания сделок по плановым заказам в Битрикс24 (по Москве)
		/// </summary>
		TimeSpan PlannedOrdersSendTimeFrom { get; }

		/// <summary>
		/// Время окончания интервала для создания сделок по плановым заказам в Битрикс24 (по Москве)
		/// </summary>
		TimeSpan PlannedOrdersSendTimeTo { get; }

		/// <summary>
		/// Количество дней до планируемого заказа, если у клиента был только один заказ
		/// </summary>
		int PlannedOrdersDaysToNextOrderAfterSingleOrder { get; }

		/// <summary>
		/// Включена ли отправка уведомлений по плановым заказам в Битрикс24
		/// Когда выключена, воркер отправки не выполняет работу
		/// </summary>
		bool PlannedOrdersNotificationsSendEnabled { get; }

		/// <summary>
		/// Интервал работы воркера создания сделок по последним сервисным заказам в Битрикс24
		/// </summary>
		TimeSpan LastServiceOrdersNotificationsSendInterval { get; }

		/// <summary>
		/// Время начала интервала для создания сделок по последним сервисным заказам в Битрикс24 (по Москве)
		/// </summary>
		TimeSpan LastServiceOrdersSendTimeFrom { get; }

		/// <summary>
		/// Время окончания интервала для создания сделок по последним сервисным заказам в Битрикс24 (по Москве)
		/// </summary>
		TimeSpan LastServiceOrdersSendTimeTo { get; }

		/// <summary>
		/// Включена ли отправка уведомлений по последним сервисным заказам в Битрикс24
		/// </summary>
		bool LastServiceOrdersNotificationsSendEnabled { get; }

		/// <summary>
		/// Минимальное количество дней с даты доставки последнего сервисного заказа,
		/// по истечении которого по клиенту создаётся сделка в Битрикс24
		/// </summary>
		int LastServiceOrdersMinDaysSinceLastOrder { get; }

		/// <summary>
		/// Минимальная дата доставки последнего сервисного заказа (включительно),
		/// начиная с которой по клиенту создаётся сделка в Битрикс24
		/// </summary>
		DateTime LastServiceOrdersMinDeliveryDate { get; }

		/// <summary>
		/// Интервал работы воркера создания сделок по недовозам в Битрикс24.
		/// </summary>
		TimeSpan UndeliveredOrdersSendInterval { get; }

		/// <summary>
		/// Включена ли отправка недовозов в Битрикс24.
		/// </summary>
		bool UndeliveredOrdersSendEnabled { get; }

		/// <summary>
		/// Минимальное время изменения недовоза, начиная с которого недовозы попадают в синхронизацию с Битрикс24.
		/// </summary>
		DateTime UndeliveredOrdersMinLastEditedTime { get; }

		/// <summary>
		/// Включена ли выгрузка сделок по отсрочке сети в Битрикс24
		/// </summary>
		bool ChainStoreDelayDealsSendEnabled { get; }

		/// <summary>
		/// Интервал работы воркера создания сделок по отсрочке сети в Битрикс24
		/// </summary>
		TimeSpan ChainStoreDelayDealsSendInterval { get; }

		/// <summary>
		/// Время начала интервала для создания сделок по отсрочке сети в Битрикс24
		/// </summary>
		TimeSpan ChainStoreDelayDealsSendTimeFrom { get; }

		/// <summary>
		/// Время окончания интервала для создания сделок по отсрочке сети в Битрикс24
		/// </summary>
		TimeSpan ChainStoreDelayDealsSendTimeTo { get; }

		/// <summary>
		/// За сколько дней до расчётной даты платежа заказ попадает в выгрузку сделок по отсрочке сети
		/// </summary>
		int ChainStoreDelayDealsDaysToPaymentDate { get; }

		/// <summary>
		/// Идентификатор воронки сделок по отсрочке сети в Битрикс24
		/// </summary>
		int ChainStoreDelayDealsCategoryId { get; }

		/// <summary>
		/// Идентификатор стадии, в которой создаются сделки по отсрочке сети в Битрикс24
		/// </summary>
		string ChainStoreDelayDealsStageId { get; }

		/// <summary>
		/// Идентификатор стадии сделки по отсрочке сети в Битрикс24,
		/// в которую переводится сделка при оплате заказа
		/// </summary>
		string ChainStoreDelayDealsClosedStageId { get; }

		/// <summary>
		/// Идентификаторы завершённых стадий сделок по отсрочке сети в Битрикс24
		/// </summary>
		string[] ChainStoreDelayDealsFinalStageIds { get; }

		/// <summary>
		/// Идентификатор начальной стадии сделки по плановому заказу в Битрикс24
		/// </summary>
		string PlannedOrdersNewStageId { get; }

		/// <summary>
		/// Идентификатор завершающей стадии сделки по плановому заказу в Битрикс24,
		/// в которую переводится сделка после создания клиентом заказа
		/// </summary>
		string PlannedOrdersCompletedStageId { get; }

		/// <summary>
		/// Идентификаторы завершённых стадий сделок по плановым заказам в Битрикс24.
		/// Сделки в этих стадиях не обновляются
		/// </summary>
		string[] PlannedOrdersFinalStageIds { get; }

		/// <summary>
		/// Дата и время, начиная с которых ищутся созданные клиентами заказы
		/// для обновления сделок по плановым заказам
		/// </summary>
		DateTime PlannedOrdersLastOrdersCheckDate { get; }

		/// <summary>
		/// Идентификаторы складов-получателей подразделения АХО, по перемещениям на которые создаются сделки в Битрикс24
		/// </summary>
		int[] AhoMovementRequestTargetWarehouseIds { get; }

		/// <summary>
		/// Идентификатор смарт-процесса, в котором создаются сделки по документам перемещения в Битрикс24
		/// </summary>
		int MovementDocumentDealsEntityTypeId { get; }

		/// <summary>
		/// Идентификатор воронки смарт-процесса для сделок по документам перемещения в Битрикс24
		/// </summary>
		int MovementDocumentDealsCategoryId { get; }

		/// <summary>
		/// Идентификатор стадии, в которой создаются сделки по документам перемещения в Битрикс24
		/// </summary>
		string MovementDocumentDealsStageId { get; }

		/// <summary>
		/// Интервал работы воркера создания сделок по документам перемещения в Битрикс24
		/// </summary>
		TimeSpan MovementDocumentDealsSendInterval { get; }

		/// <summary>
		/// Включено ли создание сделок по документам перемещения в Битрикс24
		/// </summary>
		bool MovementDocumentDealsSendEnabled { get; }

		/// <summary>
		/// Id пользователя Битрикс24 для создания сделок по документам перемещения
		/// </summary>
		string MovementDocumentDealsUser { get; }

		/// <summary>
		/// Токен доступа Битрикс24 для создания сделок по документам перемещения
		/// </summary>
		string MovementDocumentDealsToken { get; }

		/// <summary>
		/// Сохранение даты и времени, начиная с которых ищутся созданные клиентами заказы
		/// для обновления сделок по плановым заказам
		/// </summary>
		/// <param name="lastOrdersCheckDate">Дата и время последней проверки созданных заказов</param>
		void UpdatePlannedOrdersLastOrdersCheckDate(DateTime lastOrdersCheckDate);
	}
}
