namespace CustomerOrdersApi.Library.V8.Dto.Orders
{
	/// <summary>
	/// Информация о позиции заказа
	/// </summary>
	public class OrderItemDto
	{
		private OrderItemDto(
			int nomenclatureId,
			decimal count,
			decimal price,
			bool isDiscountInMoney,
			decimal discount,
			bool giftItem
			)
		{
			NomenclatureId = nomenclatureId;
			Count = count;
			Price = price;
			IsDiscountInMoney = isDiscountInMoney;
			Discount = discount;
			GiftItem = giftItem;
		}

		/// <summary>
		/// Id номенклатуры
		/// </summary>
		public int NomenclatureId { get; }

		/// <summary>
		/// Количество
		/// </summary>
		public decimal Count { get; }

		/// <summary>
		/// Цена
		/// </summary>
		public decimal Price { get; }

		/// <summary>
		/// Скидка в деньгах?
		/// </summary>
		public bool IsDiscountInMoney { get; }

		/// <summary>
		/// Скидка
		/// </summary>
		public decimal Discount { get; }

		/// <summary>
		/// Подарок
		/// </summary>
		public bool GiftItem { get; set; }

		/// <summary>
		/// Создаёт информацию о позиции заказа
		/// </summary>
		/// <param name="nomenclatureId">Идентификатор номенклатуры</param>
		/// <param name="count">Количество</param>
		/// <param name="price">Цена</param>
		/// <param name="isDiscountInMoney">Скидка задана в деньгах</param>
		/// <param name="discount">Скидка</param>
		/// <param name="giftItem">Признак подарка</param>
		public static OrderItemDto Create(
			int nomenclatureId,
			decimal count,
			decimal price,
			bool isDiscountInMoney,
			decimal discount,
			bool giftItem) =>
			new OrderItemDto(nomenclatureId, count, price, isDiscountInMoney, discount, giftItem);
	}
}
