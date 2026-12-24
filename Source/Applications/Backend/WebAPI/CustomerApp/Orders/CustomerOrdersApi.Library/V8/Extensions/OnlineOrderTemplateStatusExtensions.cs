using System;
using CustomerOrders.Contracts.V8.Sale.Templates;
using Vodovoz.Core.Domain.Sale;

namespace CustomerOrdersApi.Library.V8.Extensions
{
	public static class OnlineOrderTemplateStatusExtensions
	{
		public static TemplateStatusDto ToApiTemplateStatus(this OnlineOrderTemplateStatus source)
		{
			switch(source)
			{
				case OnlineOrderTemplateStatus.AwaitingPaymentToken:
					return TemplateStatusDto.AwaitingPaymentToken;
				case OnlineOrderTemplateStatus.Active:
					return TemplateStatusDto.Active;
				case OnlineOrderTemplateStatus.Paused:
					return TemplateStatusDto.Paused;
				case OnlineOrderTemplateStatus.RequiresAttention:
					return TemplateStatusDto.RequiresAttention;
				case OnlineOrderTemplateStatus.Archived:
					return TemplateStatusDto.Archived;
				default:
					throw new IndexOutOfRangeException(
						$"Неизвестный статус шаблона автозаказа {source.ToString()}. Проверьте настройку расширения ${nameof(ToApiTemplateStatus)}");
			}
		}
		
		public static OnlineOrderTemplateStatus ToTemplateStatus(this TemplateStatusDto source)
		{
			switch(source)
			{
				case TemplateStatusDto.AwaitingPaymentToken:
					return OnlineOrderTemplateStatus.AwaitingPaymentToken;
				case TemplateStatusDto.Active:
					return OnlineOrderTemplateStatus.Active;
				case TemplateStatusDto.Paused:
					return OnlineOrderTemplateStatus.Paused;
				case TemplateStatusDto.RequiresAttention:
					return OnlineOrderTemplateStatus.RequiresAttention;
				case TemplateStatusDto.Archived:
					return OnlineOrderTemplateStatus.Archived;
				default:
					throw new IndexOutOfRangeException(
						$"Неизвестный статус шаблона автозаказа {source.ToString()}. Проверьте настройку расширения ${nameof(ToTemplateStatus)}");
			}
		}
	}
}