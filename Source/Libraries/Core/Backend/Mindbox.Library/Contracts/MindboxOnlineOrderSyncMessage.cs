using System;

namespace Mindbox.Library.Contracts
{
	/// <summary>
	/// Сообщение очереди синхронизации онлайн-заказа с Mindbox
	/// </summary>
	public sealed class MindboxOnlineOrderSyncMessage
	{
		/// <summary>
		/// Идентификатор онлайн-заказа ERP
		/// </summary>
		public int OnlineOrderId { get; set; }
		/// <summary>
		/// Идентификатор транзакции Mindbox
		/// </summary>
		public Guid TransactionId { get; set; }
	}
}
