using NHibernate.Criterion;
using QS.DomainModel.Entity;
using QS.DomainModel.UoW;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Vodovoz.Core.Domain.BasicHandbooks;
using Vodovoz.Core.Domain.Goods;
using Vodovoz.Core.Domain.Goods.NomenclaturesOnlineParameters;
using Vodovoz.Domain;
using Vodovoz.Domain.Goods;
using Vodovoz.EntityRepositories.Nodes;
using Vodovoz.Nodes;

namespace Vodovoz.EntityRepositories.Goods
{
	public interface INomenclatureRepository
	{
		QueryOver<Nomenclature> NomenclatureForProductMaterialsQuery();
		QueryOver<Nomenclature> NomenclatureEquipmentsQuery();
		QueryOver<Nomenclature> NomenclatureForSaleQuery();
		QueryOver<Nomenclature> NomenclatureByCategory(NomenclatureCategory category);

		/// <summary>
		/// Запрос номенклатур которые можно использовать на складе
		/// </summary>
		QueryOver<Nomenclature> NomenclatureOfGoodsOnlyQuery();
		QueryOver<Nomenclature> NomenclatureOfGoodsWithoutEmptyBottlesQuery();
		QueryOver<Nomenclature> NomenclatureWaterOnlyQuery();
		QueryOver<Nomenclature> NomenclatureEquipOnlyQuery();
		Nomenclature GetDefaultBottleNomenclature(IUnitOfWork uow);

		/// <summary>
		/// Возвращает идентификатор номенклатуры по умолчанию для бутылей
		/// </summary>
		/// <param name="uow">UnitOfWork</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Идентификатор</returns>
		Task<int?> GetDefaultBottleNomenclatureId(IUnitOfWork uow, CancellationToken cancellationToken);

		/// <summary>
		/// Возвращает список номенклатур, которые зависят от передаваемой номенклатуры.
		/// </summary>
		/// <returns>Список зависимых номенклатур.</returns>
		/// <param name="uow">uow - Unit of work</param>
		/// <param name="influentialNomenclature">influentialNomenclature - вляющая номенклатура</param>
		IList<Nomenclature> GetDependedNomenclatures(IUnitOfWork uow, Nomenclature influentialNomenclature);
		QueryOver<Nomenclature> NomenclatureOfItemsForService();
		QueryOver<Nomenclature> NomenclatureOfPartsForService();
		QueryOver<Nomenclature> NomenclatureOfServices();
		IList<Nomenclature> GetNomenclatureOfDefectiveGoods(IUnitOfWork uow);
		string GetNextCode1c(IUnitOfWork uow);
		QueryOver<Nomenclature> NomenclatureInGroupsQuery(int[] groupsIds);
		Nomenclature GetNomenclatureToAddWithMaster(IUnitOfWork uow);
		Nomenclature GetForfeitNomenclature(IUnitOfWork uow);

		#region Rent

		Nomenclature GetAvailableNonSerialEquipmentForRent(IUnitOfWork uow, EquipmentKind kind, IEnumerable<int> excludeNomenclatures);
		IList<NomenclatureForRentNode> GetAllNonSerialEquipmentForRent(IUnitOfWork uow, EquipmentKind kind);
		QueryOver<Nomenclature, Nomenclature> QueryAvailableNonSerialEquipmentForRent(EquipmentKind kind);

		#endregion
		
		IList<Nomenclature> GetNomenclatureWithPriceForMobileApp(IUnitOfWork uow, params MobileCatalog[] catalogs);

		/// <summary>
		/// Возврат словаря сертификатов для передаваемых номенклатур
		/// </summary>
		/// <returns>Словарь сертификатов</returns>
		/// <param name="uow">IUnitOfWork</param>
		/// <param name="nomenclatures">Список номенклатур</param>
		Dictionary<Nomenclature, IList<Certificate>> GetDictionaryWithCertificatesForNomenclatures(IUnitOfWork uow, Nomenclature[] nomenclatures);

		/// <summary>
		/// Возвращает Dictionary где: 
		/// key - id номенклатуры
		/// value - массив id картинок
		/// </summary>
		/// <returns>The nomenclature images identifiers.</returns>
		Dictionary<int, int[]> GetNomenclatureImagesIds(IUnitOfWork uow, params int[] nomenclatureIds);
		Nomenclature GetWaterSemiozerie(IUnitOfWork uow);
		Nomenclature GetWaterKislorodnaya(IUnitOfWork uow);
		Nomenclature GetWaterSnyatogorskaya(IUnitOfWork uow);
		Nomenclature GetWaterKislorodnayaDeluxe(IUnitOfWork uow);
		Nomenclature GetWaterStroika(IUnitOfWork uow);
		Nomenclature GetWaterRuchki(IUnitOfWork uow);
		Nomenclature GetFastDeliveryNomenclature(IUnitOfWork uow);
		Nomenclature GetMasterCallNomenclature(IUnitOfWork uow);
		/// <summary>
		/// Получение номенклатуры платной доставки
		/// </summary>
		/// <returns></returns>
		Nomenclature GetPaidDelivery(IUnitOfWork uow);
		/// <summary>
		/// Идентификатор для группы товаров, принадлежащей интернет-магазину
		/// </summary>
		int GetIdentifierOfOnlineShopGroup();
		decimal GetWaterPriceIncrement { get; }
		Nomenclature GetNomenclature(IUnitOfWork uow, int nomenclatureId);
		Task<IList<int>> Get19LWaterNomenclatureIds(
			IUnitOfWork uow,
			int[] siteNomenclaturesIds,
			CancellationToken cancellationToken
		);
		IEnumerable<INamedDomainObject> GetPromoSetsWithNomenclature(IUnitOfWork unitOfWork, int nomenclatureId, bool notArchive = true);

		/// <summary>
		/// Проверяет есть ли хоть один заказ с этой номенклатупой (OrderItem -> Nomenclature)
		/// </summary>
		/// <param name="unitOfWork">UoW</param>
		/// <param name="nomenclatureId">ID номенклатуры</param>
		/// <returns></returns>
		bool CheckAnyOrderWithNomenclature(IUnitOfWork unitOfWork, int nomenclatureId);

		/// <summary>
		/// Получение ноды с идентификатором и именем номенклатуры
		/// </summary>
		/// <param name="unitOfWork">unitOfWork</param>
		/// <param name="nomenclatureId">Идентификатор номенклатуры</param>
		/// <param name="notArchive">true - не архивнаяя, false - все</param>
		/// <returns></returns>
		INamedDomainObject GetNamedNomenclatureNode(
			IUnitOfWork unitOfWork,
			int nomenclatureId,
			bool notArchive = true
		);

		/// <summary>
		/// Доступность для продажи через ИПЗ
		/// </summary>
		/// <param name="uow">unit Of Work</param>
		/// <param name="nomenclatureId">Идентификатор номенклатуры</param>
		/// <param name="parameterType">Тип параметра</param>
		/// <returns>true - доступно, false - нет</returns>
		bool AvailableForSaleBySource(
			IUnitOfWork uow,
			int nomenclatureId,
			GoodsOnlineParameterType parameterType
		);
	}
}
