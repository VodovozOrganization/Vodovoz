using System;
using QS.DomainModel.Entity;

namespace Vodovoz.Core.Domain.Documents
{
	/// <summary>
	/// Отметки времени последних обработанных событий Диадока
	/// </summary>
	public class DiadocEdoDocflowLastProcessTime : IDomainObject
	{
		/// <summary>
		/// Идентификатор
		/// </summary>
		public virtual int Id { get; set; }

		/// <summary>
		/// Идентификатор организации
		/// </summary>
		public virtual int OrganizationId { get; set; }

		/// <summary>
		/// Идентификатор ЭДО-аккаунта (ящика) в Диадоке
		/// </summary>
		public virtual string EdoAccountId { get; set; }

		/// <summary>
		/// Время последнего обработанного события документооборота
		/// </summary>
		public virtual DateTime? LastProcessedEventTime { get; set; }

		/// <summary>
		/// Ключ последнего обработанного события документооборота
		/// </summary>
		public virtual string LastProcessedEventIndexKey { get; set; }

		/// <summary>
		/// Время последнего обработанного события по контрагентам
		/// </summary>
		public virtual DateTime? LastProcessedCounteragentEventTime { get; set; }

		/// <summary>
		/// Ключ последнего обработанного события по контрагентам
		/// </summary>
		public virtual string LastProcessedCounteragentEventIndexKey { get; set; }
	}
}
