using System.Collections.Generic;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Clients;
using VodovozBusiness.Domain.Sale;

namespace VodovozBusiness.Services.Sale
{
	public interface IOnlineOrderTemplatePromoSetsDiscrepancyHandler
	{
		/// <summary>
		/// Анализ расхождений в промонаборах шаблона автозаказа
		/// </summary>
		/// <param name="uow">unit of work</param>
		/// <param name="source">Источник шаблона</param>
		/// <param name="promoSets">Промонаборы</param>
		/// <param name="hasPermissionsForAlternativePrice">Права на альтернативную цену</param>
		void Analyze(
			IUnitOfWork uow,
			Source source,
			IEnumerable<OnlineOrderTemplatePromoSet> promoSets,
			bool hasPermissionsForAlternativePrice = false
		);
		
		/// <summary>
		/// Анализ расхождений в промонаборе шаблона автозаказа
		/// </summary>
		/// <param name="uow">unit of work</param>
		/// <param name="source">Источник шаблона</param>
		/// <param name="promoSet">Промонабор</param>
		/// <param name="hasPermissionsForAlternativePrice">Права на альтернативную цену</param>
		void Analyze(
			IUnitOfWork uow,
			Source source,
			OnlineOrderTemplatePromoSet promoSet,
			bool hasPermissionsForAlternativePrice = false
		);
	}
}
