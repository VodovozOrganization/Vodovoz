using QS.DomainModel.Entity;
using QS.DomainModel.UoW;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Vodovoz.Core.Data.Repositories;
using Vodovoz.Core.Domain.Documents;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Core.Domain.Results;
using Vodovoz.Domain.Orders;
using Vodovoz.Domain.Orders.Documents;
using VodovozBusiness.Nodes;

namespace EdoService.Library
{
	public interface IEdoService
	{
		/// <summary>
		/// Аннулирует старые офферы ЭДО для заказа
		/// </summary>
		/// <param name="unitOfWork"></param>
		/// <param name="order"></param>
		void CancelOldEdoOffers(IUnitOfWork unitOfWork, Order order);

		/// <summary>
		/// Устанавливает флаг необходимости повторной отправки документа ЭДО для заказа
		/// </summary>
		/// <typeparam name="T"></typeparam>
		/// <param name="entity"></param>
		/// <param name="type"></param>
		void SetNeedToResendEdoDocumentForOrder<T>(T entity, DocumentContainerType type) where T : IDomainObject;

		/// <summary>
		/// Переотправка документа заказа по ЭДО
		/// </summary>
		/// <param name="order"></param>
		/// <param name="type"></param>
		/// <returns>Результат постановки документа на переотправку</returns>
		Result ResendEdoOrderDocumentForOrder(Order order, OrderDocumentType type);

		/// <summary>
		/// Переотправка документа по ЭДО
		/// </summary>
		/// <param name="order"></param>
		/// <returns></returns>
		Result ResendEdoDocumentForOrder(OrderEntity order);

		/// <summary>
		/// Проверяет возможность отправки документов ЭДО для контейнеров
		/// </summary>
		/// <param name="edoContainers">Список контейнеров ЭДО</param>
		/// <returns>Результат проверки</returns>
		Result ValidateEdoContainers(IList<EdoContainer> edoContainers);

		/// <summary>
		/// Проверяет возможность отправки документа ЭДО заказа
		/// </summary>
		/// <param name="uow"></param>
		/// <param name="orderDocument"></param>
		/// <returns>Результат проверки</returns>
		Result ValidateEdoOrderDocument(IUnitOfWork uow, OrderEdoDocument orderDocument);

		/// <summary>
		/// Проверяет возможность отправки документа ЭДО заказа определенного типа
		/// </summary>
		/// <param name="order">Заказ</param>
		/// <param name="type">Тип документа</param>
		/// <returns>Результат проверки</returns>
		Result ValidateOrderForDocument(OrderEntity order, DocumentContainerType type);

		/// <summary>
		/// Проверяет возможность отправки документа ЭДО заказа определенного типа
		/// </summary>
		/// <param name="order">Заказ</param>
		/// <param name="type">Тип документа</param>
		/// <returns>Результат проверки</returns>
		Result ValidateOrderForDocumentType(OrderEntity order, EdoDocumentType type);

		/// <summary>
		/// Проверяет возможность отправки документа ЭДО заказа по статусу документооборота
		/// </summary>
		/// <param name="status">Статус документооборота</param>
		/// <returns>Результат проверки</returns>
		Result ValidateOrderForOrderDocument(EdoDocFlowStatus status);

		/// <summary>
		/// Проверка исходящего документа ЭДО
		/// </summary>
		/// <param name="uow"></param>
		/// <param name="dockflowData"></param>
		/// <returns></returns>
		Result ValidateOutgoingDocument(IUnitOfWork uow, EdoDockflowData dockflowData);
		
		/// <summary>
		/// Публикует ивент в rabbit о создании ЭДО задачи
		/// </summary>
		/// <param name="edoTask"></param>
		/// <returns></returns>
		Result SendDocumentTaskCreatedEvent(EdoTask edoTask);

