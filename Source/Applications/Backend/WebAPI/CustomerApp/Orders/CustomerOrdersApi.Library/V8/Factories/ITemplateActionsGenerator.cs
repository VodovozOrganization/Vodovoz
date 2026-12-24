using CustomerOrders.Contracts.V8.Sale.Templates;

namespace CustomerOrdersApi.Library.V8.Factories
{
	public interface ITemplateActionsGenerator
	{
		/// <summary>
		/// Генерация доступных действий по статусу шаблона и наличию проблемы с токеном
		/// </summary>
		OrderTemplateActionsDto Generate(TemplateStatusDto status);
	}
}
