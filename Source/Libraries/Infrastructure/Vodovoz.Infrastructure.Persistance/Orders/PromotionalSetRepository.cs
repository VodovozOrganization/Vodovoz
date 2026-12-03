using System;
using System.Collections.Generic;
using System.Linq;
using NHibernate;
using NHibernate.Criterion;
using NHibernate.Dialect.Function;
using NHibernate.SqlCommand;
using NHibernate.Transform;
using NHibernate.Util;
using QS.BusinessCommon.Domain;
using QS.DomainModel.UoW;
using QS.Project.DB;
using Vodovoz.Core.Domain.Goods.NomenclaturesOnlineParameters;
using Vodovoz.Domain.Client;
using Vodovoz.Domain.Goods;
using Vodovoz.Domain.Goods.PromotionalSetsOnlineParameters;
using Vodovoz.Domain.Orders;
using Vodovoz.EntityRepositories.Orders;
using VodovozBusiness.Domain.Orders;
using VodovozBusiness.Domain.Sale;
using VodovozBusiness.Nodes;
using VodovozOrder = Vodovoz.Domain.Orders.Order;

namespace Vodovoz.Infrastructure.Persistance.Orders
{
	internal sealed class PromotionalSetRepository : IPromotionalSetRepository
	{
		internal static Func<IUnitOfWork, ISaleSource, bool, Dictionary<int, int[]>> GetPromotionalSetsAndCorrespondingOrdersForDeliveryPointTestGap;
		
		/// <inheritdoc/>
		public Dictionary<int, int[]> GetPromotionalSetsAndCorrespondingOrdersForDeliveryPoint(
			IUnitOfWork uow, ISaleSource saleSource, bool ignoreCurrentSource = false)
		{
			if(GetPromotionalSetsAndCorrespondingOrdersForDeliveryPointTestGap != null)
			{
				return GetPromotionalSetsAndCorrespondingOrdersForDeliveryPointTestGap(uow, saleSource, ignoreCurrentSource);
			}

			VodovozOrder ordersAlias = null;
			PromotionalSet promotionalSetAlias = null;
			DeliveryPoint deliveryPointAlias = null;

			var dp = saleSource.DeliveryPoint;
			int oId;

			if(!ignoreCurrentSource || !(saleSource is VodovozOrder))
			{
				oId = -1;
			}
			else
			{
				oId = saleSource.Id;
			}

			var subQuerySimilarDP = QueryOver.Of(() => deliveryPointAlias)
			   .Where(p => p.City == dp.City)
			   .Where(p => p.Street == dp.Street)
			   .Where(p => p.Building == dp.Building)
			   .Where(p => p.Room == dp.Room)
			   .Select(Projections.Property(() => deliveryPointAlias.Id))
			   ;

			var result = uow.Session.QueryOver(() => promotionalSetAlias)
				.JoinAlias(() => promotionalSetAlias.Orders, () => ordersAlias)
				.JoinAlias(() => ordersAlias.DeliveryPoint, () => deliveryPointAlias)
				.Where(() => ordersAlias.Id != oId)
				.Where(() => ordersAlias.OrderStatus.IsIn(GetAcceptableStatuses()))
				.WithSubquery.WhereProperty(() => deliveryPointAlias.Id).In(subQuerySimilarDP)
				.SelectList(list => list.Select(() => promotionalSetAlias.Id)
					.Select(() => ordersAlias.Id))
				.List<object[]>()
				.GroupBy(x => (int)x[0])
				.ToDictionary(g => g.Key, g => g.Select(x => (int)x[1]).ToArray());
			return result;
		}

		public bool AddressHasAlreadyBeenUsedForPromoForNewClients(IUnitOfWork uow, DeliveryPoint deliveryPoint)
		{
			string building = GetBuildingNumber(deliveryPoint.Building);

			VodovozOrder ordersAlias = null;
			DeliveryPoint deliveryPointAlias = null;
			PromotionalSet promotionalSetAlias = null;

			var result = uow.Session.QueryOver(() => ordersAlias)
				.JoinAlias(() => ordersAlias.DeliveryPoint, () => deliveryPointAlias)
				.JoinAlias(() => ordersAlias.PromotionalSets, () => promotionalSetAlias)
				.Where(() => deliveryPointAlias.City.IsLike(deliveryPoint.City, MatchMode.Anywhere)
					&& deliveryPointAlias.Street.IsLike(deliveryPoint.Street, MatchMode.Anywhere)
					&& deliveryPointAlias.Building.IsLike(building, MatchMode.Anywhere)
					&& deliveryPointAlias.Room == deliveryPoint.Room
					&& promotionalSetAlias.PromotionalSetForNewClients
					&& ordersAlias.OrderStatus.IsIn(GetAcceptableStatuses())
					&& deliveryPointAlias.Id != deliveryPoint.Id)
				.List<VodovozOrder>();

			return result.Count != 0;
		}

