using Edo.Common.Services;
using NSubstitute;
using QS.DomainModel.UoW;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Vodovoz.Core.Domain.Edo;

namespace Receipt.Dispatcher.Tests.Fixtures
{
	/// <summary>
	/// Подмена сервиса иерархии кодов
	/// </summary>
	public static class TrueMarkCodeHierarchyServiceFixture
	{
		/// <summary>
		/// Сервис, по которому ни коды, ни агрегатные коды в других заказах не использованы
		/// </summary>
		public static ITrueMarkCodeHierarchyService WithoutUsagesInOtherOrders()
		{
			var service = Substitute.For<ITrueMarkCodeHierarchyService>();

			service
				.GetCodesUsageInOtherOrdersAsync(
					Arg.Any<IUnitOfWork>(),
					Arg.Any<IEnumerable<TrueMarkIdentificationCode>>(),
					Arg.Any<IEnumerable<TrueMarkIdentificationCode>>(),
					Arg.Any<IReadOnlyCollection<int>>(),
					Arg.Any<CancellationToken>())
				.Returns(Task.FromResult(TrueMarkCodesUsageInOtherOrders.Empty));

			return service;
		}
	}
}
