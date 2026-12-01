using System.ComponentModel.DataAnnotations;

namespace Vodovoz.Core.Domain.Sale
{
	/// <summary>
	/// Тип периодичности доставок автозаказов
	/// </summary>
	public enum TemplateDeliveryScheduleType
	{
		/// <summary>
		/// Недельная
		/// </summary>
		[Display(Name = "По дням недели")]
		Weekly,
		
		/// <summary>
		/// Месячная
		/// </summary>
		[Display(Name = "В определенные числа месяца")]
		Monthly
	}
}
