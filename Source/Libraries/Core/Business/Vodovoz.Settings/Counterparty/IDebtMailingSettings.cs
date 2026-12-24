using System;

namespace Vodovoz.Settings.Counterparty
{
	/// <summary>
	/// Настройки рассылок о задолженности
	/// </summary>
	public interface IDebtMailingSettings
	{
		/// <summary>
		/// Дата, с которой в работе с задолженностью учитывается организация Аква Лайн
		/// </summary>
		DateTime AquaLineStartDate { get; }
	}
}
