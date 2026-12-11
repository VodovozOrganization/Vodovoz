using Edo.Contracts.Messages.Events;
using MassTransit;
using RabbitMQ.Client;

namespace Edo.Docflow.Consumers.Definitions
{
	/// <summary>
	/// Конфигурация консьюмера события отправки сформированного счета
	/// </summary>
	public class InformalOrderDocumentSendConsumerDefinition : ConsumerDefinition<InformalOrderDocumentSendConsumer>
	{
		public InformalOrderDocumentSendConsumerDefinition()
		{
			Endpoint(x => x.Name = "edo.informal-order-document-send.consumer.docflow");
		}

		protected override void ConfigureConsumer(IReceiveEndpointConfigurator endpointConfigurator,
			IConsumerConfigurator<InformalOrderDocumentSendConsumer> consumerConfigurator)
		{
			endpointConfigurator.ConfigureConsumeTopology = false;

			if(endpointConfigurator is IRabbitMqReceiveEndpointConfigurator rmq)
			{
				rmq.ExchangeType = ExchangeType.Fanout;
				rmq.Durable = true;
				rmq.Bind<InformalOrderDocumentSendEvent>();
			}
		}
	}
}
