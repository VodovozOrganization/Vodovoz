using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Diadoc.Api;
using Diadoc.Api.Cryptography;
using Diadoc.Api.Proto.Events;
using DiadocApi.Sdk.Auth;
using DiadocApi.Sdk.Configs;
using Edo.Contracts.Messages.Events;
using MassTransit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using QS.DomainModel.UoW;
using Vodovoz.Core.Data.Repositories;
using Vodovoz.Core.Domain.Documents;

namespace Edo.Diadoc.Worker.Services
{
	/// <summary>
	/// Отправляет исходящие документы из очереди в Диадок
	/// </summary>
	public class DiadocDocumentSenderService : BackgroundService
	{
		private const int DocumentsPerTick = 10;
		private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(30);

		private readonly IServiceScopeFactory _scopeFactory;
		private readonly IDiadocApi _diadocApi;
		private readonly ICrypt _crypt;
		private readonly IDiadocBearerTokenProvider _tokenProvider;
		private readonly DiadocApiOptions _options;
		private readonly ILogger<DiadocDocumentSenderService> _logger;
		private readonly IPublishEndpoint _publishEndpoint;

		public DiadocDocumentSenderService(
			IServiceScopeFactory scopeFactory,
			IDiadocApi diadocApi,
			ICrypt crypt,
			IDiadocBearerTokenProvider tokenProvider,
			DiadocApiOptions options,
			IPublishEndpoint publishEndpoint,
			ILogger<DiadocDocumentSenderService> logger)
		{
			_scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
			_diadocApi = diadocApi ?? throw new ArgumentNullException(nameof(diadocApi));
			_crypt = crypt ?? throw new ArgumentNullException(nameof(crypt));
			_tokenProvider = tokenProvider ?? throw new ArgumentNullException(nameof(tokenProvider));
			_options = options ?? throw new ArgumentNullException(nameof(options));
			_publishEndpoint = publishEndpoint ?? throw new ArgumentNullException(nameof(publishEndpoint));
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
		}

		protected override async Task ExecuteAsync(CancellationToken stoppingToken)
		{
			while(!stoppingToken.IsCancellationRequested)
			{
				try
				{
					await SendPendingAsync(stoppingToken);
				}
				catch(OperationCanceledException) when(stoppingToken.IsCancellationRequested)
				{
					break;
				}
				catch(Exception exception)
				{
					_logger.LogError(exception, "Ошибка отправки исходящих документов Диадока");
				}

				try
				{
					await Task.Delay(PollInterval, stoppingToken);
				}
				catch(OperationCanceledException)
				{
					break;
				}
			}
		}

		private async Task SendPendingAsync(CancellationToken cancellationToken)
		{
			using var scope = _scopeFactory.CreateScope();
			var uowFactory = scope.ServiceProvider.GetRequiredService<IUnitOfWorkFactory>();
			var repository = scope.ServiceProvider.GetRequiredService<IDiadocOutgoingContainerRepository>();

			using var uow = uowFactory.CreateWithoutRoot();
			var documents = await repository.GetPendingAsync(uow, DocumentsPerTick, cancellationToken);
			var failedEvents = new List<DiadocDocumentSendingFailedEvent>();

			foreach(var document in documents)
			{
				var failedEvent = await SendAsync(uow, document, cancellationToken);
				if(failedEvent != null)
				{
					failedEvents.Add(failedEvent);
				}
			}

			await uow.CommitAsync(cancellationToken);

			foreach(var failedEvent in failedEvents)
			{
				await _publishEndpoint.Publish(failedEvent, cancellationToken);
			}
		}

		private async Task<DiadocDocumentSendingFailedEvent> SendAsync(
			IUnitOfWork uow,
			DiadocOutgoingContainer document,
			CancellationToken cancellationToken)
		{
			DiadocDocumentSendingFailedEvent failedEvent = null;

			try
			{
				var token = await _tokenProvider.GetAccessTokenAsync(cancellationToken);
				var signature = document.Signature;

				if(signature == null || signature.Length == 0)
				{
					if(string.IsNullOrWhiteSpace(_options.SigningCertificateThumbprint))
					{
						throw new InvalidOperationException(
							"Не задан сертификат для подписи (DiadocApiOptions:SigningCertificateThumbprint)");
					}

					var certificate = _crypt.GetCertificateWithPrivateKey(_options.SigningCertificateThumbprint);
					signature = _crypt.Sign(document.Content, certificate.RawData);
				}

				var message = new MessageToPost
				{
					FromBoxId = string.IsNullOrWhiteSpace(document.FromBoxId)
						? _options.DefaultBoxId
						: document.FromBoxId,
					ToBoxId = document.ToBoxId
				};

				message.DocumentAttachments.Add(new DocumentAttachment
				{
					TypeNamedId = document.TypeNamedId,
					Function = document.Function,
					Version = document.Version,
					CustomDocumentId = document.EdoDocumentId.ToString(),
					NeedRecipientSignature = true,
					SignedContent = new SignedContent
					{
						Content = document.Content,
						Signature = signature
					}
				});

				var result = await _diadocApi.PostMessageAsync(token, message, $"diadoc-outgoing-{document.Id}");

				document.Signature = signature;
				document.MessageId = result.MessageId;
				document.EntityId = result.Entities.FirstOrDefault()?.EntityId;
				document.Status = "Sent";
				document.SendTime = DateTime.Now;
				document.ErrorMessage = null;
				document.NextAttemptTime = null;
				document.Attempts++;
			}
			catch(Exception exception)
			{
				document.ErrorMessage = exception.Message;
				document.Attempts++;
				if(document.Attempts >= DiadocOutgoingContainer.MaxAttempts)
				{
					document.Status = "Failed";
					document.NextAttemptTime = null;
					failedEvent = new DiadocDocumentSendingFailedEvent
					{
						EdoOutgoingDocumentId = document.EdoDocumentId,
						EdoTaskId = document.EdoTaskId,
						ErrorMessage = exception.Message
					};
				}
				else
				{
					document.Status = "Error";
					document.NextAttemptTime = DateTime.Now.AddMinutes(Math.Pow(2, document.Attempts));
				}
				_logger.LogError(exception, "Ошибка отправки исходящего документа {DocumentId}", document.Id);
			}

			await uow.SaveAsync(document, cancellationToken: cancellationToken);
			return failedEvent;
		}
	}
}
