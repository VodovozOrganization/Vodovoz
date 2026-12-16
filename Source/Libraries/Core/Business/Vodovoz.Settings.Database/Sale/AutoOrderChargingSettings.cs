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
		private const string EnabledSettingName = "AutoOrderCharging.Enabled";
		private const string AttemptsTimelineSettingName = "AutoOrderCharging.AttemptsTimeline";
		private const string ResourceLockTimeoutSecondsSettingName = "AutoOrderCharging.ResourceLockTimeoutSeconds";

		private const string DefaultAttemptsTimeline = "D-2 11:00,D-2 18:00,D-1 09:00";
		private const int DefaultResourceLockTimeoutSeconds = 30;

		private readonly ISettingsController _settingsController;

		public AutoOrderChargingSettings(ISettingsController settingsController)
		{
			_settingsController = settingsController ?? throw new ArgumentNullException(nameof(settingsController));
		}

		/// <inheritdoc/>
		public bool IsEnabled =>
			_settingsController.ContainsSetting(EnabledSettingName)
			&& _settingsController.GetBoolValue(EnabledSettingName);

		/// <inheritdoc/>
		public string AttemptsTimeline
		{
			get
			{
				if(!_settingsController.ContainsSetting(AttemptsTimelineSettingName))
				{
					return DefaultAttemptsTimeline;
				}

				var value = _settingsController.GetStringValue(AttemptsTimelineSettingName);

				return string.IsNullOrWhiteSpace(value) ? DefaultAttemptsTimeline : value;
			}
		}

		/// <inheritdoc/>
		public int ResourceLockTimeoutSeconds
		{
			get
			{
				if(!_settingsController.ContainsSetting(ResourceLockTimeoutSecondsSettingName))
				{
					return DefaultResourceLockTimeoutSeconds;
				}

				var value = _settingsController.GetIntValue(ResourceLockTimeoutSecondsSettingName);

				return value > 0 ? value : DefaultResourceLockTimeoutSeconds;
			}
		}
	}
}
