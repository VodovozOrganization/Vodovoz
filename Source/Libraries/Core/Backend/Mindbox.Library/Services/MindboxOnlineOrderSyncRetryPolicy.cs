using System;

namespace Mindbox.Library.Services
{
	/// <summary>
	/// Политика коротких повторов обработчика синхронизации онлайн-заказа с Mindbox
	/// </summary>
	public static class MindboxOnlineOrderSyncRetryPolicy
	{
		/// <summary>
		/// Интервалы коротких повторов в пределах обработчика
		/// </summary>
		public static readonly TimeSpan[] ShortRetryIntervals =
		{
			TimeSpan.FromSeconds(1),
			TimeSpan.FromSeconds(5)
		};

		/// <summary>
		/// Количество коротких повторов
		/// </summary>
		public static int MaxShortRetries => ShortRetryIntervals.Length;
	}
}
