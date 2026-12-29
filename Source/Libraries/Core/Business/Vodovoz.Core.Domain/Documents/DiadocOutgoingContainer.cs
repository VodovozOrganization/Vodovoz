using System;
using QS.DomainModel.Entity;

namespace Vodovoz.Core.Domain.Documents
{
	/// <summary>
	/// Исходящий документ для отправки в Диадок
	/// </summary>
	public class DiadocOutgoingContainer : PropertyChangedBase, IDomainObject
	{
		/// <summary>
		/// Максимальное количество попыток отправки
		/// </summary>
		public const int MaxAttempts = 5;

		/// <summary>
		/// Идентификатор
		/// </summary>
		public virtual int Id { get; set; }

		/// <summary>
		/// Время создания
		/// </summary>
		public virtual DateTime CreationTime { get; set; }

		/// <summary>
		/// Идентификатор исходящего документа ЭДО на нашей стороне
		/// </summary>
		public virtual int EdoDocumentId { get; set; }

		/// <summary>
		/// Идентификатор задачи ЭДО
		/// </summary>
		public virtual int EdoTaskId { get; set; }

		/// <summary>
		/// Идентификатор ящика отправителя
		/// </summary>
		public virtual string FromBoxId { get; set; }

		/// <summary>
		/// Идентификатор ящика получателя
		/// </summary>
		public virtual string ToBoxId { get; set; }

		/// <summary>
		/// Тип документа
		/// </summary>
		public virtual string TypeNamedId { get; set; }

		/// <summary>
		/// Функция документа
		/// </summary>
		public virtual string Function { get; set; }

		/// <summary>
		/// Версия формата документа
		/// </summary>
		public virtual string Version { get; set; }

		/// <summary>
		/// Содержимое документа
		/// </summary>
		public virtual byte[] Content { get; set; }

		/// <summary>
		/// Подпись документа
		/// </summary>
		public virtual byte[] Signature { get; set; }

		/// <summary>
		/// Статус отправки
		/// </summary>
		public virtual DiadocOutgoingContainerStatus Status { get; set; } = DiadocOutgoingContainerStatus.Pending;

		/// <summary>
		/// Сообщение об ошибке
		/// </summary>
		public virtual string ErrorMessage { get; set; }

		/// <summary>
		/// Идентификатор отправленного сообщения
		/// </summary>
		public virtual string MessageId { get; set; }

		/// <summary>
		/// Идентификатор отправленной сущности
		/// </summary>
		public virtual string EntityId { get; set; }

		/// <summary>
		/// Количество попыток отправки
		/// </summary>
		public virtual int Attempts { get; set; }

		/// <summary>
		/// Время отправки
		/// </summary>
		public virtual DateTime? SendTime { get; set; }

		/// <summary>
		/// Время следующей попытки отправки
		/// </summary>
		public virtual DateTime? NextAttemptTime { get; set; }
	}
}
