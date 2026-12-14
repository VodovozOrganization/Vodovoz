using System;
using System.Collections.Generic;
using System.Linq;

namespace Notifications.Delivery
{
	/// <summary>
	/// Настройки каскада с заранее заданным порядком каналов.
	/// Используется в тестах и как значение по умолчанию, пока порядок не вынесен в настройки БД.
	/// </summary>
	public sealed class StaticNotificationChannelSettings : INotificationChannelSettings
	{
		private readonly IReadOnlyList<NotificationChannelKind> _channelOrder;

		/// <summary>
		/// Создаёт настройки
		/// </summary>
		/// <param name="channelOrder">Порядок включённых каналов</param>
		/// <param name="maxAttemptsPerChannel">Сколько раз пробуем один канал</param>
		public StaticNotificationChannelSettings(
			IEnumerable<NotificationChannelKind> channelOrder,
			int maxAttemptsPerChannel = 2)
		{
			if(channelOrder is null)
			{
				throw new ArgumentNullException(nameof(channelOrder));
			}

			if(maxAttemptsPerChannel < 1)
			{
				throw new ArgumentOutOfRangeException(
					nameof(maxAttemptsPerChannel),
					"Число попыток на канал должно быть не меньше одной");
			}

			var order = channelOrder.ToList();

			var duplicates = order
				.GroupBy(kind => kind)
				.Where(group => group.Count() > 1)
				.Select(group => group.Key)
				.ToList();

			if(duplicates.Any())
			{
				throw new ArgumentException(
					$"Каналы не должны повторяться: {string.Join(", ", duplicates)}",
					nameof(channelOrder));
			}

			_channelOrder = order;
			MaxAttemptsPerChannel = maxAttemptsPerChannel;
		}

		/// <inheritdoc/>
		public IReadOnlyList<NotificationChannelKind> GetChannelOrder() => _channelOrder;

		/// <inheritdoc/>
		public int MaxAttemptsPerChannel { get; }

		/// <summary>
		/// Порядок каскада по умолчанию: каналы, у которых сейчас есть публичный API.
		/// VK Notify и MAX для бизнеса в него не входят: отправки по номеру телефона в их публичных API нет,
		/// включать их в настройках имеет смысл только после подключения закрытых API по договору.
		/// </summary>
		public static StaticNotificationChannelSettings Default() =>
			new StaticNotificationChannelSettings(
				new[]
				{
					NotificationChannelKind.MaxBot,
					NotificationChannelKind.VkBot,
					NotificationChannelKind.TelegramBot,
					NotificationChannelKind.Sms
				});
	}
}
