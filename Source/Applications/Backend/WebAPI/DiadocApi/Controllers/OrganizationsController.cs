using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Diadoc.Api;
using Diadoc.Api.Http;
using Diadoc.Api.Proto;
using DiadocApi.Models;
using DiadocApi.Sdk.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace DiadocApi.Controllers
{
	/// <summary>
	/// Получение данных организаций Диадока
	/// </summary>
	[ApiController]
	[Route("api/organizations")]
	public class OrganizationsController : ControllerBase
	{
		private readonly IDiadocApi _diadocApi;
		private readonly IDiadocBearerTokenProvider _tokenProvider;
		private readonly ILogger<OrganizationsController> _logger;

		public OrganizationsController(
			IDiadocApi diadocApi,
			IDiadocBearerTokenProvider tokenProvider,
			ILogger<OrganizationsController> logger)
		{
			_diadocApi = diadocApi ?? throw new ArgumentNullException(nameof(diadocApi));
			_tokenProvider = tokenProvider ?? throw new ArgumentNullException(nameof(tokenProvider));
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
		}

		/// <summary>
		/// Возвращает организацию по ИНН и КПП (КПП необязателен)
		/// </summary>
		[HttpGet("by-inn")]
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
		/// Возвращает организацию по идентификатору
		/// </summary>
		[HttpGet("by-id")]
		public async Task<ActionResult<OrganizationResponse>> GetById(
			[FromQuery] string orgId,
			CancellationToken cancellationToken)
		{
			if(string.IsNullOrWhiteSpace(orgId))
			{
				return BadRequest("Не указан идентификатор организации");
			}

			try
			{
				var token = await _tokenProvider.GetAccessTokenAsync(cancellationToken);
				var organization = await _diadocApi.GetOrganizationByIdAsync(token, orgId);

				return Ok(Map(organization));
			}
			catch(HttpClientException exception)
			{
				_logger.LogError(exception, "Ошибка получения организации Диадока по Id {OrgId}", orgId);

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
