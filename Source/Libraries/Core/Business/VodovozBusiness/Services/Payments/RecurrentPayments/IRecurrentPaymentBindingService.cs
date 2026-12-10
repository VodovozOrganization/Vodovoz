using System.Threading;
using System.Threading.Tasks;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Payments;
using Vodovoz.Core.Domain.Results;
using Vodovoz.Domain.Orders;

namespace VodovozBusiness.Services.Payments.RecurrentPayments
{
	/// <summary>
	/// Привязка токена рекуррентного платежа к шаблону автозаказа
	/// </summary>
	public interface IRecurrentPaymentBindingService
	{
		/// <summary>
		/// Привязать (обновить) рекуррентный платеж шаблона по данным из change request.
		/// Провал привязки не отменяет обработку заказа - результат возвращается для логирования.
		/// </summary>
		Task<Result> TryBindAsync(
			IUnitOfWork uow,
			OnlineOrder onlineOrder,
			TemplateRecurrentPaymentData recurrentPaymentData,
			CancellationToken cancellationToken);
	}
}
