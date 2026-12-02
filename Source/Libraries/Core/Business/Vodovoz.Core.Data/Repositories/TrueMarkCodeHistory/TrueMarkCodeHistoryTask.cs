using System;
using Vodovoz.Core.Domain.Edo;

namespace Vodovoz.Core.Data.Repositories
{
	/// <summary>
	/// Задача ЭДО, связанная с кодом маркировки
	/// </summary>
	public sealed class TrueMarkCodeHistoryTask
	{
		/// <summary>
		/// Идентификатор
		/// </summary>
		public int Id { get; set; }

		/// <summary>
		/// Тип задачи
		/// </summary>
		public EdoTaskType Type { get; set; }

		/// <summary>
		/// Статус задачи
		/// </summary>
		public EdoTaskStatus Status { get; set; }

		/// <summary>
		/// Время создания
		/// </summary>
		public DateTime CreationTime { get; set; }

		/// <summary>
		/// Время начала
		/// </summary>
		public DateTime? StartTime { get; set; }

		/// <summary>
		/// Время завершения
		/// </summary>
		public DateTime? EndTime { get; set; }

		/// <summary>
		/// Идентификатор заказа
		/// </summary>
		public int? OrderId { get; set; }
	}
}
