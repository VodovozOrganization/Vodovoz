namespace Notifications.Delivery.Sms
{
	/// <summary>
	/// Настройки СМС-канала
	/// </summary>
	public sealed class SmsNotificationChannelOptions
	{
		/// <summary>
		/// Только для тестового стенда! Если включено, SMS отправляются только на номера,
		/// которые есть в messenger_accounts, независимо от is_active.
		/// </summary>
		public bool AllowOnlyMessengerAccountPhones { get; set; }
	}
}
