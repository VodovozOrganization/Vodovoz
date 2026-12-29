using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Mindbox.Library.Contracts
{
	public sealed class MindboxLoyaltyOrderResponseOrder
	{
		/// <summary>
		/// Статус обработки заказа в Mindbox
		/// </summary>
		[JsonPropertyName("processingStatus")]
		public string ProcessingStatus { get; set; }

		/// <summary>
		/// Идентификаторы сущности в Mindbox
		/// </summary>
		[JsonPropertyName("ids")]
		public MindboxLoyaltyOrderResponseOrderIds Ids { get; set; }

		/// <summary>
		/// Изменения по баллам
		/// </summary>
		[JsonPropertyName("bonusPointsChanges")]
		public List<MindboxAuthorizedCartBonusPointsChange> BonusPointsChanges { get; set; }
	}
}
