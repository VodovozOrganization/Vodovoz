using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Diadoc.Api;
using Diadoc.Api.Cryptography;
using Diadoc.Api.Http;
using Diadoc.Api.Proto.Events;
using Diadoc.Api.Proto.Invoicing;
using DiadocApi.Models;
using DiadocApi.Services;
using DiadocApi.Sdk.Auth;
using DiadocApi.Sdk.Configs;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Documents;

namespace DiadocApi.Controllers
{
	/// <summary>
	/// Приём сообщений, адресованных ЭДО-аккаунту сервиса
	/// </summary>
	[ApiController]
	[Route("api/documents")]
	public class DocumentsController : ControllerBase
	{
		private readonly IDiadocApi _diadocApi;
		private readonly ICrypt _crypt;
		private readonly IDiadocBearerTokenProvider _tokenProvider;
		private readonly DiadocApiOptions _options;
		private readonly IUnitOfWorkFactory _uowFactory;
		private readonly DiadocUpdPreparationService _updPreparationService;
		private readonly ILogger<DocumentsController> _logger;

		public DocumentsController(
			IDiadocApi diadocApi,
			ICrypt crypt,
			IDiadocBearerTokenProvider tokenProvider,
			DiadocApiOptions options,
			IUnitOfWorkFactory uowFactory,
			DiadocUpdPreparationService updPreparationService,
			ILogger<DocumentsController> logger)
		{
			_diadocApi = diadocApi ?? throw new ArgumentNullException(nameof(diadocApi));
			_crypt = crypt ?? throw new ArgumentNullException(nameof(crypt));
			_tokenProvider = tokenProvider ?? throw new ArgumentNullException(nameof(tokenProvider));
			_options = options ?? throw new ArgumentNullException(nameof(options));
			_uowFactory = uowFactory ?? throw new ArgumentNullException(nameof(uowFactory));
			_updPreparationService = updPreparationService ?? throw new ArgumentNullException(nameof(updPreparationService));
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
		}

		/// <summary>
		/// Отправляет сообщение с документами от имени ЭДО-аккаунта сервиса
		/// </summary>
		[HttpPost("send")]
		public async Task<ActionResult<SendDocumentResponse>> Send(
			[FromBody] SendDocumentRequest request,
			CancellationToken cancellationToken)
		{
			if(request == null)
			{
				return BadRequest("Не переданы данные запроса");
			}

			if(string.IsNullOrWhiteSpace(_options.DefaultBoxId))
			{
				return Problem(
					"Для сервиса не настроен ЭДО-аккаунт (DiadocApiOptions:DefaultBoxId)",
					statusCode: StatusCodes.Status503ServiceUnavailable);
			}

			if(!string.Equals(request.EdoAccountId, _options.DefaultBoxId, StringComparison.OrdinalIgnoreCase))
			{
				return Conflict("Сообщение адресовано другому ЭДО-аккаунту");
			}

			if(string.IsNullOrWhiteSpace(request.ToBoxId))
			{
				return BadRequest("Не указан ящик получателя");
			}

			if(request.DocumentAttachments == null || !request.DocumentAttachments.Any())
			{
				return BadRequest("Не переданы документы для отправки");
			}

			try
			{
				var message = new MessageToPost
				{
					FromBoxId = _options.DefaultBoxId,
					ToBoxId = request.ToBoxId,
					IsDraft = request.IsDraft
				};

				foreach(var attachment in request.DocumentAttachments)
				{
					if(string.IsNullOrWhiteSpace(attachment.TypeNamedId)
						|| string.IsNullOrWhiteSpace(attachment.Function)
						|| string.IsNullOrWhiteSpace(attachment.Version)
						|| string.IsNullOrWhiteSpace(attachment.Content))
					{
						return BadRequest("Документ должен содержать тип, функцию, версию и содержимое");
					}

					var content = Convert.FromBase64String(attachment.Content);
					var signature = string.IsNullOrWhiteSpace(attachment.Signature)
						? SignContent(content)
						: Convert.FromBase64String(attachment.Signature);

					var documentAttachment = new DocumentAttachment
					{
						TypeNamedId = attachment.TypeNamedId,
						Function = attachment.Function,
						Version = attachment.Version,
						Comment = attachment.Comment,
						CustomDocumentId = string.IsNullOrWhiteSpace(attachment.CustomDocumentId)
							&& request.EdoDocumentId.HasValue
								? request.EdoDocumentId.Value.ToString()
								: attachment.CustomDocumentId,
						NeedRecipientSignature = attachment.NeedRecipientSignature,
						NeedReceipt = attachment.NeedReceipt,
						SignedContent = new SignedContent
						{
							Content = content,
							Signature = signature
						}
					};

					foreach(var metadata in attachment.Metadata)
					{
						documentAttachment.Metadata.Add(new MetadataItem
						{
							Key = metadata.Key,
							Value = metadata.Value
						});
					}

					message.DocumentAttachments.Add(documentAttachment);
				}

				var token = await _tokenProvider.GetAccessTokenAsync(cancellationToken);
				var result = await _diadocApi.PostMessageAsync(token, message, request.OperationId);

				_logger.LogInformation(
					"Сообщение {MessageId} отправлено из ящика {FromBoxId} в ящик {ToBoxId}",
					result.MessageId,
					result.FromBoxId,
					result.ToBoxId);

				return Ok(new SendDocumentResponse
				{
					MessageId = result.MessageId,
					TimestampTicks = result.TimestampTicks
				});
			}
			catch(HttpClientException exception)
			{
				_logger.LogError(exception, "Ошибка отправки сообщения в Диадок");

				return Problem(
					exception.AdditionalMessage ?? exception.Message,
					statusCode: exception.ResponseStatusCode.HasValue
						? (int)exception.ResponseStatusCode.Value
						: StatusCodes.Status502BadGateway);
			}
			catch(Exception exception)
			{
				_logger.LogError(exception, "Ошибка отправки сообщения в Диадок");

				return Problem(exception.Message, statusCode: StatusCodes.Status500InternalServerError);
			}
		}

