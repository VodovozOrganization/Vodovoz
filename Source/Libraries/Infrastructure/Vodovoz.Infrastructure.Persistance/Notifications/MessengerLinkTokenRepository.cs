using System.Linq;
using QS.DomainModel.UoW;
using Vodovoz.Domain.Notifications;
using Vodovoz.EntityRepositories.Notifications;

namespace Vodovoz.Infrastructure.Persistance.Notifications
{
	internal sealed class MessengerLinkTokenRepository : IMessengerLinkTokenRepository
	{
		/// <inheritdoc/>
		public MessengerLinkToken GetByToken(IUnitOfWork uow, string token) =>
			uow.Session.Query<MessengerLinkToken>()
				.Where(x => x.Token == token)
				.FirstOrDefault();
	}
}
