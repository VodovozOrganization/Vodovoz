using QS.DomainModel.UoW;
using Vodovoz.Core.Application.Sale;

namespace Vodovoz.Core.Application.Orders.Delivery
{
	/// <summary>
	/// Данные для расчета стоимости доставки в шаблоне автозаказа
	/// </summary>
	public class OnlineOrderTemplateDeliveryPriceContext
	{
		/// <summary>
		/// Unit of work
		/// </summary>
		public IUnitOfWork UnitOfWork { get; private set; }

		/// <summary>
		/// Данные шаблона
		/// </summary>
		public OnlineOrderTemplateSaleSource TemplateSaleSource { get; private set; }

		public static OnlineOrderTemplateDeliveryPriceContext Create(
			IUnitOfWork unitOfWork,
			OnlineOrderTemplateSaleSource templateSaleSource
		) =>
			new OnlineOrderTemplateDeliveryPriceContext
			{
				UnitOfWork = unitOfWork,
				TemplateSaleSource = templateSaleSource
			};
	}
}
