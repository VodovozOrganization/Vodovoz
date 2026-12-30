using System;
using System.Net.Mime;
using System.Threading;
using System.Threading.Tasks;
using CustomerOrdersApi.Library.V8.Dto.Orders;
using CustomerOrdersApi.Library.V8.Services;
using CustomerOrdersApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace CustomerOrdersApi.Controllers.V8
{
	/// <summary>
	/// Внутренние методы Mindbox
	/// </summary>
	[ApiVersion("8.0")]
	[Authorize(AuthenticationSchemes = InternalApiAuthenticationHandler.SchemeName)]
	public sealed class MindboxBalanceController : VersionedController
	{
		private readonly ICustomerOrdersService _customerOrdersService;

		public MindboxBalanceController(
			ILogger<MindboxBalanceController> logger,
			ICustomerOrdersService customerOrdersService)
			: base(logger)
		{
			_customerOrdersService = customerOrdersService ?? throw new ArgumentNullException(nameof(customerOrdersService));
		}

		/// <summary>
		/// Получение баланса бонусов Mindbox
		/// </summary>
		/// <param name="getMindboxBalanceDto">Запрос баланса</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Баланс бонусов</returns>
		[HttpPost]
		[Consumes(MediaTypeNames.Application.Json)]
		[Produces(MediaTypeNames.Application.Json)]
		[ProducesResponseType(StatusCodes.Status200OK, Type = typeof(ProfileBonusesDto))]
		public async Task<IActionResult> GetMindboxBalance(
			[FromBody] GetMindboxBalanceDto getMindboxBalanceDto,
			CancellationToken cancellationToken)
		{
			try
			{
				var balance = await _customerOrdersService
					.GetMindboxBalance(getMindboxBalanceDto, cancellationToken)
					.ConfigureAwait(false);

				return Ok(balance);
			}
			catch(Exception exception)
			{
				_logger.LogError(
					exception,
					"Ошибка получения баланса Mindbox для контрагента {ErpCounterpartyId}",
					getMindboxBalanceDto?.ErpCounterpartyId);

				return Problem();
			}
		}
	}
}
