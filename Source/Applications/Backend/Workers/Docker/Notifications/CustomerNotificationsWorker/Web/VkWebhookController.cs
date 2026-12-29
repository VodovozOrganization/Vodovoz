using System;
using System.Globalization;
using System.Linq;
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
	/// Callback API сообщества ВКонтакте: подтверждение сервера, привязка по deep-link и отписка
	/// </summary>
	[ApiController]
	[Route("webhooks/vk")]
	public class VkWebhookController : ControllerBase
	{
		private readonly IMessengerBindingService _messengerBindingService;
		private readonly IMessengerReplySender _replySender;
		private readonly IUnitOfWorkFactory _unitOfWorkFactory;
		private readonly ILogger<VkWebhookController> _logger;
		private readonly MessengerWebhooksOptions _options;

		public VkWebhookController(
			IMessengerBindingService messengerBindingService,
			IMessengerReplySender replySender,
			IUnitOfWorkFactory unitOfWorkFactory,
			ILogger<VkWebhookController> logger,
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

				case "message_deny":
					await HandleMessageDenyAsync(body, cancellationToken);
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

			var peerId = GetId(message, "peer_id") ?? userId;
			var text = GetString(message, "text");

			if(IsStopCommand(text))
			{
				await UnbindAsync(userId, peerId, cancellationToken);

				return;
			}

			if(HasActiveBinding(userId))
			{
				await ReplyAsync(peerId, BotReplies.AlreadyRegistered, cancellationToken);

				return;
			}

			var token = GetString(message, "ref");

			if(string.IsNullOrWhiteSpace(token))
			{
				token = ExtractTokenFromText(text);
			}

			if(string.IsNullOrWhiteSpace(token))
			{
				if(TryExtractPhone(text, out var phone))
				{
					await BindByPhoneAsync(userId, peerId, phone, cancellationToken);

					return;
				}

				// Приветствуем на любое сообщение без команды/номера: пользователь может
				// нажать кнопку «Начать» или просто написать текст вместо /start
				await ReplyAsync(peerId, BotReplies.StartWithoutLinkVk, cancellationToken);

				return;
			}

			await BindByTokenAsync(userId, peerId, token, cancellationToken);
		}

		private async Task HandleMessageDenyAsync(JsonElement body, CancellationToken cancellationToken)
		{
			if(!body.TryGetProperty("object", out var objectElement))
			{
				return;
			}

			var userId = GetId(objectElement, "user_id");

			if(userId is null)
			{
				return;
			}

			using(var unitOfWork = _unitOfWorkFactory.CreateWithoutRoot(nameof(VkWebhookController)))
			{
				await _messengerBindingService.UnbindAsync(
					unitOfWork,
					NotificationChannelKind.VkBot,
					userId,
					cancellationToken);

				unitOfWork.Commit();
			}

			_logger.LogInformation("ВКонтакте: пользователь {ExternalUserId} запретил сообщения от сообщества", userId);
		}

		private async Task BindByTokenAsync(
			string userId,
			string peerId,
			string token,
			CancellationToken cancellationToken)
		{
			MessengerBindingResult result;

			using(var unitOfWork = _unitOfWorkFactory.CreateWithoutRoot(nameof(VkWebhookController)))
			{
				result = await _messengerBindingService.BindByTokenAsync(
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
			}

			_logger.LogInformation(
				"ВКонтакте: привязка для {ExternalUserId} завершилась результатом {Result}",
				userId,
				result);

			await ReplyAsync(peerId, BotReplies.ForBindingResult(result), cancellationToken);
		}

		private async Task BindByPhoneAsync(
			string userId,
			string peerId,
			string phone,
			CancellationToken cancellationToken)
		{
			MessengerBindingResult result;

			using(var unitOfWork = _unitOfWorkFactory.CreateWithoutRoot(nameof(VkWebhookController)))
			{
				result = await _messengerBindingService.BindByPhoneAsync(
					unitOfWork,
					NotificationChannelKind.VkBot,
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
				"ВКонтакте: привязка по номеру для {ExternalUserId} завершилась результатом {Result}",
				userId,
				result);

			await ReplyAsync(peerId, BotReplies.ForBindingResult(result), cancellationToken);
		}

		private async Task UnbindAsync(string userId, string peerId, CancellationToken cancellationToken)
		{
			using(var unitOfWork = _unitOfWorkFactory.CreateWithoutRoot(nameof(VkWebhookController)))
			{
				await _messengerBindingService.UnbindAsync(
					unitOfWork,
					NotificationChannelKind.VkBot,
					userId,
					cancellationToken);

				unitOfWork.Commit();
			}

			_logger.LogInformation("ВКонтакте: клиент {ExternalUserId} отписался от уведомлений", userId);

			await ReplyAsync(peerId, BotReplies.Unsubscribed, cancellationToken);
		}

		private Task ReplyAsync(string peerId, string text, CancellationToken cancellationToken) =>
			_replySender.SendAsync(NotificationChannelKind.VkBot, peerId, text, cancellationToken);

		private bool HasActiveBinding(string userId)
		{
			using(var unitOfWork = _unitOfWorkFactory.CreateWithoutRoot(nameof(VkWebhookController)))
			{
				return _messengerBindingService.HasActiveBinding(
					unitOfWork,
					NotificationChannelKind.VkBot,
					userId);
			}
		}

		private bool IsSecretValid(JsonElement body)
		{
			if(string.IsNullOrWhiteSpace(_options.VkSecret))
			{
				return true;
			}

			return GetString(body, "secret") == _options.VkSecret;
		}

		private static bool IsStopCommand(string text) =>
			text != null && text.Trim().StartsWith("/stop", StringComparison.OrdinalIgnoreCase);

		private static bool IsStartCommand(string text) =>
			text != null && text.Trim().StartsWith("/start", StringComparison.OrdinalIgnoreCase);

		/// <summary>
		/// В сообщениях ВКонтакте нет кнопки шаринга телефона, поэтому для привязки
		/// принимаем номер, отправленный обычным текстом
		/// </summary>
		private static bool TryExtractPhone(string text, out string phone)
		{
			phone = null;

			if(string.IsNullOrWhiteSpace(text))
			{
				return false;
			}

			var trimmed = text.Trim();

			if(trimmed.Any(c => !(char.IsDigit(c) || c == '+' || c == ' ' || c == '-' || c == '(' || c == ')')))
			{
				return false;
			}

			var digits = new string(trimmed.Where(char.IsDigit).ToArray());

			if(digits.Length != 10 && !(digits.Length == 11 && (digits[0] == '7' || digits[0] == '8')))
			{
				return false;
			}

			phone = PhoneNumberNormalizer.Normalize(trimmed);

			return phone != null;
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
