using System;
using Vodovoz.Settings.Sale;

namespace Vodovoz.Settings.Database.Sale
{
	/// <summary>
	/// Настройки автоматического списания средств по автозаказам (ТЗ 5904).
	/// Регистрируется автоматически в AddDatabaseSingletonSettings (имя класса оканчивается на Settings,
	/// интерфейс = I + имя класса).
	/// </summary>
	public class AutoOrderChargingSettings : IAutoOrderChargingSettings
	{
		private const string _enabledSettingName = "AutoOrderCharging.Enabled";
		private const string _attemptsTimelineSettingName = "AutoOrderCharging.AttemptsTimeline";
		private const string _resourceLockTimeoutSecondsSettingName = "AutoOrderCharging.ResourceLockTimeoutSeconds";

		private const string _defaultAttemptsTimeline = "D-2 11:00,D-2 18:00,D-1 09:00";
		private const int _defaultResourceLockTimeoutSeconds = 30;

		private readonly ISettingsController _settingsController;

		public AutoOrderChargingSettings(ISettingsController settingsController)
		{
			_settingsController = settingsController ?? throw new ArgumentNullException(nameof(settingsController));
		}

		/// <inheritdoc/>
		public bool IsEnabled =>
			_settingsController.ContainsSetting(_enabledSettingName)
			&& _settingsController.GetBoolValue(_enabledSettingName);

		/// <inheritdoc/>
		public string AttemptsTimeline
		{
			get
			{
				if(!_settingsController.ContainsSetting(_attemptsTimelineSettingName))
				{
					return _defaultAttemptsTimeline;
				}

				var value = _settingsController.GetStringValue(_attemptsTimelineSettingName);

				return string.IsNullOrWhiteSpace(value) ? _defaultAttemptsTimeline : value;
			}
		}

		/// <inheritdoc/>
		public int ResourceLockTimeoutSeconds
		{
			get
			{
				if(!_settingsController.ContainsSetting(_resourceLockTimeoutSecondsSettingName))
				{
					return _defaultResourceLockTimeoutSeconds;
				}

				var value = _settingsController.GetIntValue(_resourceLockTimeoutSecondsSettingName);

				return value > 0 ? value : _defaultResourceLockTimeoutSeconds;
			}
		}
	}
}
