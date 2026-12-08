using Microsoft.Extensions.Options;
using System;
using Vodovoz.Settings.Notifications;

namespace BitrixNotificationsSend.Library.Options
{
	public class ConfigureMovementDocumentBitrixDealsOptions : IConfigureOptions<MovementDocumentBitrixDealsOptions>
	{
		private readonly IBitrixNotificationsSendSettings _bitrixNotificationsSendSettings;

		public ConfigureMovementDocumentBitrixDealsOptions(IBitrixNotificationsSendSettings bitrixNotificationsSendSettings)
		{
			_bitrixNotificationsSendSettings = bitrixNotificationsSendSettings
				?? throw new ArgumentNullException(nameof(bitrixNotificationsSendSettings));
		}

		public void Configure(MovementDocumentBitrixDealsOptions options)
		{
			options.Interval = _bitrixNotificationsSendSettings.MovementDocumentDealsSendInterval;
		}
	}
}
