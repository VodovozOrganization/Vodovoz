using System;
using CustomerOrders.Contracts.V8.Sale.Templates;

namespace CustomerOrdersApi.Library.V8.Factories
{
	public class TemplateActionsGenerator : ITemplateActionsGenerator
	{
		public OrderTemplateActionsDto Generate(TemplateStatusDto status)
		{
			switch(status)
			{
				case TemplateStatusDto.AwaitingPaymentToken:
				case TemplateStatusDto.Archived:
					return new OrderTemplateActionsDto(false, false, false);
				case TemplateStatusDto.Paused:
					// возобновление с токен-проблемой блокируется на бэке (проверка валидатора),
					// но кнопка видна — клиент увидит причину отказа
					return new OrderTemplateActionsDto(false, true, true);
				case TemplateStatusDto.Active:
					// проблема с токеном действия не меняет
					return new OrderTemplateActionsDto(true, false, true);
				case TemplateStatusDto.RequiresAttention:
					return new OrderTemplateActionsDto(false, false, true);
				default:
					throw new ArgumentOutOfRangeException(
						nameof(status),
						status,
						"Пришло неизвестное значение статуса шаблона автозаказа. Невозможно создать TemplateActionsDto");
			}
		}
	}
}
