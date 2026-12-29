using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Sale;
using VodovozBusiness.Domain.Sale;
using VodovozBusiness.Nodes;

namespace VodovozBusiness.Services.Sale
{
	public interface IOnlineOrderTemplatePriceUpdater
	{
		/// <summary>
		/// Обновление цен шаблона автозаказа на текущие при создании из него онлайн заказа:
		/// позиции продажи, промонаборы, пакеты аренды и строка платной доставки.
		/// Возвращает итоговую сумму шаблона и позиции с их суммами (для фабрики заказов)
		/// </summary>
		Task<(decimal TemplateSum, IEnumerable<(decimal Sum, OnlineOrderTemplateSaleItem SaleItem)> SaleItemsWithSum)> UpdateTemplatePricesAsync(
			IUnitOfWork uow,
			OnlineOrderTemplate template,
			OnlineOrdersTemplatesData templatesWithItems,
			CancellationToken cancellationToken);

		/// <summary>
		/// Обновление цен шаблона автозаказа на текущие перед списанием по автозаказу:
		/// позиции продажи, промонаборы, пакеты аренды и строка платной доставки
		/// </summary>
		Task UpdateTemplatePricesAsync(
			IUnitOfWork uow,
			OnlineOrderTemplate template,
			CancellationToken cancellationToken);
	}
}
