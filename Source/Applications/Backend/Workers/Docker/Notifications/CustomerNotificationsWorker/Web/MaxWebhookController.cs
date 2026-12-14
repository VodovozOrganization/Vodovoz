using System;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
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
	/// Вебхук бота MAX: старт бота по deep-link и шаринг контакта
	/// </summary>
	[ApiController]
	[Route("webhooks/max")]
	public class MaxWebhookController : ControllerBase
	{
		private static readonly Regex _phoneFromVCardRegex =
			new Regex(@"TEL[^:]*:([+\d\s\-()]+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);

		private readonly IMessengerBindingService _messengerBindingService;
		private readonly IUnitOfWorkFactory _unitOfWorkFactory;
		private readonly ILogger<MaxWebhookController> _logger;
		private readonly MessengerWebhooksOptions _options;

		public MaxWebhookController(
			IMessengerBindingService messengerBindingService,
			IUnitOfWorkFactory unitOfWorkFactory,
			ILogger<MaxWebhookController> logger,
			IOptions<MessengerWebhooksOptions> options)
		{
			_messengerBindingService = messengerBindingService
				?? throw new ArgumentNullException(nameof(messengerBindingService));
			_unitOfWorkFactory = unitOfWorkFactory ?? throw new ArgumentNullException(nameof(unitOfWorkFactory));
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_options = (options ?? throw new ArgumentNullException(nameof(options))).Value;
		}

		[HttpPost]
		public async Task<IActionResult> Receive([FromBody] JsonElement update, CancellationToken cancellationToken)
		{
			if(!IsSecretValid())
			{
				_logger.LogWarning("MAX: вебхук вызван без корректного секрета");

				return Unauthorized();
			}

			var updateType = GetString(update, "update_type");

			switch(updateType)
			{
				case "bot_started":
					await HandleBotStartedAsync(update, cancellationToken);
					break;

				case "message_created":
					await HandleMessageCreatedAsync(update, cancellationToken);
					break;
			}

			return Ok();
		}

		private async Task HandleBotStartedAsync(JsonElement update, CancellationToken cancellationToken)
		{
			var token = GetString(update, "payload");
			var userId = GetUserId(update);

			if(userId is null || string.IsNullOrWhiteSpace(token))
			{
				return;
			}

			await BindAsync(
				NotificationChannelKind.MaxBot,
				userId,
				uow => _messengerBindingService.BindByTokenAsync(
					uow,
					NotificationChannelKind.MaxBot,
					userId,
					token,
					_options.ConsentVersion,
					cancellationToken));
		}

		private async Task HandleMessageCreatedAsync(JsonElement update, CancellationToken cancellationToken)
		{
			if(!update.TryGetProperty("message", out var message))
			{
				return;
			}

			var userId = message.TryGetProperty("sender", out var sender) ? GetId(sender, "user_id") : null;

			if(userId is null || !message.TryGetProperty("body", out var body)
				|| !body.TryGetProperty("attachments", out var attachments)
				|| attachments.ValueKind != JsonValueKind.Array)
			{
				return;
			}

			foreach(var attachment in attachments.EnumerateArray())
			{
				if(GetString(attachment, "type") != "contact"
					|| !attachment.TryGetProperty("payload", out var payload)
					|| !payload.TryGetProperty("vcf_info", out var vcfInfo))
				{
					continue;
				}

				var phone = ExtractPhone(vcfInfo.GetString());

				if(phone is null)
				{
					continue;
				}

				await BindAsync(
					NotificationChannelKind.MaxBot,
					userId,
					uow => _messengerBindingService.BindByPhoneAsync(
						uow,
						NotificationChannelKind.MaxBot,
						userId,
						phone,
						_options.ConsentVersion,
						cancellationToken));
			}
		}

		private async Task BindAsync(
			NotificationChannelKind channelKind,
			string externalUserId,
			Func<IUnitOfWork, Task<MessengerBindingResult>> bindAction)
		{
			using var unitOfWork = _unitOfWorkFactory.CreateWithoutRoot(nameof(MaxWebhookController));

			var result = await bindAction(unitOfWork);

			if(result == MessengerBindingResult.Bound)
			{
				unitOfWork.Commit();
			}

			_logger.LogInformation(
				"MAX: привязка {Channel} для {ExternalUserId} завершилась результатом {Result}",
				channelKind,
				externalUserId,
				result);
		}

		private bool IsSecretValid()
		{
			if(string.IsNullOrWhiteSpace(_options.MaxSecret))
			{
				return true;
			}

			return Request.Headers.TryGetValue("X-Max-Bot-Api-Secret", out var headerValue)
				&& headerValue.ToString() == _options.MaxSecret;
		}

		private static string GetUserId(JsonElement update) =>
			update.TryGetProperty("user", out var user) ? GetId(user, "user_id") : null;

		private static string GetId(JsonElement element, string propertyName)
		{
			if(!element.TryGetProperty(propertyName, out var value))
			{
				return null;
			}

			return value.ValueKind == JsonValueKind.Number
				? value.GetInt64().ToString(CultureInfo.InvariantCulture)
				: value.ValueKind == JsonValueKind.String
					? value.GetString()
					: null;
		}

		private static string GetString(JsonElement element, string propertyName) =>
			element.TryGetProperty(propertyName, out var value) && value.ValueKind == JsonValueKind.String
				? value.GetString()
				: null;

		private static string ExtractPhone(string vcfInfo)
		{
			if(string.IsNullOrWhiteSpace(vcfInfo))
			{
				return null;
			}

			var match = _phoneFromVCardRegex.Match(vcfInfo.Replace("\\r\\n", "\n").Replace("\\n", "\n"));

			return match.Success
				? PhoneNumberNormalizer.Normalize(match.Groups[1].Value)
				: null;
		}
	}
}
