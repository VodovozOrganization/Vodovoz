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
		private readonly SemaphoreSlim _lock = new SemaphoreSlim(1, 1);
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
		public async Task<System.IDisposable> AcquireLockAsync(CancellationToken cancellationToken = default)
		{
			await _lock.WaitAsync(cancellationToken);
			return new LockReleaser(_lock);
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

		private sealed class LockReleaser : System.IDisposable
		{
			private readonly SemaphoreSlim _semaphore;

			public LockReleaser(SemaphoreSlim semaphore)
			{
				_semaphore = semaphore;
			}

			public void Dispose()
			{
				_semaphore.Release();
			}
		}
	}
}
