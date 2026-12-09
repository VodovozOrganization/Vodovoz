using BitrixNotificationsSend.Contracts.Dto;
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Vodovoz.Core.Domain.Results;
using Vodovoz.Settings.Notifications;

namespace BitrixNotificationsSend.Client
{
	/// <inheritdoc/>
	public class MovementDocumentBitrixDealsClient : BitrixDealsClient, IMovementDocumentBitrixDealsClient
	{
		private const string _itemAddMethod = "crm.item.add";

		private readonly IBitrixNotificationsSendSettings _bitrixNotificationsSendSettings;

		/// <summary>
		/// Создание клиента сделок по документам перемещения
		/// </summary>
		/// <param name="httpClient">HTTP-клиент с адресом Битрикс24</param>
		/// <param name="bitrixNotificationsSendSettings">Настройки отправки уведомлений в Битрикс24</param>
		public MovementDocumentBitrixDealsClient(
			HttpClient httpClient,
			IBitrixNotificationsSendSettings bitrixNotificationsSendSettings)
			: base(httpClient, bitrixNotificationsSendSettings)
		{
			_bitrixNotificationsSendSettings = bitrixNotificationsSendSettings
				?? throw new ArgumentNullException(nameof(bitrixNotificationsSendSettings));
		}

		/// <inheritdoc/>
		protected override string DealsUser => _bitrixNotificationsSendSettings.MovementDocumentDealsUser;

		/// <inheritdoc/>
		protected override string DealsToken => _bitrixNotificationsSendSettings.MovementDocumentDealsToken;

		/// <inheritdoc/>
		public async Task<Result<BitrixBatchResult>> SendMovementDocumentDeals(
			IEnumerable<MovementDocumentDealDto> movementDocumentDeals,
			CancellationToken cancellationToken)
		{
			var commands = new Dictionary<string, string>();

			foreach(var movementDocumentDeal in movementDocumentDeals)
			{
				commands.Add(
					movementDocumentDeal.DealCommandKey,
					BitrixCommandBuilder.CreateCommand(
						_itemAddMethod,
						movementDocumentDeal,
						$"entityTypeId={movementDocumentDeal.EntityTypeId}"));
			}

			return await SendBatch(commands, cancellationToken);
		}
	}
}
