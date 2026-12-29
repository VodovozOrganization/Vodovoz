using System;
using System.Collections.Generic;
using Notifications.Delivery;
using Vodovoz.Services;

namespace Vodovoz.Settings.Database.Notifications
{
	/// <summary>
	/// Настройки каскадной доставки уведомлений из базы настроек
	/// </summary>
	public class NotificationCascadeSettings : INotificationCascadeSettings
	{
		private const string _maxAttemptsSettingName = "notification_cascade_max_attempts_per_channel";
		private const int _defaultMaxAttemptsPerChannel = 2;

		/// <summary>
		/// Ключи base_parameters с порядком каналов для каждого типа сообщения
		/// </summary>
		private static readonly Dictionary<NotificationMessageType, string> _channelOrderSettingNames =
			new Dictionary<NotificationMessageType, string>
			{
				{ NotificationMessageType.Notification, "notification_channels_order" },
				{ NotificationMessageType.OtpPhysical, "notification_channels_order_otp_physical" },
				{ NotificationMessageType.OtpLegal, "notification_channels_order_otp_legal" }
			};

		private readonly ISettingsController _settingsController;

		public NotificationCascadeSettings(ISettingsController settingsController)
		{
			_settingsController = settingsController ?? throw new ArgumentNullException(nameof(settingsController));
		}

		/// <summary>
		/// Порядок включённых каналов для типа сообщения. Формат настройки: список через запятую,
		/// например <c>MaxBot,VkBot,TelegramBot,Sms</c>. Неизвестные и повторяющиеся значения игнорируются.
		/// Если настройка не заполнена — используется порядок по умолчанию для этого типа.
		/// </summary>
		public IReadOnlyList<NotificationChannelKind> GetChannelOrder(NotificationMessageType messageType)
		{
			var defaultOrder = StaticNotificationChannelSettings.Default().GetChannelOrder(messageType);

			if(!_channelOrderSettingNames.TryGetValue(messageType, out var settingName)
				|| !_settingsController.ContainsSetting(settingName))
			{
				return defaultOrder;
			}

			var rawValue = _settingsController.GetStringValue(settingName);

			if(string.IsNullOrWhiteSpace(rawValue))
			{
				return defaultOrder;
			}

			var channelOrder = new List<NotificationChannelKind>();

			foreach(var part in rawValue.Split(new[] { ',', ';', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries))
			{
				if(!Enum.TryParse(part.Trim(), true, out NotificationChannelKind channelKind))
				{
					continue;
				}

				if(!channelOrder.Contains(channelKind))
				{
					channelOrder.Add(channelKind);
				}
			}

			return channelOrder;
		}

		/// <summary>
		/// Сколько раз пробуем один канал при временной ошибке до перехода к следующему
		/// </summary>
		public int MaxAttemptsPerChannel
		{
			get
			{
				if(!_settingsController.ContainsSetting(_maxAttemptsSettingName))
				{
					return _defaultMaxAttemptsPerChannel;
				}

				var value = _settingsController.GetIntValue(_maxAttemptsSettingName);

				return value > 0 ? value : _defaultMaxAttemptsPerChannel;
			}
		}
	}
}