		private byte[] SignContent(byte[] content)
		{
			if(string.IsNullOrWhiteSpace(_options.SigningCertificateThumbprint))
			{
				throw new InvalidOperationException(
					"Не задан сертификат для подписи (DiadocApiOptions:SigningCertificateThumbprint)");
			}

			var certificate = _crypt.GetCertificateWithPrivateKey(_options.SigningCertificateThumbprint);

			return _crypt.Sign(content, certificate.RawData);
		}

		/// <summary>
		/// Возвращает данные документа
		/// </summary>
		[HttpGet("{messageId}/{entityId}")]
		public async Task<ActionResult<DocumentResponse>> GetDocument(
			string messageId,
			string entityId,
			CancellationToken cancellationToken)
		{
			if(string.IsNullOrWhiteSpace(_options.DefaultBoxId))
			{
				return Problem(
					"Для сервиса не настроен ЭДО-аккаунт (DiadocApiOptions:DefaultBoxId)",
					statusCode: StatusCodes.Status503ServiceUnavailable);
			}

			var token = await _tokenProvider.GetAccessTokenAsync(cancellationToken);
			var document = await _diadocApi.GetDocumentAsync(
				token,
				_options.DefaultBoxId,
				messageId,
				entityId);

			return Ok(new DocumentResponse
			{
				MessageId = document.MessageId,
				EntityId = document.EntityId,
				TypeNamedId = document.TypeNamedId,
				Function = document.Function,
				Version = document.Version,
				Title = document.Title,
				FileName = document.FileName,
				DocumentDirection = document.DocumentDirection.ToString(),
				IsDeleted = document.IsDeleted
			});
		}

		/// <summary>
		/// Возвращает содержимое документа
		/// </summary>
		[HttpGet("{messageId}/{entityId}/content")]
		public async Task<ActionResult> GetDocumentContent(
			string messageId,
			string entityId,
			CancellationToken cancellationToken)
		{
			if(string.IsNullOrWhiteSpace(_options.DefaultBoxId))
			{
				return Problem(
					"Для сервиса не настроен ЭДО-аккаунт (DiadocApiOptions:DefaultBoxId)",
					statusCode: StatusCodes.Status503ServiceUnavailable);
			}

			var token = await _tokenProvider.GetAccessTokenAsync(cancellationToken);
			var content = await _diadocApi.GetEntityContentAsync(
				token,
				_options.DefaultBoxId,
				messageId,
				entityId);

			return File(content, "application/octet-stream");
		}