		/// <summary>
		/// Запускает переобработку задачи на отправку чека, 
		/// которая попала в проблему в статусе New
		/// </summary>
		/// <param name="receiptEdoTaskId">Идентификатор задачи чека</param>
		/// <returns>Результат переобработки</returns>
		Result RehandleNewReceiptDocumentWithProblem(int receiptEdoTaskId);

		/// <summary>
		/// Можно ли переотправить документ
		/// </summary>
		/// <param name="status">Статус документа</param>
		/// <returns>Да - если можно переотправить, Нет - если нельзя</returns>
		bool CanResendEdoDocument(EdoDocumentStatus? status);

		/// <summary>
		/// Создает заявку на отправку счета заказа по ЭДО, если её еще нет
		/// </summary>
		/// <param name="order">Заказ</param>
		/// <param name="type">Тип счета</param>
		/// <returns>Результат создания заявки</returns>
		Result<string> CreateBillEdoRequest(Order order, OrderDocumentType type);

		/// <summary>
		/// Создает заявку на отправку счета в переданной единице работы
		/// Используется при сохранении заказа, чтобы заявка сохранилась вместе с заказом
		/// </summary>
		/// <param name="uow">Единица работы</param>
		/// <param name="order">Заказ</param>
		/// <param name="type">Тип счета</param>
		/// <returns>Результат создания заявки</returns>
		Result<string> CreateBillEdoRequest(IUnitOfWork uow, Order order, OrderDocumentType type);

		/// <summary>
		/// Проверяет доступность повторной отправки счета
		/// </summary>
		/// <param name="taskId">Идентификатор задачи счета</param>
		/// <returns>Доступна ли повторная отправка счета</returns>
		bool CanResendBillEdoDocument(int taskId);

		/// <summary>
		/// Проверяет доступность переотправки счета по заявке без созданной задачи
		/// </summary>
		/// <param name="requestId">Идентификатор заявки</param>
		/// <returns>Доступна ли переотправка</returns>
		bool CanResendBillEdoRequest(int requestId);

		/// <summary>
		/// Проталкивает заявку счета без задачи или переотправляет счет по задаче
		/// </summary>
		/// <param name="requestId">Идентификатор заявки</param>
		/// <returns>Результат переотправки</returns>
		Result<string> ResendBillEdoRequest(int requestId);

		/// <summary>
		/// Переотправка документа по ЭДО по идентификатору задачи
		/// </summary>
		/// <param name="taskId">Идентификатор задачи</param>
		/// <returns>Результат переотправки документа</returns>
		Result<string> ResendEdoDocumentForOrder(int taskId);

		/// <summary>
		/// Переотправляет УПД с аннулированием текущего документооборота
		/// </summary>
		/// <param name="taskId">Идентификатор задачи документа.</param>
		/// <returns>Результат запуска переотправки.</returns>
		Result<string> ResendEdoDocumentWithCancellation(int taskId);

		/// <summary>
		/// Повторно запускает существующую новую задачу ЭДО
		/// </summary>
		/// <param name="taskId">Идентификатор задачи ЭДО</param>
		/// <returns>Результат повторного запуска задачи</returns>
		Result<string> ResendNewEdoTask(int taskId);

		/// <summary>
		/// Повторно запускает новую задачу счета или ставит счет заказа на повторную отправку через новое ЭДО
		/// </summary>
		/// <param name="taskId">Идентификатор задачи счета</param>
		/// <returns>Результат запуска повторной отправки</returns>
		Result<string> ResendBillEdoDocument(int taskId);

		/// <summary>
		/// Помечает заявку задачи как разрешённую к отправке в закрытом бухгалтерском периоде
		/// </summary>
		/// <param name="taskId">Идентификатор задачи ЭДО</param>
		void AllowResendInClosedAccountingPeriod(int taskId);

		/// <summary>
		/// Переотправляет документ ЭДО с исходными кодами маркировки
		/// </summary>
		/// <param name="taskId">Идентификатор задачи</param>
		/// <returns>Результат переотправки документа</returns>
		Result<string> ResendEdoDocumentWithOriginalCodes(int taskId);

