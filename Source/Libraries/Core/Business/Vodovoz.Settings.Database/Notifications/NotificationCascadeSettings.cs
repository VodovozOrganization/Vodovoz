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
		private const string _channelOrderSettingName = "notification_channels_order";
		private const string _maxAttemptsSettingName = "notification_cascade_max_attempts_per_channel";
		private const int _defaultMaxAttemptsPerChannel = 2;

		private readonly ISettingsController _settingsController;

		public NotificationCascadeSettings(ISettingsController settingsController)
		{
			_settingsController = settingsController ?? throw new ArgumentNullException(nameof(settingsController));
		}

		/// <summary>
		/// Порядок включённых каналов. Формат настройки: список через запятую,
		/// например <c>MaxBot,VkBot,TelegramBot,Sms</c>. Неизвестные и повторяющиеся значения игнорируются.
		/// Если настройка не заполнена — используется порядок по умолчанию из постановки задачи.
		/// </summary>
		public IReadOnlyList<NotificationChannelKind> GetChannelOrder()
		{
			if(!_settingsController.ContainsSetting(_channelOrderSettingName))
			{
				return StaticNotificationChannelSettings.Default().GetChannelOrder();
			}

			var rawValue = _settingsController.GetStringValue(_channelOrderSettingName);

			if(string.IsNullOrWhiteSpace(rawValue))
			{
				return StaticNotificationChannelSettings.Default().GetChannelOrder();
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
