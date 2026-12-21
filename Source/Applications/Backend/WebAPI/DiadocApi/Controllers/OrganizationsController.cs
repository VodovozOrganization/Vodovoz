using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Diadoc.Api;
using Diadoc.Api.Http;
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
	/// Получение данных организаций Диадока
	/// </summary>
	[ApiController]
	[Route("api/Organizations")]
	public class OrganizationsController : ControllerBase
	{
		private readonly IDiadocApi _diadocApi;
		private readonly IDiadocBearerTokenProvider _tokenProvider;
		private readonly ILogger<OrganizationsController> _logger;
		private readonly DiadocApiOptions _options;

		public OrganizationsController(
			IDiadocApi diadocApi,
			IDiadocBearerTokenProvider tokenProvider,
			DiadocApiOptions options,
			ILogger<OrganizationsController> logger)
		{
			_diadocApi = diadocApi ?? throw new ArgumentNullException(nameof(diadocApi));
			_tokenProvider = tokenProvider ?? throw new ArgumentNullException(nameof(tokenProvider));
			_options = options ?? throw new ArgumentNullException(nameof(options));
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
		}

		/// <summary>
		/// Возвращает организацию по ИНН и КПП (КПП необязателен)
		/// </summary>
		/// <param name="inn">ИНН организации</param>
		/// <param name="kpp">КПП организации (необязательно)</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Данные организации и её ящики</returns>
		[HttpGet("GetOrganizationByInn")]
		public async Task<ActionResult<OrganizationResponse>> GetByInn(
			[FromQuery] string inn,
			[FromQuery] string kpp,
			CancellationToken cancellationToken)
		{
			if(string.IsNullOrWhiteSpace(inn))
			{
				return BadRequest("Не указан ИНН организации");
			}

			try
			{
				var token = await _tokenProvider.GetAccessTokenAsync(cancellationToken);
				var organization = await _diadocApi.GetOrganizationByInnKppAsync(token, inn, kpp);

				return Ok(Map(organization));
			}
			catch(HttpClientException exception)
			{
				_logger.LogError(exception, "Ошибка получения организации Диадока по ИНН {Inn}", inn);

				return Problem(
					exception.AdditionalMessage ?? exception.Message,
					statusCode: exception.ResponseStatusCode.HasValue
						? (int)exception.ResponseStatusCode.Value
						: StatusCodes.Status502BadGateway);
			}
		}

		/// <summary>
		/// Возвращает организации по списку ИНН
		/// </summary>
		/// <param name="request">Список ИНН организаций</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Организации с их статусом контрагента</returns>
		[HttpPost("GetOrganizationsByInnList")]
		public async Task<ActionResult<List<OrganizationWithCounteragentStatusResponse>>> GetByInnList(
			[FromBody] DiadocApi.Models.GetOrganizationsByInnListRequest request,
			CancellationToken cancellationToken)
		{
			if(request?.InnList == null || !request.InnList.Any())
			{
				return BadRequest("Не передан список ИНН");
			}

			if(string.IsNullOrWhiteSpace(_options.DefaultBoxId))
			{
				return Problem(
					"Для сервиса не настроен ЭДО-аккаунт (DiadocApiOptions:DefaultBoxId)",
					statusCode: StatusCodes.Status503ServiceUnavailable);
			}

			try
			{
				var token = await _tokenProvider.GetAccessTokenAsync(cancellationToken);
				var sdkRequest = new Diadoc.Api.Proto.GetOrganizationsByInnListRequest();

				foreach(var inn in request.InnList.Where(x => !string.IsNullOrWhiteSpace(x)))
				{
					sdkRequest.AddInn(inn);
				}

				var organizations = await _diadocApi.GetOrganizationsByInnListV2Async(
					token,
					_options.DefaultBoxId,
					sdkRequest);

				return Ok(organizations
					.Select(item => new OrganizationWithCounteragentStatusResponse
					{
						Organization = Map(item.Organization),
						CounteragentStatus = item.CounteragentStatus.ToString()
					})
					.ToList());
			}
			catch(HttpClientException exception)
			{
				_logger.LogError(exception, "Ошибка получения организаций Диадока по списку ИНН");

				return Problem(
					exception.AdditionalMessage ?? exception.Message,
					statusCode: exception.ResponseStatusCode.HasValue
						? (int)exception.ResponseStatusCode.Value
						: StatusCodes.Status502BadGateway);
			}
		}

		private static OrganizationResponse Map(Organization organization)
		{
			if(organization == null)
			{
				return null;
			}

			return new OrganizationResponse
			{
				OrgId = organization.OrgId,
				Inn = organization.Inn,
				Kpp = organization.Kpp,
				FullName = organization.FullName,
				ShortName = organization.ShortName,
				Boxes = organization.Boxes
					.Select(box => new OrganizationBoxResponse
					{
						BoxId = box.BoxId,
						BoxIdGuid = box.BoxIdGuid,
						Title = box.Title
					})
					.ToList()
			};
		}
	}
}
