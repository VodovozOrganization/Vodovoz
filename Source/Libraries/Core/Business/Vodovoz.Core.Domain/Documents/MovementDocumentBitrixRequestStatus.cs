using System.ComponentModel.DataAnnotations;

namespace Vodovoz.Core.Domain.Documents
{
	/// <summary>
	/// Статус сделки в Битрикс24 по перемещению
	/// </summary>
	public enum MovementDocumentBitrixRequestStatus
	{
		/// <summary>
		/// Сделка не создана
		/// </summary>
		[Display(Name = "Сделка не создана")]
		DealNotCreated,

		/// <summary>
		/// Сделка создана
		/// </summary>
		[Display(Name = "Сделка создана")]
		DealCreated,

		/// <summary>
		/// Ошибка создания сделки
		/// </summary>
		[Display(Name = "Ошибка")]
		DealCreationFailed,

		/// <summary>
		/// Дубль, сделка по этому перемещению уже есть
		/// </summary>
		[Display(Name = "Дубль")]
		Duplicate
	}
}
