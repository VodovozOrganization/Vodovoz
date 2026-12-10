using System.Threading;
using System.Threading.Tasks;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Results;
using Vodovoz.Core.Domain.Sale;

namespace Vodovoz.Core.Domain.Payments.RecurrentPayments
{
	/// <summary>
	/// Валидатор данных рекуррентного платежа перед привязкой к шаблону автозаказа
	/// </summary>
	public interface IRecurrentPaymentDataValidator
	{
		/// <summary>
		/// Форматная валидация: token и accountId заполнены.
		/// Провал - только логирование, в журнал инцидентов не пишется
		/// </summary>
		Result ValidateFormat(TemplateRecurrentPaymentData recurrentPaymentData);

		/// <summary>
		/// Проверка соответствия аккаунта: accountId из запроса == ExternalCounterpartyId шаблона.
		/// Провал - клиентский инцидент, пишется в журнал привязки
		/// </summary>
		Task<Result> ValidateCounterpartyAsync(
			IUnitOfWork uow,
			OnlineOrderTemplate template,
			TemplateRecurrentPaymentData recurrentPaymentData,
			CancellationToken cancellationToken);
	}
}
