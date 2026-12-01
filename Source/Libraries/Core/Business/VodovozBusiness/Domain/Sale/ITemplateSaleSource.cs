using System.Collections.Generic;
using QS.DomainModel.Entity;

namespace VodovozBusiness.Domain.Sale
{
	public interface ITemplateSaleSource : ISaleSource
	{
		/// <summary>
		/// Промонаборы
		/// </summary>
		IEnumerable<OnlineOrderTemplatePromoSet> PromoSets { get; }

		/// <summary>
		/// Пакеты бесплатной аренды
		/// </summary>
		IEnumerable<OnlineOrderTemplateFreeRentPackage> FreeRentPackages { get; }
	}
}
