using System;
using MassTransit;
using NHibernate;

namespace Mindbox.Library.Services
{
	/// <summary>
	/// Настройка очереди синхронизации онлайн-заказов с Mindbox
	/// </summary>
	public sealed class MindboxOnlineOrderSyncConsumerDefinition
		: ConsumerDefinition<MindboxOnlineOrderSyncConsumer>
	{
		/// <summary>
		/// Создаёт описание очереди синхронизации
		/// </summary>
		public MindboxOnlineOrderSyncConsumerDefinition()
		{
			EndpointName = "mindbox-online-order-sync";
			ConcurrentMessageLimit = 1;
		}

		protected override void ConfigureConsumer(
			IReceiveEndpointConfigurator endpointConfigurator,
			IConsumerConfigurator<MindboxOnlineOrderSyncConsumer> consumerConfigurator)
		{
			endpointConfigurator.PrefetchCount = 1;

			endpointConfigurator.UseMessageRetry(retryConfigurator =>
			{
				retryConfigurator.Intervals(MindboxOnlineOrderSyncRetryPolicy.ShortRetryIntervals);
				retryConfigurator.Handle<MindboxTransientException>();
				retryConfigurator.Handle<StaleObjectStateException>();
				retryConfigurator.Ignore<OperationCanceledException>();
			});
		}
	}
}
