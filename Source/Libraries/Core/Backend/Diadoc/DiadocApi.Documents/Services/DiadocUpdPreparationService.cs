using System;
using System.Threading;
using System.Threading.Tasks;
using Diadoc.Api;
using Diadoc.Api;
using Diadoc.Api.Cryptography;
using DiadocApi.Sdk.Auth;
using DiadocApi.Sdk.Configs;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Documents;

namespace DiadocApi.Services
{
	/// <summary>
	/// Формирует УПД, подписывает его и кладёт в очередь отправки Диадока
	/// </summary>
	public class DiadocUpdPreparationService
	{
		private readonly IDiadocApi _diadocApi;
		private readonly ICrypt _crypt;
		private readonly IDiadocBearerTokenProvider _tokenProvider;
		private readonly DiadocApiOptions _options;
		private readonly IUnitOfWorkFactory _uowFactory;

		public DiadocUpdPreparationService(
			IDiadocApi diadocApi,
			ICrypt crypt,
			IDiadocBearerTokenProvider tokenProvider,
			DiadocApiOptions options,
			IUnitOfWorkFactory uowFactory)
		{
			_diadocApi = diadocApi ?? throw new ArgumentNullException(nameof(diadocApi));
			_crypt = crypt ?? throw new ArgumentNullException(nameof(crypt));
			_tokenProvider = tokenProvider ?? throw new ArgumentNullException(nameof(tokenProvider));
			_options = options ?? throw new ArgumentNullException(nameof(options));
			_uowFactory = uowFactory ?? throw new ArgumentNullException(nameof(uowFactory));
		}

		/// <summary>
		/// Формирует УПД и сохраняет контейнер для отправки
		/// </summary>
		public async Task<DiadocOutgoingContainer> PrepareAsync(
			Edo.Contracts.Messages.Dto.UniversalTransferDocumentInfo info,
			int edoDocumentId,
			int edoTaskId,
			string toBoxId,
			CancellationToken cancellationToken)
		{
			if(info == null)
			{
				throw new ArgumentNullException(nameof(info));
			}

			if(string.IsNullOrWhiteSpace(_options.DefaultBoxId))
			{
				throw new InvalidOperationException(
					"Для сервиса не настроен ЭДО-аккаунт (DiadocApiOptions:DefaultBoxId)");
			}

			var token = await _tokenProvider.GetAccessTokenAsync(cancellationToken);
			var certificate = _crypt.GetCertificateWithPrivateKey(_options.SigningCertificateThumbprint);
			var userData = DiadocUpdDataXmlMapper.ToUserData(
				info,
				_options.DefaultBoxId,
				certificate.RawData,
				_options.SignerPosition,
				_options.PowerOfAttorneyIssuerInn,
				_options.PowerOfAttorneyRegistrationNumber,
				_options.PowerOfAttorneyRepresentativeInn);
			var generated = await _diadocApi.GenerateTitleXmlAsync(
				token,
				_options.DefaultBoxId,
				DiadocUpdDataXmlMapper.TypeNamedId,
				DiadocUpdDataXmlMapper.Function,
				DiadocUpdDataXmlMapper.Version,
				0,
				userData.SerializeToXml());
			var signature = _crypt.Sign(generated.Content, certificate.RawData);

			using var uow = _uowFactory.CreateWithoutRoot();
			var container = new DiadocOutgoingContainer
			{
				CreationTime = DateTime.Now,
				EdoDocumentId = edoDocumentId,
				EdoTaskId = edoTaskId,
				FromBoxId = _options.DefaultBoxId,
				ToBoxId = toBoxId,
				TypeNamedId = DiadocUpdDataXmlMapper.TypeNamedId,
				Function = DiadocUpdDataXmlMapper.Function,
				Version = DiadocUpdDataXmlMapper.Version,
				Content = generated.Content,
				Signature = signature,
				Status = DiadocOutgoingContainerStatus.Pending
			};

			await uow.SaveAsync(container, cancellationToken: cancellationToken);
			await uow.CommitAsync(cancellationToken);

			return container;
		}
	}
}
