using QS.DomainModel.UoW;

namespace Vodovoz.Core.Domain.Common
{
	/// <summary>
	/// Общий интерфейс для передачи в методы, содержащий аргументы и uow
	/// </summary>
	public interface IUowDataContext : IDataContext
	{
		/// <summary>
		/// Unit of work
		/// </summary>
		IUnitOfWork Uow { get; }
	}
}
