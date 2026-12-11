using System;

namespace BitrixNotificationsSend.Library.Options
{
	/// <summary>
	/// Настройки создания сделок по перемещениям
	/// </summary>
	public class MovementDocumentBitrixDealsOptions
	{
		/// <summary>
		/// Интервал проверки необходимости создания сделок по перемещениям
		/// </summary>
		public TimeSpan Interval { get; set; }
	}
}
