namespace Vodovoz.Settings.OnlineOrders
{
	public interface IOnlineOrderCancellationReasonSettings
	{
		int GetDuplicateOnlineOrderCancellationReasonId { get; }

		int GetAwaitingClientCancellationReasonId { get; }
	}
}
