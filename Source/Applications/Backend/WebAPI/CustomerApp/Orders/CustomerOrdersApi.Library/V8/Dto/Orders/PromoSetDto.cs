namespace CustomerOrdersApi.Library.V8.Dto.Orders
{
	/// <summary>
	/// Информация о промонаборе
	/// </summary>
	public class PromoSetDto
	{
		/// <summary>
		/// Id промонабора в Erp
		/// </summary>
		public int PromoSetId { get; set; }
		
		/// <summary>
		/// Количество промонаборов
		/// </summary>
		public int Count { get; set; }
		
		/// <summary>
		/// Цена промика
		/// </summary>
		public decimal Price { get; set; }

		/// <summary>
		/// Создаёт информацию о промонаборе
		/// </summary>
		/// <param name="promoSetId">Идентификатор промонабора</param>
		/// <param name="count">Количество промонаборов</param>
		/// <param name="price">Цена промонабора</param>
		public static PromoSetDto Create(
			int promoSetId,
			int count,
			decimal price)
		{
			return new PromoSetDto
			{
				PromoSetId = promoSetId,
				Count = count,
				Price = price
			};
		}
	}
}
