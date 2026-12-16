using Vodovoz.Core.Domain.Results;

namespace Vodovoz.Errors.Orders
{
	public static partial class OnlineOrderErrors
	{
		public class PaymentByToken
		{
			public static Error IsEmptyPaymentByToken =>
				new Error(
					typeof(OnlineOrderErrors),
					nameof(IsEmptyPaymentByToken),
					"Данные платежа по токену не заполнены");
			
			public static Error IsEmptyToken =>
				new Error(
					typeof(OnlineOrderErrors),
					nameof(IsEmptyToken),
					"Токен платежа по токену не заполнен");
			
			public static Error IsEmptyAccountId =>
				new Error(
					typeof(OnlineOrderErrors),
					nameof(IsEmptyAccountId),
					"Id аккаунта платежа по токену не заполнен");

			public static Error AccountIdMismatch =>
				new Error(
					typeof(OnlineOrderErrors),
					nameof(AccountIdMismatch),
					"Id аккаунта платежа по токену не совпадает с контрагентом автозаказа");
		}
	}
}
