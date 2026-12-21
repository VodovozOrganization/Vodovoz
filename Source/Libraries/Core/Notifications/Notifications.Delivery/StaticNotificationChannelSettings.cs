using System;
using System.Collections.Generic;
using System.Linq;

namespace Notifications.Delivery
{
	/// <summary>
	/// Настройки каскада с заранее заданным порядком каналов по типу сообщения.
	/// Используется в тестах и как значение по умолчанию, пока порядок не вынесен в настройки БД.
	/// </summary>
	public sealed class StaticNotificationChannelSettings : INotificationChannelSettings
	{
		private readonly IReadOnlyDictionary<NotificationMessageType, IReadOnlyList<NotificationChannelKind>> _channelOrders;

		/// <summary>
		/// Создаёт настройки с одинаковым порядком каналов для всех типов сообщений
		/// </summary>
		/// <param name="channelOrder">Порядок включённых каналов</param>
		/// <param name="maxAttemptsPerChannel">Сколько раз пробуем один канал</param>
		public StaticNotificationChannelSettings(
			IEnumerable<NotificationChannelKind> channelOrder,
			int maxAttemptsPerChannel = 2)
			: this(
				Enum.GetValues(typeof(NotificationMessageType))
					.Cast<NotificationMessageType>()
					.ToDictionary(type => type, type => channelOrder),
				maxAttemptsPerChannel)
		{
		}

		/// <summary>
		/// Создаёт настройки с отдельным порядком каналов для каждого типа сообщения
		/// </summary>
		/// <param name="channelOrders">Порядок каналов по типу сообщения</param>
		/// <param name="maxAttemptsPerChannel">Сколько раз пробуем один канал</param>
		public StaticNotificationChannelSettings(
			IReadOnlyDictionary<NotificationMessageType, IEnumerable<NotificationChannelKind>> channelOrders,
			int maxAttemptsPerChannel = 2)
		{
			if(channelOrders is null)
			{
				throw new ArgumentNullException(nameof(channelOrders));
			}

			if(maxAttemptsPerChannel < 1)
			{
				throw new ArgumentOutOfRangeException(
					nameof(maxAttemptsPerChannel),
					"Число попыток на канал должно быть не меньше одной");
			}

			var orders = new Dictionary<NotificationMessageType, IReadOnlyList<NotificationChannelKind>>();

			foreach(var pair in channelOrders)
			{
				if(pair.Value is null)
				{
					throw new ArgumentNullException(nameof(channelOrders), $"Не задан порядок каналов для {pair.Key}");
				}

				var order = pair.Value.ToList();

				var duplicates = order
					.GroupBy(kind => kind)
					.Where(group => group.Count() > 1)
					.Select(group => group.Key)
					.ToList();

				if(duplicates.Any())
				{
					throw new ArgumentException(
						$"Каналы не должны повторяться ({pair.Key}): {string.Join(", ", duplicates)}",
						nameof(channelOrders));
				}

				orders[pair.Key] = order;
			}

			_channelOrders = orders;
			MaxAttemptsPerChannel = maxAttemptsPerChannel;
		}

		/// <inheritdoc/>
		public IReadOnlyList<NotificationChannelKind> GetChannelOrder(NotificationMessageType messageType)
		{
			if(_channelOrders.TryGetValue(messageType, out var order))
			{
				return order;
			}

			return _channelOrders.TryGetValue(NotificationMessageType.Notification, out var defaultOrder)
				? defaultOrder
				: Array.Empty<NotificationChannelKind>();
		}

		/// <inheritdoc/>
		public int MaxAttemptsPerChannel { get; }

		/// <summary>
		/// Порядок каскадов по умолчанию: только каналы с публичным API.
		/// Пуш и MAX для бизнеса в него войдут, когда будут готовы.
		/// </summary>
		public static StaticNotificationChannelSettings Default() =>
			new StaticNotificationChannelSettings(
				new Dictionary<NotificationMessageType, IEnumerable<NotificationChannelKind>>
				{
					{
						NotificationMessageType.Notification,
						new[]
						{
							NotificationChannelKind.MaxBot,
							NotificationChannelKind.VkBot,
							NotificationChannelKind.TelegramBot,
							NotificationChannelKind.Sms
						}
					},
					{
						NotificationMessageType.OtpPhysical,
						new[]
						{
							NotificationChannelKind.MaxBot,
							NotificationChannelKind.VkBot,
							NotificationChannelKind.TelegramBot,
							NotificationChannelKind.TelegramGateway,
							NotificationChannelKind.Sms
						}
					},
					{
						NotificationMessageType.OtpLegal,
						new[]
						{
							NotificationChannelKind.Email
						}
					}
				});
	}
}
