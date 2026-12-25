using QS.DomainModel.UoW;
using Vodovoz.Domain.Notifications;

namespace Vodovoz.EntityRepositories.Notifications
{
	/// <summary>
	/// Одноразовые токены привязки клиентов к мессенджерам
	/// </summary>
	public interface IMessengerLinkTokenRepository
	{
		/// <summary>
		/// Токен по его значению
		/// </summary>
		MessengerLinkToken GetByToken(IUnitOfWork uow, string token);
	}
}
