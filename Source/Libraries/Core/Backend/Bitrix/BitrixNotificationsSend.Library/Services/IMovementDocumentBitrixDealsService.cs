using System.Threading;
using System.Threading.Tasks;

namespace BitrixNotificationsSend.Library.Services
{
	/// <summary>
	/// Сервис создания сделок в Битрикс24 по перемещениям
	/// </summary>
	public interface IMovementDocumentBitrixDealsService
	{
		/// <summary>
		/// Отправляет в Битрикс24 запросы на создание сделок по необработанным записям и сохраняет результат каждой записи
		/// </summary>
		/// <param name="cancellationToken">Токен отмены</param>
		Task SendNotCreatedDeals(CancellationToken cancellationToken);
	}
}
