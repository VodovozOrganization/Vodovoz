using System.ComponentModel.DataAnnotations;

namespace Vodovoz.Core.Domain.Documents
{
	/// <summary>
	/// Статусы ЭДО
	/// </summary>
	public enum EdoDocFlowStatus
	{
		/// <summary>
		/// Неизвестно
		/// </summary>
		[Display(Name = "Неизвестно")]
		Unknown,
		/// <summary>
		/// В процессе
		/// </summary>
		[Display(Name = "В процессе")]
		InProgress,
		/// <summary>
		/// Получено оператором
		/// </summary>
		[Display(Name = "Получено оператором")]
		Sent,
		/// <summary>
		/// Успешно завершен
		/// </summary>
		[Display(Name = "Успешно завершен")]
		Succeed,
		/// <summary>
		/// Завершен с уточнением
		/// </summary>
		[Display(Name = "Завершен с уточнением")]
		Warning,
		/// <summary>
		/// Ошибка
		/// </summary>
		[Display(Name = "Ошибка")]
		Error,
		/// <summary>
		/// Не начат
		/// </summary>
		[Display(Name = "Не начат")]
		NotStarted,
		/// <summary>
		/// Завершен с расхождением
		/// </summary>
		[Display(Name = "Завершен с расхождением")]
		CompletedWithDivergences,
		/// <summary>
		/// Не принят
		/// </summary>
		[Display(Name = "Не принят")]
		NotAccepted,
		/// <summary>
		/// Ожидает аннулирования
		/// </summary>
		[Display(Name = "Ожидает аннулирования")]
		WaitingForCancellation,
		/// <summary>
		/// Аннулирован
		/// </summary>
		[Display(Name = "Аннулирован")]
		Cancelled,
		/// <summary>
		/// Подготовка к отправке
		/// </summary>
		[Display(Name = "Подготовка к отправке")]
		PreparingToSend,
		/// <summary>
		/// Запрошено уточнение
		/// </summary>
		[Display(Name = "Запрошено уточнение")]
		AmendmentRequested,
		/// <summary>
		/// Ожидает подписания
		/// </summary>
		[Display(Name = "Ожидает подписания")]
		WaitingForSignature
	}
}
