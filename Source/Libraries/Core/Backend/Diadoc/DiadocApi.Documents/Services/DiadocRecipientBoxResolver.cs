using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Diadoc.Api;
using DiadocApi.Sdk.Auth;
using DiadocApi.Sdk.Configs;

namespace DiadocApi.Services
{
	/// <summary>
	/// Определяет ящик контрагента в Диадоке
	/// </summary>
	public class DiadocRecipientBoxResolver
	{
		private readonly IDiadocApi _diadocApi;
		private readonly IDiadocBearerTokenProvider _tokenProvider;
		private readonly DiadocApiOptions _options;

		public DiadocRecipientBoxResolver(
			IDiadocApi diadocApi,
			IDiadocBearerTokenProvider tokenProvider,
			DiadocApiOptions options)
		{
			_diadocApi = diadocApi ?? throw new ArgumentNullException(nameof(diadocApi));
			_tokenProvider = tokenProvider ?? throw new ArgumentNullException(nameof(tokenProvider));
			_options = options ?? throw new ArgumentNullException(nameof(options));
		}

		/// <summary>
		/// Возвращает ящик контрагента по ИНН, либо переданный ящик, если контрагент не найден
		/// </summary>
		public async Task<string> ResolveAsync(
			string inn,
			string fallbackBoxId,
			CancellationToken cancellationToken)
		{
			if(string.IsNullOrWhiteSpace(inn) || string.IsNullOrWhiteSpace(_options.DefaultBoxId))
			{
				return fallbackBoxId;
			}

			var token = await _tokenProvider.GetAccessTokenAsync(cancellationToken);
			var response = await _diadocApi.GetCounteragentsV3Async(
				token,
				_options.DefaultBoxId,
				null,
				null,
				inn,
				1);

			var boxId = response.Counteragents
				.Select(counteragent => counteragent.Organization?.Boxes?.FirstOrDefault()?.BoxId)
				.FirstOrDefault(id => !string.IsNullOrWhiteSpace(id));

			return string.IsNullOrWhiteSpace(boxId) ? fallbackBoxId : boxId;
		}
	}
}
