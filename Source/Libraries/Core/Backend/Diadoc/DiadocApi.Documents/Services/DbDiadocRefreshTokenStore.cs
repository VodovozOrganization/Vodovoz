using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using DiadocApi.Sdk.Auth;
using DiadocApi.Sdk.Configs;
using NHibernate.Linq;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Documents;

namespace DiadocApi.Services
{
	/// <summary>
	/// Хранит refresh-токен Диадока в БД
	/// </summary>
	public class DbDiadocRefreshTokenStore : IDiadocRefreshTokenStore
	{
		private readonly IUnitOfWorkFactory _uowFactory;
		private readonly DiadocApiOptions _options;

		public DbDiadocRefreshTokenStore(IUnitOfWorkFactory uowFactory, DiadocApiOptions options)
		{
			_uowFactory = uowFactory ?? throw new ArgumentNullException(nameof(uowFactory));
			_options = options ?? throw new ArgumentNullException(nameof(options));
		}

		/// <inheritdoc/>
		public Task<IDisposable> AcquireLockAsync(CancellationToken cancellationToken = default)
		{
			var uow = _uowFactory.CreateWithoutRoot();
			try
			{
				var lockKey = GetLockKey();
				var result = uow.Session.CreateSQLQuery("SELECT GET_LOCK(:lockKey, 60)")
					.SetParameter("lockKey", lockKey)
					.UniqueResult();
				var acquired = Convert.ToInt32(result);

				if(acquired != 1)
				{
					uow.Dispose();
					throw new TimeoutException("Не удалось получить блокировку refresh-токена Диадока");
				}

				return Task.FromResult<IDisposable>(new DatabaseLockLease(uow, lockKey));
			}
			catch
			{
				uow.Dispose();
				throw;
			}
		}

		/// <inheritdoc/>
		public async Task<string> GetRefreshTokenAsync(CancellationToken cancellationToken = default)
		{
			using var uow = _uowFactory.CreateWithoutRoot();
			var token = await uow.Session.Query<DiadocRefreshToken>()
				.FirstOrDefaultAsync(x => x.TokenKey == TokenKey, cancellationToken);

			return string.IsNullOrWhiteSpace(token?.RefreshToken)
				? _options.RefreshToken
				: token.RefreshToken;
		}

		/// <inheritdoc/>
		public async Task SaveRefreshTokenAsync(string refreshToken, CancellationToken cancellationToken = default)
		{
			using var uow = _uowFactory.CreateWithoutRoot();
			var token = await uow.Session.Query<DiadocRefreshToken>()
				.FirstOrDefaultAsync(x => x.TokenKey == TokenKey, cancellationToken);

			if(token == null)
			{
				token = new DiadocRefreshToken { TokenKey = TokenKey };
				await uow.SaveAsync(token, cancellationToken: cancellationToken);
			}

			token.RefreshToken = refreshToken;
			token.UpdatedTime = DateTime.Now;

			await uow.SaveAsync(token, cancellationToken: cancellationToken);
			await uow.CommitAsync(cancellationToken);
		}

		private string TokenKey =>
			$"{_options.BaseAddress}|{_options.ClientId}|{_options.DefaultBoxId}";

		private string GetLockKey()
		{
			using var sha256 = SHA256.Create();
			var hash = sha256.ComputeHash(Encoding.UTF8.GetBytes(TokenKey));
			return "diadoc:" + BitConverter.ToString(hash).Replace("-", string.Empty).Substring(0, 40);
		}

		private sealed class DatabaseLockLease : IDisposable
		{
			private readonly IUnitOfWork _uow;
			private readonly string _lockKey;

			public DatabaseLockLease(IUnitOfWork uow, string lockKey)
			{
				_uow = uow;
				_lockKey = lockKey;
			}

			public void Dispose()
			{
				try
				{
					_uow.Session.CreateSQLQuery("SELECT RELEASE_LOCK(:lockKey)")
						.SetParameter("lockKey", _lockKey)
						.UniqueResult();
				}
				finally
				{
					_uow.Dispose();
				}
			}
		}
	}
}
