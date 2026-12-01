using System;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Common;

namespace Vodovoz.Core.Application.Common
{
	/// <inheritdoc/>
	public class UowDataContext : IUowDataContext
	{
		private UowDataContext(IUnitOfWork uow, object data)
		{
			Uow = uow ?? throw new ArgumentNullException(nameof(uow), $"Uow для {nameof(UowDataContext)} не может быть null");
			Data = data ?? throw new ArgumentNullException(nameof(data), $"Данные для {nameof(UowDataContext)} не могут быть пустыми");
		}

		/// <inheritdoc/>
		public IUnitOfWork Uow { get; }

		/// <inheritdoc/>
		public object Data { get; }

		public static UowDataContext Create(IUnitOfWork uow, object data) =>
			new UowDataContext(uow, data);
	}
}
