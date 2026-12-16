using System.Threading;
using System.Threading.Tasks;

namespace DiadocApi.Sdk.Auth
{
	/// <summary>
	/// Хранилище refresh-токена в памяти процесса.
	/// Значение из настроек используется как начальное.
	/// Для продуктивной работы нужна реализация с сохранением в БД/секрет-хранилище
	/// </summary>
	public class InMemoryDiadocRefreshTokenStore : IDiadocRefreshTokenStore
	{
		private readonly object _syncRoot = new object();
		private string _refreshToken;

		/// <summary>
		/// Создаёт хранилище с начальным refresh-токеном
		/// </summary>
		/// <param name="initialRefreshToken">Начальный refresh-токен</param>
		public InMemoryDiadocRefreshTokenStore(string initialRefreshToken = null)
		{
			_refreshToken = initialRefreshToken;
		}

		/// <inheritdoc/>
		public Task<string> GetRefreshTokenAsync(CancellationToken cancellationToken = default)
		{
			lock(_syncRoot)
			{
				return Task.FromResult(_refreshToken);
			}
		}

		/// <inheritdoc/>
		public Task SaveRefreshTokenAsync(string refreshToken, CancellationToken cancellationToken = default)
		{
			lock(_syncRoot)
			{
				_refreshToken = refreshToken;
			}

			return Task.CompletedTask;
		}
	}
}
