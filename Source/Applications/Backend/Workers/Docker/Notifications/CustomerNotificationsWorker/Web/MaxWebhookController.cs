using System;
using System.Globalization;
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
	/// Вебхук бота MAX: старт бота по deep-link, шаринг контакта и отписка
	/// </summary>
	[ApiController]
	[Route("webhooks/max")]
	public class MaxWebhookController : ControllerBase
	{
		private static readonly Regex _phoneFromVCardRegex =
			new Regex(@"TEL[^:]*:([+\d\s\-()]+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);

		private readonly IMessengerBindingService _messengerBindingService;
		private readonly IMessengerReplySender _replySender;
		private readonly IUnitOfWorkFactory _unitOfWorkFactory;
		private readonly ILogger<MaxWebhookController> _logger;
		private readonly MessengerWebhooksOptions _options;

		public MaxWebhookController(
			IMessengerBindingService messengerBindingService,
			IMessengerReplySender replySender,
			IUnitOfWorkFactory unitOfWorkFactory,
			ILogger<MaxWebhookController> logger,
			IOptions<MessengerWebhooksOptions> options)
		{
			_messengerBindingService = messengerBindingService
				?? throw new ArgumentNullException(nameof(messengerBindingService));
			_replySender = replySender ?? throw new ArgumentNullException(nameof(replySender));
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

			if(userId is null)
			{
				return;
			}

			if(HasActiveBinding(userId))
			{
				await ReplyAsync(userId, BotReplies.AlreadyRegistered, cancellationToken);

				return;
			}

			if(string.IsNullOrWhiteSpace(token))
			{
				await ReplyAsync(userId, BotReplies.StartWithoutLink, cancellationToken, requestContact: true);

				return;
			}

			await BindByTokenAsync(userId, token, cancellationToken);
		}

		private async Task HandleMessageCreatedAsync(JsonElement update, CancellationToken cancellationToken)
		{
			if(!update.TryGetProperty("message", out var message))
			{
				return;
			}

			var userId = message.TryGetProperty("sender", out var sender) ? GetId(sender, "user_id") : null;

			if(userId is null || IsBotSender(sender))
			{
				return;
			}

			var text = message.TryGetProperty("body", out var body) ? GetString(body, "text") : null;

			if(IsStopCommand(text))
			{
				await UnbindAsync(userId, cancellationToken);

				return;
			}

			if(HasActiveBinding(userId))
			{
				await ReplyAsync(userId, BotReplies.AlreadyRegistered, cancellationToken);

				return;
			}

			if(IsStartCommand(text))
			{
				await ReplyAsync(userId, BotReplies.StartWithoutLink, cancellationToken, requestContact: true);

				return;
			}

			if(!message.TryGetProperty("body", out body)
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

				await BindByPhoneAsync(userId, phone, cancellationToken);
			}
		}

		private async Task BindByTokenAsync(string userId, string token, CancellationToken cancellationToken)
		{
			MessengerBindingResult result;

			using(var unitOfWork = _unitOfWorkFactory.CreateWithoutRoot(nameof(MaxWebhookController)))
			{
				result = await _messengerBindingService.BindByTokenAsync(
					unitOfWork,
					NotificationChannelKind.MaxBot,
					userId,
					token,
					_options.ConsentVersion,
					cancellationToken);

				if(result == MessengerBindingResult.Bound)
				{
					unitOfWork.Commit();
				}
			}

			_logger.LogInformation(
				"MAX: привязка по ссылке для {ExternalUserId} завершилась результатом {Result}",
				userId,
				result);

			await ReplyAsync(userId, BotReplies.ForBindingResult(result), cancellationToken);
		}

		private async Task BindByPhoneAsync(string userId, string phone, CancellationToken cancellationToken)
		{
			MessengerBindingResult result;

			using(var unitOfWork = _unitOfWorkFactory.CreateWithoutRoot(nameof(MaxWebhookController)))
			{
				result = await _messengerBindingService.BindByPhoneAsync(
					unitOfWork,
					NotificationChannelKind.MaxBot,
					userId,
					phone,
					_options.ConsentVersion,
					cancellationToken);

				if(result == MessengerBindingResult.Bound)
				{
					unitOfWork.Commit();
				}
			}

			_logger.LogInformation(
				"MAX: привязка по номеру для {ExternalUserId} завершилась результатом {Result}",
				userId,
				result);

			await ReplyAsync(userId, BotReplies.ForBindingResult(result), cancellationToken);
		}

		private async Task UnbindAsync(string userId, CancellationToken cancellationToken)
		{
			using(var unitOfWork = _unitOfWorkFactory.CreateWithoutRoot(nameof(MaxWebhookController)))
			{
				await _messengerBindingService.UnbindAsync(
					unitOfWork,
					NotificationChannelKind.MaxBot,
					userId,
					cancellationToken);

				unitOfWork.Commit();
			}

			_logger.LogInformation("MAX: клиент {ExternalUserId} отписался от уведомлений", userId);

			await ReplyAsync(userId, BotReplies.Unsubscribed, cancellationToken);
		}

		private Task ReplyAsync(
			string userId,
			string text,
			CancellationToken cancellationToken,
			bool requestContact = false) =>
			_replySender.SendAsync(
				NotificationChannelKind.MaxBot,
				userId,
				text,
				cancellationToken,
				requestContact);

		private bool HasActiveBinding(string userId)
		{
			using(var unitOfWork = _unitOfWorkFactory.CreateWithoutRoot(nameof(MaxWebhookController)))
			{
				return _messengerBindingService.HasActiveBinding(
					unitOfWork,
					NotificationChannelKind.MaxBot,
					userId);
			}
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

		private static bool IsStopCommand(string text) =>
			text != null
			&& (text.Trim().Equals("/stop", StringComparison.OrdinalIgnoreCase)
				|| text.Trim().StartsWith("/stop ", StringComparison.OrdinalIgnoreCase));

		private static bool IsStartCommand(string text) =>
			text != null
			&& text.Trim().StartsWith("/start", StringComparison.OrdinalIgnoreCase);

		private static bool IsBotSender(JsonElement sender) =>
			sender.TryGetProperty("is_bot", out var isBot)
			&& isBot.ValueKind == JsonValueKind.True;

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
