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
	/// Вебхук бота Telegram: старт по deep-link, шаринг контакта и отписка
	/// </summary>
	[ApiController]
	[Route("webhooks/telegram")]
	public class TelegramWebhookController : ControllerBase
	{
		private readonly IMessengerBindingService _messengerBindingService;
		private readonly IMessengerReplySender _replySender;
		private readonly IUnitOfWorkFactory _unitOfWorkFactory;
		private readonly ILogger<TelegramWebhookController> _logger;
		private readonly MessengerWebhooksOptions _options;

		public TelegramWebhookController(
			IMessengerBindingService messengerBindingService,
			IMessengerReplySender replySender,
			IUnitOfWorkFactory unitOfWorkFactory,
			ILogger<TelegramWebhookController> logger,
			IOptions<MessengerWebhooksOptions> options)
		{
			_messengerBindingService = messengerBindingService
				?? throw new ArgumentNullException(nameof(messengerBindingService));
			_replySender = replySender ?? throw new ArgumentNullException(nameof(replySender));
			_unitOfWorkFactory = unitOfWorkFactory ?? throw new ArgumentNullException(nameof(unitOfWorkFactory));
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_options = (options ?? throw new ArgumentNullException(nameof(options))).Value;
		}

		[HttpPost("{secret}")]
		public async Task<IActionResult> Receive(
			string secret,
			[FromBody] JsonElement body,
			CancellationToken cancellationToken)
		{
			if(!string.Equals(secret, _options.TelegramSecret, StringComparison.Ordinal))
			{
				return NotFound();
			}

			if(!body.TryGetProperty("message", out var message))
			{
				return Ok();
			}

			var chatId = GetChatId(message);

			if(chatId is null)
			{
				return Ok();
			}

			var text = message.TryGetProperty("text", out var textElement) && textElement.ValueKind == JsonValueKind.String
				? textElement.GetString()
				: null;

			if(IsStopCommand(text))
			{
				await UnbindAsync(chatId, cancellationToken);

				return Ok();
			}

			if(HasActiveBinding(chatId))
			{
				await ReplyAsync(chatId, BotReplies.AlreadyRegistered, cancellationToken);

				return Ok();
			}

			if(IsStartCommand(text))
			{
				var token = ExtractStartToken(text);

				if(string.IsNullOrWhiteSpace(token))
				{
					await ReplyAsync(chatId, BotReplies.StartWithoutLink, cancellationToken, requestContact: true);
				}
				else
				{
					await BindByTokenAsync(chatId, token, cancellationToken);
				}

				return Ok();
			}

			var phone = GetContactPhone(message);

			if(!string.IsNullOrWhiteSpace(phone))
			{
				await BindByPhoneAsync(chatId, phone, cancellationToken);
			}

			return Ok();
		}

		private async Task BindByTokenAsync(string chatId, string token, CancellationToken cancellationToken)
		{
			MessengerBindingResult result;

			using(var unitOfWork = _unitOfWorkFactory.CreateWithoutRoot(nameof(TelegramWebhookController)))
			{
				result = await _messengerBindingService.BindByTokenAsync(
					unitOfWork,
					NotificationChannelKind.TelegramBot,
					chatId,
					token,
					_options.ConsentVersion,
					cancellationToken);

				if(result == MessengerBindingResult.Bound)
				{
					unitOfWork.Commit();
				}
			}

			_logger.LogInformation(
				"Telegram: привязка для {ChatId} завершилась результатом {Result}",
				chatId,
				result);

			await ReplyAsync(chatId, BotReplies.ForBindingResult(result), cancellationToken);
		}

		private async Task BindByPhoneAsync(string chatId, string phone, CancellationToken cancellationToken)
		{
			MessengerBindingResult result;

			using(var unitOfWork = _unitOfWorkFactory.CreateWithoutRoot(nameof(TelegramWebhookController)))
			{
				result = await _messengerBindingService.BindByPhoneAsync(
					unitOfWork,
					NotificationChannelKind.TelegramBot,
					chatId,
					phone,
					_options.ConsentVersion,
					cancellationToken);

				if(result == MessengerBindingResult.Bound)
				{
					unitOfWork.Commit();
				}
			}

			_logger.LogInformation(
				"Telegram: привязка по номеру для {ChatId} завершилась результатом {Result}",
				chatId,
				result);

			await ReplyAsync(chatId, BotReplies.ForBindingResult(result), cancellationToken);
		}

		private async Task UnbindAsync(string chatId, CancellationToken cancellationToken)
		{
			using(var unitOfWork = _unitOfWorkFactory.CreateWithoutRoot(nameof(TelegramWebhookController)))
			{
				await _messengerBindingService.UnbindAsync(
					unitOfWork,
					NotificationChannelKind.TelegramBot,
					chatId,
					cancellationToken);

				unitOfWork.Commit();
			}

			_logger.LogInformation("Telegram: клиент {ChatId} отписался от уведомлений", chatId);

			await ReplyAsync(chatId, BotReplies.Unsubscribed, cancellationToken);
		}

		private Task ReplyAsync(
			string chatId,
			string text,
			CancellationToken cancellationToken,
			bool requestContact = false) =>
			_replySender.SendAsync(
				NotificationChannelKind.TelegramBot,
				chatId,
				text,
				cancellationToken,
				requestContact);

		private bool HasActiveBinding(string chatId)
		{
			using(var unitOfWork = _unitOfWorkFactory.CreateWithoutRoot(nameof(TelegramWebhookController)))
			{
				return _messengerBindingService.HasActiveBinding(
					unitOfWork,
					NotificationChannelKind.TelegramBot,
					chatId);
			}
		}

		private static bool IsStopCommand(string text) =>
			text != null && text.Trim().StartsWith("/stop", StringComparison.OrdinalIgnoreCase);

		private static bool IsStartCommand(string text) =>
			text != null && text.Trim().StartsWith("/start", StringComparison.OrdinalIgnoreCase);

		private static string ExtractStartToken(string text)
		{
			if(string.IsNullOrWhiteSpace(text))
			{
				return null;
			}

			var trimmed = text.Trim();

			if(!trimmed.StartsWith("/start", StringComparison.OrdinalIgnoreCase))
			{
				return null;
			}

			var payload = trimmed.Substring("/start".Length).Trim();

			// В группах команда приходит как /start@botname
			if(payload.StartsWith("@", StringComparison.Ordinal))
			{
				var spaceIndex = payload.IndexOf(' ');

				payload = spaceIndex < 0 ? string.Empty : payload.Substring(spaceIndex + 1).Trim();
			}

			return payload;
		}

		private static string GetContactPhone(JsonElement message) =>
			message.TryGetProperty("contact", out var contact)
				&& contact.TryGetProperty("phone_number", out var phone)
				&& phone.ValueKind == JsonValueKind.String
					? phone.GetString()
					: null;

		private static string GetChatId(JsonElement message)
		{
			if(!message.TryGetProperty("chat", out var chat)
				|| !chat.TryGetProperty("id", out var id))
			{
				return null;
			}

			return id.ValueKind switch
			{
				JsonValueKind.Number => id.GetInt64().ToString(CultureInfo.InvariantCulture),
				JsonValueKind.String => id.GetString(),
				_ => null
			};
		}
	}
}
