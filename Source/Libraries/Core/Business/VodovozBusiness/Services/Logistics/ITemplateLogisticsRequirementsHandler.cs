using Vodovoz.Core.Domain.Logistics;
using Vodovoz.Core.Domain.Sale;
using Vodovoz.Domain.Logistic;

namespace VodovozBusiness.Services.Logistics
{
	public interface ITemplateLogisticsRequirementsHandler
	{
		/// <summary>
		/// Добавление логистических требований
		/// </summary>
		/// <param name="template">Шаблон автозаказа</param>
		/// <param name="source">Данные для получения нужных логистических требований</param>
		void AddLogisticsRequirements(OnlineOrderTemplate template, ILogisticsRequirementsSource source);

		/// <summary>
		/// Получение логистических требований для шаблона автозаказа
		/// </summary>
		/// <param name="source">Шаблон автозаказа</param>
		LogisticsRequirements GetLogisticsRequirements(ILogisticsRequirementsSource source);
	}
}
