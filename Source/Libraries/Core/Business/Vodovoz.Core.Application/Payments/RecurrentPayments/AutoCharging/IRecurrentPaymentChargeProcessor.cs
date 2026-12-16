using System;
using System.Threading;
using System.Threading.Tasks;
using QS.DomainModel.UoW;
using Vodovoz.Domain.Orders;

namespace Vodovoz.Core.Application.Payments.RecurrentPayments.AutoCharging
{
	/// <summary>
	/// Обработка одной попытки автосписания по онлайн заказу автозаказа (ТЗ 5904, п.3.3-3.4).
	/// </summary>
	public interface IRecurrentPaymentChargeProcessor
	{
		/// <summary>
		/// Если для заказа наступил слот попыток списания - выполнить самую раннюю просроченную ненаписанную попытку,
		/// записать результат в журнал и выполнить переходы статусов/пушей. Иначе - ничего не делать.
		/// Коммит единицы работы на вызывающей стороне.
		/// </summary>
		/// <param name="uow">Единица работы</param>
		/// <param name="onlineOrder">Онлайн заказ</param>
		/// <param name="now">Текущее время в таймзоне расписания (московское, ТЗ 5904)</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Результат обработки: техническая ошибка после последней попытки - сигнал для мониторинга</returns>
		Task<AutoOrderChargeProcessingResult> ProcessAsync(
			IUnitOfWork uow, OnlineOrder onlineOrder, DateTime now, CancellationToken cancellationToken);
	}
}
