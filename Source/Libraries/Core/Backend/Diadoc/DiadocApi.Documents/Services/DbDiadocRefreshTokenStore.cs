using System;
using System.Linq;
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

			await uow.CommitAsync(cancellationToken);
		}

		private string TokenKey =>
			$"{_options.BaseAddress}|{_options.ClientId}|{_options.DefaultBoxId}";
	}
}
