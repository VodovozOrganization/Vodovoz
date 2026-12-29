using System.Collections.Generic;

namespace CustomerOrdersApi.Library.V8.Dto.Orders
{
	/// <summary>
	/// Причина оценки заказа
	/// </summary>
	public class OrderRatingReasonDto
	{
		/// <summary>
		/// Идентификатор причины оценки
		/// </summary>
		public int OrderRatingReasonId { get; set; }
		/// <summary>
		/// Наименование причины
		/// </summary>
		public string Name { get; set; }
		/// <summary>
		/// Признак архивной причины
		/// </summary>
		public bool IsArchive { get; set; }
		/// <summary>
		/// Доступные оценки, для которых используется причина
		/// </summary>
		public IEnumerable<int> Ratings { get; set; }
	}
}
