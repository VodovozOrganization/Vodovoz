namespace CustomerOrdersApi.Library.V8.Dto.Orders.Promotions.Discounts
{
	/// <summary>
	/// Скидка по причине
	/// </summary>
	public class DiscountDto
	{
		private DiscountDto(int id, bool isDiscountInMoney, decimal discount)
		{
			DiscountReasonId = id;
			IsDiscountInMoney = isDiscountInMoney;
			Discount = discount;
		}
		
		/// <summary>
		/// Скидка в деньгах
		/// </summary>
		public bool IsDiscountInMoney { get; }
		/// <summary>
		/// Скидка
		/// </summary>
		public decimal Discount { get; }
		/// <summary>
		/// Id скидки/промокода
		/// </summary>
		public int DiscountReasonId { get; }

		/// <summary>
		/// Создаёт скидку по причине
		/// </summary>
		/// <param name="id">Идентификатор причины скидки</param>
		/// <param name="isDiscountInMoney">Скидка задана в деньгах</param>
		/// <param name="discount">Значение скидки</param>
		public static DiscountDto Create(int id, bool isDiscountInMoney, decimal discount) =>
			new DiscountDto(id, isDiscountInMoney, discount);
	}
}
