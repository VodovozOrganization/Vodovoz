using System.Threading;
using System.Threading.Tasks;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Payments.PaymentsByToken;
using Vodovoz.Core.Domain.Results;
using Vodovoz.Domain.Orders;

namespace VodovozBusiness.Services.Payments.PaymentsByToken
{
	/// <summary>
	/// Привязка сохранённого токена к шаблону автозаказа
	/// </summary>
	public interface IPaymentByTokenBindingService
	{
		/// <summary>
		/// Привязать (обновить) платеж по токену шаблона по данным из change request.
		/// Провал привязки не отменяет обработку заказа - результат возвращается для логирования.
		/// </summary>
		Task<Result> TryBindAsync(
			IUnitOfWork uow,
			OnlineOrder onlineOrder,
			TemplatePaymentByTokenData paymentByTokenData,
			CancellationToken cancellationToken);
	}
}
