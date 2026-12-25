using System.Threading;
using System.Threading.Tasks;

namespace DiadocApi.Sdk.Auth
{
	/// <summary>
	/// Хранилище refresh-токена.
	/// Позволяет переживать перезапуск сервиса: токен обновляется при каждом запросе,
	/// и новый refresh-токен нужно сохранять, иначе прежний станет недействительным
	/// </summary>
	public interface IDiadocRefreshTokenStore
	{
		/// <summary>
		/// Захватывает распределённую блокировку на время обновления refresh-токена
		/// </summary>
		Task<System.IDisposable> AcquireLockAsync(CancellationToken cancellationToken = default);

		/// <summary>
		/// Возвращает текущий refresh-токен
		/// </summary>
		/// <param name="cancellationToken">Токен отмены</param>
		Task<string> GetRefreshTokenAsync(CancellationToken cancellationToken = default);

		/// <summary>
		/// Сохраняет новый refresh-токен, полученный при обновлении access-токена
		/// </summary>
		/// <param name="refreshToken">Новый refresh-токен</param>
		/// <param name="cancellationToken">Токен отмены</param>
		Task SaveRefreshTokenAsync(string refreshToken, CancellationToken cancellationToken = default);
	}
}