		/// <inheritdoc/>
		public IEnumerable<OnlineOrderPromoSetNode> GetOnlineOrderPromoSetsData(IUnitOfWork uow, int onlineOrderId)
		{
			OnlineOrderPromoSet onlinePromoSetAlias = null;
			PromotionalSet promoSetAlias = null;
			DiscountReasonBase discountReasonAlias = null;
			OnlineOrderPromoSetNode resultAlias = null;
			
			var discountMoneyProjection = Projections.Sum(
				Projections.Conditional(
					Restrictions.Where(() => discountReasonAlias.ValueType == DiscountUnits.money),
					Projections.Property(() => discountReasonAlias.Value),
					Projections.SqlFunction(
						new SQLFunctionTemplate(NHibernateUtil.Decimal, "?1 * ?2 * ?3 / 100"),
						NHibernateUtil.Decimal,
						Projections.Property(() => onlinePromoSetAlias.Count),
						Projections.Property(() => onlinePromoSetAlias.Price),
						Projections.Property(() => discountReasonAlias.Value)
					)
				)
			);
			
			var query = uow.Session.QueryOver(() => onlinePromoSetAlias)
				.JoinAlias(() => onlinePromoSetAlias.PromoSet, () => promoSetAlias)
				.Left.JoinAlias(() => onlinePromoSetAlias.DiscountReasons, () => discountReasonAlias)
				.Where(() => onlinePromoSetAlias.OnlineOrder.Id == onlineOrderId)
				.SelectList(list => list
					.SelectGroup(() => onlinePromoSetAlias.Id).WithAlias(() => resultAlias.Id)
					.Select(() => promoSetAlias.Name).WithAlias(() => resultAlias.Name)
					.Select(() => onlinePromoSetAlias.Count).WithAlias(() => resultAlias.Count)
					.Select(() => onlinePromoSetAlias.Price).WithAlias(() => resultAlias.ReceivedPrice)
					.Select(discountMoneyProjection).WithAlias(() => resultAlias.ReceivedDiscountMoney)
					.Select(CustomProjections.GroupConcat(() => discountReasonAlias.Name)).WithAlias(() => resultAlias.DiscountReasonNames)
				)
				.TransformUsing(Transformers.AliasToBean<OnlineOrderPromoSetNode>());
			
			return query.List<OnlineOrderPromoSetNode>();
		}

		/// <inheritdoc/>
		public IEnumerable<OnlineOrderPromoSetItemNode> GetOnlineOrderPromoSetItemsData(IUnitOfWork uow, int onlineOrderId)
		{
			var itemsQuery =
				from onlinePromoSet in uow.Session.Query<OnlineOrderPromoSet>()
				join promoSet in uow.Session.Query<PromotionalSet>()
					on onlinePromoSet.PromoSet.Id equals promoSet.Id
				join promoSetItem in uow.Session.Query<PromotionalSetItem>()
					on promoSet.Id equals promoSetItem.PromoSet.Id
				join nomenclature in uow.Session.Query<Nomenclature>()
					on promoSetItem.Nomenclature.Id equals nomenclature.Id
				join nomenclatureUnit in uow.Session.Query<MeasurementUnits>()
					on nomenclature.Unit.Id equals nomenclatureUnit.Id
				join dependNomenclature in uow.Session.Query<Nomenclature>()
					on nomenclature.DependsOnNomenclature equals dependNomenclature into groupDependNomenclatures
				from dependNomenclature in groupDependNomenclatures.DefaultIfEmpty()
				where onlinePromoSet.OnlineOrder.Id == onlineOrderId

				let nomenclaturePrice =
					from price in uow.Session.Query<NomenclaturePrice>()
					where price.Nomenclature.Id == nomenclature.Id
						&& price.MinCount == 1
					select price.Price
				
				let dependNomenclaturePrice =
					from dependPrice in uow.Session.Query<NomenclaturePrice>()
					where dependPrice.Nomenclature.Id == dependNomenclature.Id
						&& dependPrice.MinCount == 1
					select dependPrice.Price

				select new OnlineOrderPromoSetItemNode
				{
					Id = promoSetItem.Id,
					OnlinePromoSetId = onlinePromoSet.Id,
					Name = nomenclature.Name,
					NomenclatureUnit = nomenclatureUnit.Digits,
					PromoSetsCount = onlinePromoSet.Count,
					Count = promoSetItem.Count,
					NomenclaturePrice = dependNomenclature != null ? dependNomenclaturePrice.FirstOrDefault() : nomenclaturePrice.FirstOrDefault()
				};
			
			return itemsQuery.ToList();
		}

		public bool HasPromoSetsForNewClients(IUnitOfWork uow, IEnumerable<int> promotionalSetIds)
		{
			return (
				from promoSet in uow.Session.Query<PromotionalSet>()
				where promotionalSetIds.Contains(promoSet.Id)
					&& promoSet.PromotionalSetForNewClients
				select promoSet.Id)
			.Any();
		}

		public bool AvailableForSaleBySource(IUnitOfWork uow, int promoSetId, GoodsOnlineParameterType parameterType)
		{
			var query = uow.Session.Query<PromotionalSetOnlineParameters>()
				.Where(np => np.PromotionalSet.Id == promoSetId)
				.Where(np => np.Type == parameterType)
				.Where(np => np.PromotionalSetOnlineAvailability == GoodsOnlineAvailability.ShowAndSale);
			
			return query.Any();
		}

		private string GetBuildingNumber(string building)
		{
			string buildingNumber = string.Empty;

			foreach(var ch in building)
			{
				if(char.IsDigit(ch))
				{
					buildingNumber += ch;
				}
				else
				{
					if(buildingNumber != string.Empty)
					{
						break;
					}
				}
			}

			return buildingNumber;
		}

		private static OrderStatus[] GetAcceptableStatuses()
		{
			return new[]
			{
				OrderStatus.Accepted,
				OrderStatus.InTravelList,
				OrderStatus.WaitForPayment,
				OrderStatus.OnLoading,
				OrderStatus.OnTheWay,
				OrderStatus.Shipped,
				OrderStatus.UnloadingOnStock,
				OrderStatus.Closed
			};
		}
	}
}
