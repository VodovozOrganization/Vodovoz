using System.ComponentModel.DataAnnotations;

namespace Vodovoz.Core.Domain.Documents
{
	/// <summary>
	/// Статус заявки в Битрикс24 по перемещению
	/// </summary>
	public enum MovementDocumentBitrixRequestStatus
	{
		/// <summary>
		/// Заявка не создана
		/// </summary>
		[Display(Name = "Заявка не создана")]
		DealNotCreated,

		/// <summary>
		/// Заявка создана
		/// </summary>
		[Display(Name = "Заявка создана")]
		DealCreated,

		/// <summary>
		/// Ошибка создания заявки
		/// </summary>
		[Display(Name = "Ошибка")]
		DealCreationFailed
	}
}
