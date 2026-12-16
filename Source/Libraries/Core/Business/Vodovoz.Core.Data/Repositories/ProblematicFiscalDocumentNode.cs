using System;
using Vodovoz.Core.Domain.Edo;

namespace Vodovoz.Core.Data.Repositories
{
	/// <summary>
	/// Проекция проблемного фискального документа для сводного уведомления.
	/// </summary>
	public class ProblematicFiscalDocumentNode
	{
		/// <summary>
		/// Идентификатор фискального документа
		/// </summary>
		public int DocumentId { get; set; }

		/// <summary>
		/// Номер документа (например, vod_12345)
		/// </summary>
		public string DocumentNumber { get; set; }

		/// <summary>
		/// Статус фискального документа
		/// </summary>
		public FiscalDocumentStatus Status { get; set; }

		/// <summary>
		/// Время создания записи
		/// </summary>
		public DateTime CreationTime { get; set; }

		/// <summary>
		/// Время последней смены статуса
		/// </summary>
		public DateTime? StatusChangeTime { get; set; }

		/// <summary>
		/// Описание ошибки из кассы или отправки
		/// </summary>
		public string FailureMessage { get; set; }

		/// <summary>
		/// Идентификатор задачи ЭДО на чек
		/// </summary>
		public int EdoTaskId { get; set; }

		/// <summary>
		/// Идентификатор кассы
		/// </summary>
		public int? CashboxId { get; set; }

		/// <summary>
		/// Идентификатор заказа
		/// </summary>
		public int? OrderId { get; set; }
	}
}
