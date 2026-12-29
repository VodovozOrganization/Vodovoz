using System.ComponentModel.DataAnnotations;

namespace Vodovoz.Core.Domain.Documents
{
	/// <summary>
	/// Статус отправки исходящего контейнера Диадока
	/// </summary>
	public enum DiadocOutgoingContainerStatus
	{
		[Display(Name = "Ожидает отправки")]
		Pending,

		[Display(Name = "Отправлен")]
		Sent,

		[Display(Name = "Отправка не удалась")]
		Failed,

		[Display(Name = "Ошибка отправки")]
		Error,

		[Display(Name = "Успешно завершён")]
		Succeeded,

		[Display(Name = "Завершён с замечанием")]
		Warning,

		[Display(Name = "Аннулирован")]
		Cancelled,

		[Display(Name = "Ожидает аннулирования")]
		WaitingForCancellation,

		[Display(Name = "Не принят")]
		NotAccepted
	}
}
