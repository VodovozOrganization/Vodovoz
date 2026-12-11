using System;
using System.Threading;
using System.Threading.Tasks;
using Edo.Contracts.Messages.Events;
using MassTransit;
using QS.DomainModel.UoW;
using TransactionalOutbox.MassTransit;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.Orders;

namespace EdoService.Library.Services
{
	/// <inheritdoc />
	public class BillEdoRequestSender : IBillEdoRequestSender
	{
		private readonly IUnitOfWorkFactory _uowFactory;
		private readonly IUnitOfWorkOutbox<IBus> _outbox;

		public BillEdoRequestSender(IUnitOfWorkFactory uowFactory, IUnitOfWorkOutbox<IBus> outbox)
		{
			_uowFactory = uowFactory ?? throw new ArgumentNullException(nameof(uowFactory));
			_outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
		}

		public async Task<int> SendAsync(
			InformalEdoRequest request,
			EdoRequestSource source,
			CancellationToken cancellationToken = default)
		{
			using(var uow = _uowFactory.CreateWithoutRoot("Создание заявки счета по ЭДО"))
			{
				return await SendAsync(uow, request, source, cancellationToken);
			}
		}

		public async Task<int> SendAsync(
			IUnitOfWork uow,
			InformalEdoRequest request,
			EdoRequestSource source,
			CancellationToken cancellationToken = default)
		{
			if(request == null)
			{
				throw new ArgumentNullException(nameof(request));
			}
			if(request.Task != null)
			{
				throw new ArgumentException("Заявка уже связана с задачей ЭДО", nameof(request));
			}
			if(request.SourceDocumentId == null || request.SourceDocumentId <= 0)
			{
				throw new ArgumentException("В заявке не указан документ для отправки", nameof(request));
			}

			request.Source = source;
			if(request.Order != null)
			{
				request.Order = uow.Session.Load<OrderEntity>(request.Order.Id);
			}

			await uow.SaveAsync(request, cancellationToken: cancellationToken);
			await _outbox.GetPublishEndpoint(uow).Publish(
				new InformalEdoRequestCreatedEvent { InformalRequestId = request.Id },
				cancellationToken);
			await uow.CommitAsync(cancellationToken);

			return request.Id;
		}
	}
}