		/// <summary>
		/// Подписывает входящий документ и отправляет подпись в Диадок
		/// </summary>
		[HttpPost("sign")]
		public async Task<ActionResult> Sign(
			[FromBody] SignDocumentRequest request,
			CancellationToken cancellationToken)
		{
			if(request == null)
			{
				return BadRequest("Не переданы данные запроса");
			}

			if(string.IsNullOrWhiteSpace(_options.DefaultBoxId))
			{
				return Problem(
					"Для сервиса не настроен ЭДО-аккаунт (DiadocApiOptions:DefaultBoxId)",
					statusCode: StatusCodes.Status503ServiceUnavailable);
			}

			if(!string.Equals(request.EdoAccountId, _options.DefaultBoxId, StringComparison.OrdinalIgnoreCase))
			{
				return Conflict("Сообщение адресовано другому ЭДО-аккаунту");
			}

			if(string.IsNullOrWhiteSpace(request.MessageId)
				|| string.IsNullOrWhiteSpace(request.ParentEntityId)
				|| string.IsNullOrWhiteSpace(request.Content))
			{
				return BadRequest("Не переданы сообщение, сущность или содержимое документа");
			}

			var token = await _tokenProvider.GetAccessTokenAsync(cancellationToken);
			var signature = SignContent(Convert.FromBase64String(request.Content));

			var patch = new MessagePatchToPostV2
			{
				BoxId = _options.DefaultBoxId,
				MessageId = request.MessageId
			};

			patch.Signatures.Add(new DocumentSignature
			{
				ParentEntityId = request.ParentEntityId,
				Signature = signature
			});

			await _diadocApi.PostMessagePatchV4Async(token, patch);

			return Ok();
		}

		/// <summary>
		/// Возвращает доступные типы документов
		/// </summary>
		[HttpGet("types")]
		public async Task<ActionResult> GetDocumentTypes(CancellationToken cancellationToken)
		{
			if(string.IsNullOrWhiteSpace(_options.DefaultBoxId))
			{
				return Problem(
					"Для сервиса не настроен ЭДО-аккаунт (DiadocApiOptions:DefaultBoxId)",
					statusCode: StatusCodes.Status503ServiceUnavailable);
			}

			var token = await _tokenProvider.GetAccessTokenAsync(cancellationToken);
			var response = await _diadocApi.GetDocumentTypesV3Async(token, _options.DefaultBoxId);

			return Ok(response);
		}

		/// <summary>
		/// Генерирует извещение о получении
		/// </summary>
		[HttpPost("receipt")]
		public async Task<ActionResult> GenerateReceipt(
			[FromBody] GenerateReceiptRequest request,
			CancellationToken cancellationToken)
		{
			var validation = ValidateAccount(request?.EdoAccountId);

			if(validation != null)
			{
				return validation;
			}

			var token = await _tokenProvider.GetAccessTokenAsync(cancellationToken);
			var generated = await _diadocApi.GenerateReceiptXmlV2Async(
				token,
				_options.DefaultBoxId,
				new ReceiptGenerationRequestV2
				{
					MessageId = request.MessageId,
					AttachmentId = request.AttachmentId,
					SignerContent = Convert.FromBase64String(request.SignerContent)
				});

			return File(generated.Content, "application/xml", generated.FileName);
		}

		/// <summary>
		/// Генерирует отказ от подписи
		/// </summary>
		[HttpPost("signature-rejection")]
		public async Task<ActionResult> GenerateSignatureRejection(
			[FromBody] GenerateSignatureRejectionRequest request,
			CancellationToken cancellationToken)
		{
			var validation = ValidateAccount(request?.EdoAccountId);

			if(validation != null)
			{
				return validation;
			}

			var token = await _tokenProvider.GetAccessTokenAsync(cancellationToken);
			var generated = await _diadocApi.GenerateSignatureRejectionXmlV2Async(
				token,
				_options.DefaultBoxId,
				new SignatureRejectionGenerationRequestV2
				{
					MessageId = request.MessageId,
					AttachmentId = request.AttachmentId,
					ErrorMessage = request.ErrorMessage,
					SignerContent = Convert.FromBase64String(request.SignerContent)
				});

			return File(generated.Content, "application/xml", generated.FileName);
		}

		/// <summary>
		/// Генерирует предложение об аннулировании
		/// </summary>
		[HttpPost("revocation-request")]
		public async Task<ActionResult> GenerateRevocationRequest(
			[FromBody] GenerateRevocationRequest request,
			CancellationToken cancellationToken)
		{
			var validation = ValidateAccount(request?.EdoAccountId);

			if(validation != null)
			{
				return validation;
			}

			var token = await _tokenProvider.GetAccessTokenAsync(cancellationToken);
			var generated = await _diadocApi.GenerateRevocationRequestXmlAsync(
				token,
				_options.DefaultBoxId,
				request.MessageId,
				request.AttachmentId,
				new Diadoc.Api.Proto.Invoicing.RevocationRequestInfo());

			return File(generated.Content, "application/xml", generated.FileName);
		}

