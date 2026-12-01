using Vodovoz.Core.Domain.Interfaces;
using VodovozBusiness.Domain.Orders;

namespace VodovozBusiness.Nodes
{
	public abstract class OnlineOrderTemplateItemNode
	{
		/// <summary>
		/// Рассчитанная цена
		/// </summary>
		public decimal CalculatedPrice { get; set; }
		
		/// <summary>
		/// Количество
		/// </summary>
		public decimal Count { get; set; }
		
		/// <summary>
		/// Сумма по рассчитанным параметрам
		/// </summary>
		public decimal CalculatedSum => CalculatedPrice * Count;
		
		/// <summary>
		/// Можно менять цену
		/// </summary>
		public bool CanEditPrice { get; set; }
		
		/// <summary>
		/// Сохраненная скидка
		/// </summary>
		public IDiscountValue SavedDiscountValue { get; set; } = new DiscountValue();
		
		/// <summary>
		/// Получение сохраненного значения скидки
		/// </summary>
		public decimal GetSavedDiscount
		{
			get
			{
				if(SavedDiscountValue == null)
				{
					return 0m;
				}

				return SavedDiscountValue.IsDiscountMoney
					? SavedDiscountValue.DiscountMoney
					: SavedDiscountValue.Discount;
			}
		}
		
		/// <summary>
		/// Рассчитанная скидка
		/// </summary>
		public IDiscountValue CalculatedDiscountValue { get; set; } = new DiscountValue();
		
		/// <summary>
		/// Получение сохраненного значения скидки
		/// </summary>
		public decimal GetCalculatedDiscount
		{
			get
			{
				if(CalculatedDiscountValue == null)
				{
					return 0m;
				}

				return CalculatedDiscountValue.IsDiscountMoney
					? CalculatedDiscountValue.DiscountMoney
					: CalculatedDiscountValue.Discount;
			}
		}
		
		/// <summary>
		/// Основания скидок
		/// </summary>
		public string DiscountReasonsNames { get; set; }
	}
}
