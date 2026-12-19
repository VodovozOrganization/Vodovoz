using System;
using System.Threading;
using System.Threading.Tasks;
using Diadoc.Api;
using Diadoc.Api.Proto;
using DiadocApi.Models;
using DiadocApi.Sdk.Auth;
using DiadocApi.Sdk.Configs;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace DiadocApi.Controllers
{
	/// <summary>
	/// Приём сообщений по контрагентам, адресованных ЭДО-аккаунту сервиса
	/// </summary>
	[ApiController]
	[Route("api/counteragents")]
	public class CounteragentsController : ControllerBase
	{
		private readonly IDiadocApi _diadocApi;
		private readonly IDiadocBearerTokenProvider _tokenProvider;
		private readonly DiadocApiOptions _options;
		private readonly ILogger<CounteragentsController> _logger;

		public CounteragentsController(
			IDiadocApi diadocApi,
			IDiadocBearerTokenProvider tokenProvider,
			DiadocApiOptions options,
			ILogger<CounteragentsController> logger)
		{
			_diadocApi = diadocApi ?? throw new ArgumentNullException(nameof(diadocApi));
			_tokenProvider = tokenProvider ?? throw new ArgumentNullException(nameof(tokenProvider));
			_options = options ?? throw new ArgumentNullException(nameof(options));
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
		}

		/// <summary>
		/// Отправляет контрагенту приглашение к обмену
		/// </summary>
		[HttpPost("invite")]
		public async Task<ActionResult<string>> Invite(
			[FromBody] InviteCounteragentRequest request,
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

			if(string.IsNullOrWhiteSpace(request.BoxId) && string.IsNullOrWhiteSpace(request.Inn))
			{
				return BadRequest("Не указан ящик или ИНН контрагента");
			}

			try
			{
				var token = await _tokenProvider.GetAccessTokenAsync(cancellationToken);
				var result = await _diadocApi.AcquireCounteragentV3Async(
					token,
					_options.DefaultBoxId,
					new AcquireCounteragentRequest
					{
						BoxId = request.BoxId,
						Inn = request.Inn,
						MessageToCounteragent = request.MessageToCounteragent
					});

				_logger.LogInformation("Отправлено приглашение контрагенту, задача {TaskId}", result.TaskId);

				return Ok(result.TaskId);
			}
			catch(Diadoc.Api.Http.HttpClientException exception)
			{
				_logger.LogError(exception, "Ошибка отправки приглашения в Диадок");

				return Problem(
					exception.AdditionalMessage ?? exception.Message,
					statusCode: exception.ResponseStatusCode.HasValue
						? (int)exception.ResponseStatusCode.Value
						: StatusCodes.Status502BadGateway);
			}
			catch(Exception exception)
			{
				_logger.LogError(exception, "Ошибка отправки приглашения в Диадок");

				return Problem(exception.Message, statusCode: StatusCodes.Status500InternalServerError);
			}
		}
	}
}