		/// <summary>
		/// Отправляет дополнение к сообщению
		/// </summary>
		[HttpPost("patch")]
		public async Task<ActionResult> Patch(
			[FromBody] MessagePatchRequest request,
			CancellationToken cancellationToken)
		{
			var validation = ValidateAccount(request?.EdoAccountId);

			if(validation != null)
			{
				return validation;
			}

			var patch = new MessagePatchToPostV2
			{
				BoxId = _options.DefaultBoxId,
				MessageId = request.MessageId
			};

			foreach(var receipt in request.Receipts)
			{
				patch.Receipts.Add(new ReceiptAttachment
				{
					ParentEntityId = receipt.ParentEntityId,
					SignedContent = ToSignedContent(receipt)
				});
			}

			foreach(var revocation in request.RevocationRequests)
			{
				patch.RevocationRequests.Add(new RevocationRequestAttachment
				{
					ParentEntityId = revocation.ParentEntityId,
					SignedContent = ToSignedContent(revocation)
				});
			}

			foreach(var rejection in request.SignatureRejections)
			{
				patch.XmlSignatureRejections.Add(new XmlSignatureRejectionAttachment
				{
					ParentEntityId = rejection.ParentEntityId,
					SignedContent = ToSignedContent(rejection)
				});
			}

			var token = await _tokenProvider.GetAccessTokenAsync(cancellationToken);
			await _diadocApi.PostMessagePatchV4Async(token, patch);

			return Ok();
		}

		private static SignedContent ToSignedContent(SignedAttachmentModel attachment)
		{
			return new SignedContent
			{
				Content = Convert.FromBase64String(attachment.Content),
				Signature = Convert.FromBase64String(attachment.Signature)
			};
		}

		private ActionResult ValidateAccount(string edoAccountId)
		{
			if(string.IsNullOrWhiteSpace(_options.DefaultBoxId))
			{
				return Problem(
					"Для сервиса не настроен ЭДО-аккаунт (DiadocApiOptions:DefaultBoxId)",
					statusCode: StatusCodes.Status503ServiceUnavailable);
			}

			if(!string.Equals(edoAccountId, _options.DefaultBoxId, StringComparison.OrdinalIgnoreCase))
			{
				return Conflict("Сообщение адресовано другому ЭДО-аккаунту");
			}

			return null;
		}

		/// <summary>
		/// Генерирует титул формализованного документа
		/// </summary>
		[HttpPost("generate-title")]
		public async Task<ActionResult> GenerateTitle(
			[FromBody] GenerateTitleRequest request,
			CancellationToken cancellationToken)
		{
			var validation = ValidateAccount(request?.EdoAccountId);

			if(validation != null)
			{
				return validation;
			}

			var token = await _tokenProvider.GetAccessTokenAsync(cancellationToken);
			var generated = await _diadocApi.GenerateTitleXmlAsync(
				token,
				_options.DefaultBoxId,
				request.DocumentTypeNamedId,
				request.DocumentFunction,
				request.DocumentVersion,
				request.TitleIndex,
				Convert.FromBase64String(request.UserContractData),
				request.DisableValidation);

			return File(generated.Content, "application/xml", generated.FileName);
		}

		/// <summary>
		/// Формирует XML УПД по данным документа
		/// </summary>
		[HttpPost("generate-upd")]
		public async Task<ActionResult> GenerateUpd(
			[FromBody] Edo.Contracts.Messages.Dto.UniversalTransferDocumentInfo info,
			CancellationToken cancellationToken)
		{
			if(string.IsNullOrWhiteSpace(_options.DefaultBoxId))
			{
				return Problem(
					"Для сервиса не настроен ЭДО-аккаунт (DiadocApiOptions:DefaultBoxId)",
					statusCode: StatusCodes.Status503ServiceUnavailable);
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

			return File(generated.Content, "application/xml", generated.FileName);
		}

		/// <summary>
		/// Формирует и подписывает XML УПД для последующей отправки
		/// </summary>
		[HttpPost("prepare-upd")]
		public async Task<ActionResult<PreparedDocumentResponse>> PrepareUpd(
			[FromBody] PrepareUpdRequest request,
			CancellationToken cancellationToken)
		{
			if(string.IsNullOrWhiteSpace(_options.DefaultBoxId))
			{
				return Problem(
					"Для сервиса не настроен ЭДО-аккаунт (DiadocApiOptions:DefaultBoxId)",
					statusCode: StatusCodes.Status503ServiceUnavailable);
			}

			var info = request?.Document;

			if(info == null)
			{
				return BadRequest("Не переданы данные УПД");
			}

			var container = await _updPreparationService.PrepareAsync(
				info,
				request.EdoDocumentId,
				request.EdoTaskId,
				request.ToBoxId,
				cancellationToken);

			return Ok(new PreparedDocumentResponse
			{
				FileName = "upd.xml",
				Content = Convert.ToBase64String(container.Content),
				Signature = Convert.ToBase64String(container.Signature)
			});
		}
	}
}
