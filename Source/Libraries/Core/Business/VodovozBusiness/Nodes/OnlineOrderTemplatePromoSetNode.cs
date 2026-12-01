using System.Collections.Generic;
using Vodovoz.Core.Domain.Interfaces;
using Vodovoz.Domain.Orders;
using VodovozBusiness.Domain.Orders;

namespace VodovozBusiness.Nodes
{
	public class OnlineOrderTemplatePromoSetNode : OnlineOrderTemplateItemNode
	{
		/// <summary>
		/// Идентификатор
		/// </summary>
		public int Id { get; set; }
		
		/// <summary>
		/// Промонабор
		/// </summary>
		public PromotionalSet PromotionalSet { get; set; }
		
		/// <summary>
		/// Сохраненная цена
		/// </summary>
		public decimal SavedPrice { get; set; }
		
		/// <summary>
		/// Основания скидок
		/// </summary>
		public IEnumerable<DiscountReasonBase> DiscountReasons { get; set; }
		
		/// <summary>
		/// Персональная скидка
		/// </summary>
		public PersonalDiscount PersonalDiscount { get; set; }
		
		/// <summary>
		/// Статус
		/// </summary>
		public string Status { get; set; }
	}
}
