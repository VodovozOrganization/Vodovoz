using System;
using System.Globalization;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Notifications.Delivery;
using QS.DomainModel.UoW;
using Vodovoz.Services.Notifications;

namespace CustomerNotificationsWorker.Web
{
	/// <summary>
	/// Callback API сообщества ВКонтакте: подтверждение сервера и привязка по deep-link
	/// </summary>
	[ApiController]
	[Route("webhooks/vk")]
	public class VkWebhookController : ControllerBase
	{
		private readonly IMessengerBindingService _messengerBindingService;
		private readonly IUnitOfWorkFactory _unitOfWorkFactory;
		private readonly ILogger<VkWebhookController> _logger;
		private readonly MessengerWebhooksOptions _options;

		public VkWebhookController(
			IMessengerBindingService messengerBindingService,
			IUnitOfWorkFactory unitOfWorkFactory,
			ILogger<VkWebhookController> logger,
			IOptions<MessengerWebhooksOptions> options)
		{
			_messengerBindingService = messengerBindingService
				?? throw new ArgumentNullException(nameof(messengerBindingService));
			_unitOfWorkFactory = unitOfWorkFactory ?? throw new ArgumentNullException(nameof(unitOfWorkFactory));
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_options = (options ?? throw new ArgumentNullException(nameof(options))).Value;
		}

		[HttpPost]
		public async Task<IActionResult> Receive([FromBody] JsonElement body, CancellationToken cancellationToken)
		{
			var eventType = GetString(body, "type");

			if(eventType == "confirmation")
			{
				return Content(_options.VkConfirmationCode ?? string.Empty);
			}

			if(!IsSecretValid(body))
			{
				_logger.LogWarning("ВКонтакте: вебхук вызван без корректного секрета");

				return Unauthorized();
			}

			switch(eventType)
			{
				case "message_new":
					await HandleMessageNewAsync(body, cancellationToken);
					break;

				case "message_allow":
					_logger.LogInformation("ВКонтакте: пользователь разрешил сообщения от сообщества");
					break;
			}

			return Content("ok");
		}

		private async Task HandleMessageNewAsync(JsonElement body, CancellationToken cancellationToken)
		{
			if(!body.TryGetProperty("object", out var objectElement)
				|| !objectElement.TryGetProperty("message", out var message))
			{
				return;
			}

			var userId = GetId(message, "from_id");

			if(userId is null)
			{
				return;
			}

			var token = GetString(message, "ref");

			if(string.IsNullOrWhiteSpace(token))
			{
				token = ExtractTokenFromText(GetString(message, "text"));
			}

			if(string.IsNullOrWhiteSpace(token))
			{
				return;
			}

			using var unitOfWork = _unitOfWorkFactory.CreateWithoutRoot(nameof(VkWebhookController));

			var result = await _messengerBindingService.BindByTokenAsync(
				unitOfWork,
				NotificationChannelKind.VkBot,
				userId,
				token,
				_options.ConsentVersion,
				cancellationToken);

			if(result == MessengerBindingResult.Bound)
			{
				unitOfWork.Commit();
			}

			_logger.LogInformation(
				"ВКонтакте: привязка для {ExternalUserId} завершилась результатом {Result}",
				userId,
				result);
		}

		private bool IsSecretValid(JsonElement body)
		{
			if(string.IsNullOrWhiteSpace(_options.VkSecret))
			{
				return true;
			}

			return GetString(body, "secret") == _options.VkSecret;
		}

		private static string ExtractTokenFromText(string text)
		{
			if(string.IsNullOrWhiteSpace(text))
			{
				return null;
			}

			var trimmed = text.Trim();

			return trimmed.StartsWith("/start", StringComparison.OrdinalIgnoreCase)
				? trimmed.Substring("/start".Length).Trim()
				: null;
		}

		private static string GetId(JsonElement element, string propertyName)
		{
			if(!element.TryGetProperty(propertyName, out var value))
			{
				return null;
			}

			return value.ValueKind switch
			{
				JsonValueKind.Number => value.GetInt64().ToString(CultureInfo.InvariantCulture),
				JsonValueKind.String => value.GetString(),
				_ => null
			};
		}

		private static string GetString(JsonElement element, string propertyName) =>
			element.TryGetProperty(propertyName, out var value) && value.ValueKind == JsonValueKind.String
				? value.GetString()
				: null;
	}
}
