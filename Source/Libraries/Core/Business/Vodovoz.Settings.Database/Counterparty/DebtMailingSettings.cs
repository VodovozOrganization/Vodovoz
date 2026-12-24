using System;
using System.Collections.Generic;
using System.Globalization;
using Vodovoz.Settings.Counterparty;

namespace Vodovoz.Settings.Database.Counterparty
{
	/// <inheritdoc/>
	public class DebtMailingSettings : IDebtMailingSettings
	{
		private const string _parametersPrefix = "DebtMailing.";
		private const string _dateFormat = "yyyy-MM-dd";

		private readonly ISettingsController _settingsController;

		/// <summary>
		/// Создание настроек рассылок о задолженности
		/// </summary>
		/// <param name="settingsController">Контроллер настроек</param>
		public DebtMailingSettings(ISettingsController settingsController)
		{
			_settingsController = settingsController ?? throw new ArgumentNullException(nameof(settingsController));
		}

		/// <inheritdoc/>
		public DateTime AquaLineStartDate => GetDate($"{_parametersPrefix}AquaLineStartDate");

		private DateTime GetDate(string settingName)
		{
			string value;

			try
			{
				value = _settingsController.GetStringValue(settingName);
			}
			catch(KeyNotFoundException ex)
			{
				// Контроллер бросает это исключение, если строку удалили из базы, а срок хранения значения в памяти истёк
				throw new SettingException($"В базе данных не добавлена настройка ({settingName})", ex);
			}

			if(!DateTime.TryParseExact(value, _dateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
			{
				throw new SettingException(
					$"В базе данных настройка ({settingName}) имеет некорректное значение \"{value}\", ожидается дата в формате {_dateFormat}");
			}

			return date;
		}
	}
}