		/// <summary>
		/// Переотправка чека по ЭДО по идентификатору задачи
		/// </summary>
		/// <param name="receiptEdoTaskId">Идентификатор задачи чека</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Результат переотправки чека</returns>
		Task<Result> ResendReceiptDocument(
			int receiptEdoTaskId,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Переотправка документа по ЭДО по идентификатору задачи
		/// </summary>
		/// <param name="orderEdoTaskId">Идентификатор задачи документа</param>
		/// <returns>Результат переотправки документа</returns>
		Result<string> TryResendUpdDocument(int orderEdoTaskId);

		/// <summary>
		/// Переотправка чека по ЭДО по идентификатору задачи
		/// </summary>
		/// <param name="orderEdoTaskId">Идентификатор задачи чека</param>
		/// <returns>Результат переотправки чека</returns>
		Result<string> TryResendReceiptDocument(int orderEdoTaskId);

		/// <summary>
		/// Проверяет наличие отмененного документооборота по задаче ЭДО
		/// </summary>
		/// <param name="edoTaskId">Идентификатор задачи ЭДО</param>
		/// <returns>True - если отмененный документооборот есть, False - если нет</returns>
		bool HasCancelledDocflow(int edoTaskId);

		/// <summary>
		/// Отменяет документооборот по задаче ЭДО
		/// </summary>
		/// <param name="edoTaskId">Идентификатор задачи ЭДО</param>
		/// <returns>Результат отмены документооборота с сообщением</returns>
		Result<string> CancelDocflow(int edoTaskId);

		/// <summary>
		/// Проверяет наличие документооборота по задаче ЭДО
		/// </summary>
		/// <param name="edoTaskId">Идентификатор задачи ЭДО</param>
		/// <returns>True - если документооборот есть, False - если нет</returns>
		bool HasDocflow(int edoTaskId);
		Result RehandleNewUpdDocumentWithProblem(int updEdoTaskId);

		/// <summary>
		/// Обновить статус документооборота Такском по ЭДО задаче
		/// </summary>
		/// <param name="taskId">Идентификатор задачи ЭДО</param>
		/// <param name="docflowId">Идентификатор документооборота</param>
		/// <returns>Результат обновления статуса</returns>
		Result<string> UpdateDocflowStatus(int taskId, Guid? docflowId);

		/// <summary>
		/// Обновляет статус документооборота из Taxcom по ID документооборота
		/// </summary>
		/// <param name="uow">IUnitOfWork</param>
		/// <param name="docflowId">ID документооборота в Taxcom</param>
		/// <param name="organizationId">ID организации, отправившей документ</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Результат с информацией о статусе</returns>
		Task<Result<string>> UpdateDocflowStatusAsync(
			IUnitOfWork uow,
			Guid? docflowId,
			int organizationId,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Проверяет возможность переотправки документа через событие OrderDocumentSendEvent
		/// </summary>
		/// <param name="taskId">Идентификатор задачи</param>
		/// <returns>True - если возможность есть, False - если нет</returns>
		bool CanResendViaEdoRequestCreatedEvent(int taskId);

		/// <summary>
		/// Переотправляет документ через событие OrderDocumentSendEvent
		/// </summary>
		/// <param name="taskId">Идентификатор задачи</param>
		/// <returns>Рещультат отправки</returns>
		Task<Result<string>> TryResendViaOrderDocumentSendEventAsync(int taskId);

		/// <summary>
		/// Переотправляет документ у которого есть расхождение по ЭДО
		/// </summary>
		Result ResendDocumentWithDiscrepancy(IUnitOfWork uow, EdoDiscrepancyNode edoDiscrepancyNode);

		/// <summary>
		/// Отменяет заказ у которого документооборот с расхождением
		/// </summary>
		Result CancelOrderWithEdoDiscrepancy(IUnitOfWork uow, EdoDiscrepancyNode edoDiscrepancyNode, Order order);
	}
}
