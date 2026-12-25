using Vodovoz.Services.Notifications;

namespace CustomerNotificationsWorker.Web
{
	/// <summary>
	/// Тексты ответов ботов клиенту
	/// </summary>
	public static class BotReplies
	{
		public const string BindingSuccess =
			"Номер зарегистрирован. Теперь уведомления будут приходить сюда.";

		public const string AlreadyRegistered =
			"Номер уже зарегистрирован. Уведомления уже приходят сюда.";

		public const string LinkInvalid =
			"Ссылка уже не действует. Откройте новую ссылку из SMS или запросите её в личном кабинете.";

		public const string PhoneNotFound =
			"Клиент с таким номером не найден. Проверьте номер или обратитесь в поддержку.";

		public const string StartWithoutLink =
			"Здравствуйте! Чтобы подключить уведомления, нажмите «Поделиться номером» или откройте ссылку из SMS.";

		public const string StartWithoutLinkVk =
			"Здравствуйте! Чтобы подключить уведомления, отправьте свой номер телефона сообщением, например +7 999 123-45-67.";

		public const string StartWithBrokenLink =
			"Не получилось подключить уведомления: ссылка недействительна или уже использована.";

		public const string Unsubscribed =
			"Вы отписались от уведомлений. Чтобы подключить их снова, откройте ссылку из SMS.";

		public const string UnknownCommand =
			"Я присылаю уведомления о заказах. Чтобы подключить их, откройте ссылку из SMS, /stop — отписаться.";

		/// <summary>
		/// Подбирает текст ответа по результату привязки
		/// </summary>
		public static string ForBindingResult(MessengerBindingResult result)
		{
			switch(result)
			{
				case MessengerBindingResult.Bound:
					return BindingSuccess;
				case MessengerBindingResult.UnknownToken:
				case MessengerBindingResult.TokenExpired:
					return LinkInvalid;
				case MessengerBindingResult.PhoneNotFound:
					return PhoneNotFound;
				default:
					return StartWithBrokenLink;
			}
		}
	}
}
