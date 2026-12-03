using System.Collections.Generic;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.BasicHandbooks;
using Vodovoz.Core.Domain.Goods.NomenclaturesOnlineParameters;
using Vodovoz.Domain.Goods.Rent;
using Vodovoz.Nodes;

namespace Vodovoz.EntityRepositories.RentPackages
{
	public interface IRentPackageRepository
	{
		FreeRentPackage GetFreeRentPackage(IUnitOfWork uow, EquipmentKind equipmentKind);
		PaidRentPackage GetPaidRentPackage(IUnitOfWork uow, EquipmentKind equipmentKind);
		List<EquipmentKind> GetPaidRentEquipmentKinds(IUnitOfWork uow);
		
		/// <summary>
		/// Доступность для продажи через ИПЗ
		/// </summary>
		/// <param name="uow">unit Of Work</param>
		/// <param name="freeRentPackageId">Идентификатор бесплатного пакета аренды</param>
		/// <param name="parameterType">Тип параметра</param>
		/// <returns>true - доступно, false - нет</returns>
		bool AvailableForSaleFreeRentPackageBySource(IUnitOfWork uow, int freeRentPackageId, GoodsOnlineParameterType parameterType);
	}
}
