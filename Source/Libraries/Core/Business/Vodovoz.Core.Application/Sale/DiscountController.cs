using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.Logging;
using Vodovoz.Core.Domain.Extensions;
using Vodovoz.Core.Domain.Goods;
using Vodovoz.Core.Domain.Interfaces;
using Vodovoz.Core.Domain.Results;
using Vodovoz.Core.Domain.Sale;
using Vodovoz.Domain.Goods;
using Vodovoz.Domain.Orders;
using Vodovoz.Errors.Orders;
using Vodovoz.Settings.Orders;
using VodovozBusiness.Controllers;
using VodovozBusiness.Domain.Orders;
using VodovozBusiness.Domain.Sale;

namespace Vodovoz.Core.Application.Sale
{
	public class DiscountController : IDiscountController
	{
		public DiscountController(
			ILogger<DiscountController> logger,
			IDiscountReasonSettings discountReasonSettings
			)
		{
			Logger = logger ?? throw new ArgumentNullException(nameof(logger));
			DiscountReasonSettings = discountReasonSettings ?? throw new ArgumentNullException(nameof(discountReasonSettings));
			PersonalDiscountReasonId = DiscountReasonSettings.PersonalDiscountReasonId;
		}

		protected ILogger<DiscountController> Logger { get; }
		protected IDiscountReasonSettings DiscountReasonSettings { get; }
		protected int PersonalDiscountReasonId { get; }

		/// <inheritdoc/>
		public Result IsApplicableDiscount(DiscountReasonBase addingDiscount, IApplicablePromotion saleItem)
		{
			if(addingDiscount is null)
			{
				throw new ArgumentNullException(nameof(addingDiscount));
			}

			//TODO-5696 проверить на остальных участниках, чтобы не ломало основную логику добавления скидки
			/*if(saleItem.DiscountReasons.Any(x => x.Id == addingDiscount.Id))
			{
				return Result.Failure(DiscountErrors.DiscountAlreadyApplied);
			}*/

			var isNotApplicableDiscount = CanApplyByType(addingDiscount, saleItem);

			if(isNotApplicableDiscount)
			{
				return Result.Failure(DiscountErrors.DiscountForItemNotAllowed);
			}
			
			return CanApplyDiscount(addingDiscount, saleItem);
		}

		/// <inheritdoc/>
		public virtual (decimal TotalDiscount, IDictionary<int, IDiscountNameAndAmount> DiscountDetails) CalculateTotalDiscountDetails(
			ICalculatingTotalMoneyDiscount saleItem
		)
		{
			if(saleItem is null)
			{
				throw new ArgumentNullException(
					nameof(saleItem),
					$"Продаваемая позиция должна реализовывать интерфейс {nameof(ICalculatingTotalMoneyDiscount)}");
			}
			
			var currentSumWithoutDiscount = saleItem.CurrentRawPrice;
			var discountAmounts = new Dictionary<int, IDiscountNameAndAmount>();
			var totalDiscountMoney = 0m;

			foreach(var discountReason in saleItem.DiscountReasons)
			{
				if(discountReason.Id == PersonalDiscountReasonId)
				{
					continue;
				}
				
				var discountMoney = CalculateMoneyDiscount(currentSumWithoutDiscount, discountReason);
				totalDiscountMoney += discountMoney;

				var discountAmount = CalculateDiscountAmount(currentSumWithoutDiscount, discountReason, discountMoney, ref totalDiscountMoney);
				discountAmounts.Add(discountAmount.Id, discountAmount);
			}

			if(saleItem.PersonalDiscount != null)
			{
				totalDiscountMoney += saleItem.PersonalDiscount.DiscountValue.DiscountMoney;
				
				var personalDiscountAmount = CalculateDiscountAmount(
					currentSumWithoutDiscount,
					saleItem.PersonalDiscount.DiscountReason,
					saleItem.PersonalDiscount.DiscountValue.DiscountMoney,
					ref totalDiscountMoney);
				
				discountAmounts.Add(personalDiscountAmount.Id, personalDiscountAmount);
			}

			return (totalDiscountMoney, discountAmounts);
		}
		
		/// <inheritdoc/>
		public virtual (decimal TotalDiscount, IDictionary<int, IDiscountNameAndAmount> DiscountDetails) CalculateTotalDiscountDetails(
			OnlineOrderPromoSet onlinePromoSet
		)
		{
			var currentSumWithoutDiscount = onlinePromoSet.Price * onlinePromoSet.Count;
			var discountAmounts = new Dictionary<int, IDiscountNameAndAmount>();
			var totalDiscountMoney = 0m;

			foreach(var discountReason in onlinePromoSet.DiscountReasons)
			{
				var discountMoney = CalculateMoneyDiscount(currentSumWithoutDiscount, discountReason);
				totalDiscountMoney += discountMoney;

				var discountAmount = CalculateDiscountAmount(currentSumWithoutDiscount, discountReason, discountMoney, ref totalDiscountMoney);
				discountAmounts.Add(discountAmount.Id, discountAmount);
			}

			return (totalDiscountMoney, discountAmounts);
		}
		
		/// <inheritdoc/>
		public virtual (decimal TotalDiscount, IDictionary<int, IDiscountNameAndAmount> DiscountDetails) CalculateTotalDiscountDetails(
			IEnumerable<PromotionalSetItem> promoSetItems,
			Queue<OrderItem> orderItemsQueue
		)
		{
			var discountAmounts = new Dictionary<int, IDiscountNameAndAmount>();
			var totalDiscountMoney = 0m;

			foreach(var promoSetItem in promoSetItems)
			{
				var orderItem = orderItemsQueue.Dequeue();
				var currentSum = orderItem.CurrentRawPrice;
				
				foreach(var discountReason in orderItem.DiscountReasons)
				{
					if(discountReason.Id == PersonalDiscountReasonId)
					{
						continue;
					}
					
					var discountReasonMoney = CalculateMoneyDiscount(currentSum, discountReason);
					totalDiscountMoney += discountReasonMoney;

					var discountAmount = CalculateDiscountAmount(currentSum, discountReason, discountReasonMoney, ref totalDiscountMoney);
					discountAmounts.Add(discountAmount.Id, discountAmount);
				}

				if(orderItem.PersonalDiscount != null)
				{
					totalDiscountMoney += orderItem.PersonalDiscount.DiscountValue.DiscountMoney;
				
					var personalDiscountAmount = CalculateDiscountAmount(
						currentSum,
						orderItem.PersonalDiscount.DiscountReason,
						orderItem.PersonalDiscount.DiscountValue.DiscountMoney,
						ref totalDiscountMoney);
				
					discountAmounts.Add(personalDiscountAmount.Id, personalDiscountAmount);
				}
			}

			return (totalDiscountMoney, discountAmounts);
		}

		protected decimal CalculateMoneyDiscount(
			decimal currentRawPrice,
			DiscountReasonBase discountReason
		)
		{
			if(discountReason.ValueType == DiscountUnits.money)
			{
				return discountReason.Value;
			}

			return currentRawPrice * discountReason.Value / 100m;
		}
		
		public decimal CalculateMoneyDiscount(
			decimal currentRawPrice,
			DiscountReasonBase discountReason,
			PersonalDiscount personalDiscount
		)
		{
			if(discountReason.Id == PersonalDiscountReasonId)
			{
				return personalDiscount != null
					? personalDiscount.DiscountValue.DiscountMoney
					: 0m;
			}

			return CalculateMoneyDiscount(currentRawPrice, discountReason);
		}

		/// <summary>
		/// Расчет итоговой скидки в деньгах по основаниям скидки, исключая персональную скидку
		/// </summary>
		/// <param name="saleItem">Продаваемая позиция</param>
		/// <returns>Скидка в деньгах</returns>
		protected virtual IDiscountValue CalculateTotalDiscountValueFromDiscountReasonsWithoutPersonalDiscount(
			ICalculatingTotalMoneyDiscount saleItem
		)
		{
			var currentPrice = saleItem.CurrentRawPrice;
			var tempDiscountValue = CalculateDiscountFromDiscountReasonsWithoutPersonalDiscount(saleItem);

			return CalculateTotal(tempDiscountValue, currentPrice);
		}

		private IDiscountValue CalculateDiscountFromDiscountReasonsWithoutPersonalDiscount(
			IDiscountReasons saleItem
		)
		{
			var percentDiscount = 0m;
			var moneyDiscount = 0m;
			var isDiscountMoney = false;

			foreach(var reason in saleItem.DiscountReasons)
			{
				if(reason.Id == PersonalDiscountReasonId)
				{
					continue;
				}
				
				if(reason.ValueType == DiscountUnits.money)
				{
					moneyDiscount += reason.Value;
					isDiscountMoney = true;
				}
				else
				{
					percentDiscount += reason.Value;
				}
			}

			return DiscountValue.Create(isDiscountMoney, percentDiscount, moneyDiscount);
		}
		
		private IDiscountValue CalculateDiscountFromDiscountReasonsWithPersonalDiscount(
			ICalculatingTotalMoneyDiscount saleItem
		)
		{
			var discountValue = DiscountValue.CreateZero();
			
			foreach(var reason in saleItem.DiscountReasons)
			{
				if(reason.Id == PersonalDiscountReasonId)
				{
					if(saleItem.PersonalDiscount is null)
					{
						throw new InvalidOperationException(
							"При наличии основания скидки Персональная скидка, сущность Персональной скидки не может быть пустой!");
					}

					var personalDiscountValue = saleItem.PersonalDiscount.DiscountValue;
					
					discountValue.AddDiscount(
						personalDiscountValue.IsDiscountMoney,
						personalDiscountValue.IsDiscountMoney ? personalDiscountValue.DiscountMoney : personalDiscountValue.Discount);
					continue;
				}
				
				discountValue.AddDiscount(reason.ValueType == DiscountUnits.money, reason.Value);
			}

			return discountValue;
		}
		
		private IDiscountValue CalculateTotal(
			IDiscountValue tempDiscountValue,
			decimal currentPrice)
		{
			if(tempDiscountValue.Discount < 0)
			{
				tempDiscountValue.SetDiscount(0m, false);
			}

			var discountFromPercent = currentPrice * (tempDiscountValue.Discount / 100);
			var totalDiscountMoney = discountFromPercent + tempDiscountValue.DiscountMoney;
			var totalDiscountPercent =
				currentPrice == 0m
					? 0m
					: 100 * totalDiscountMoney / currentPrice;

			return DiscountValue.Create(
				tempDiscountValue.IsDiscountMoney,
				totalDiscountPercent > 100 ? 100 : totalDiscountPercent,
				totalDiscountMoney > currentPrice ? currentPrice : totalDiscountMoney);
		}

		private bool CanApplyByType(DiscountReasonBase addingDiscount, IApplicablePromotion saleItem)
		{
			var notApplicableDiscounts = addingDiscount.DiscountApplicabilities
				.Where(x => x.UseDiscountType == UseDiscountType.NotApplicable)
				.ToList();

			return notApplicableDiscounts.Any(notApplicableDiscount =>
				(saleItem.IsFixedPrice && notApplicableDiscount.DiscountType == DiscountType.FixedPrice)
				|| saleItem.DiscountReasons.Any(discountReason =>
					(int)discountReason.DiscountReasonType == (int)notApplicableDiscount.DiscountType));
		}
		
		private IDiscountNameAndAmount CalculateDiscountAmount(
			decimal currentSum,
			DiscountReasonBase discountReason,
			decimal discountMoney,
			ref decimal totalDiscountMoney)
		{
			IDiscountNameAndAmount discountAmount;

			if(currentSum > totalDiscountMoney)
			{
				discountAmount = DiscountNameAndAmount.Create(discountReason.Id, discountReason.ToString(), discountMoney);
			}
			else
			{
				var difference = totalDiscountMoney - currentSum;
				discountAmount = DiscountNameAndAmount.Create(
					discountReason.Id,
					discountReason.ToString(),
					difference >= discountMoney ? 0m : discountMoney - difference);
				totalDiscountMoney = currentSum;
			}

			return discountAmount;
		}
		
		private Result CanApplyDiscount(DiscountReasonBase addingDiscount, IApplicablePromotion saleItem)
		{
			if(saleItem.Nomenclature is null && saleItem.PromoSet is null)
			{
				throw new InvalidOperationException("Что-то пошло не так! При применении скидки должна быть заполнена номенклатура или промонабор");
			}

			if(saleItem.CurrentRawPrice == 0)
			{
				return Result.Failure(DiscountErrors.ZeroSaleItemSum);
			}

			if(addingDiscount.DiscountReasonType != DiscountReasonType.Discount)
			{
				if(saleItem.PromoSet != null)
				{
					return CanApplyToPromoSet(saleItem.PromoSet.Id, addingDiscount.PromoSets.Select(x => x.Id).ToArray())
						.ToResult(DiscountErrors.DiscountForItemNotAllowed);
				}
			}

			if(saleItem.Nomenclature is null)
			{
				throw new InvalidOperationException(
					"Что-то пошло не так или в онлайн заказе на промонабор прилетела обычная скидка!" +
					" При применении скидки должна быть заполнена номенклатура, если это не промонабор");
			}

			return (
					CanApplyToNomenclature(saleItem.Nomenclature.Id, addingDiscount.Nomenclatures)
					|| CanApplyToNomenclatureCategory(saleItem.Nomenclature.Category, addingDiscount.NomenclatureCategories)
					|| CanApplyToProductGroup(saleItem.Nomenclature.ProductGroup, addingDiscount.ProductGroups))
				.ToResult(DiscountErrors.DiscountForItemNotAllowed);
		}

		/// <summary>
		/// Содержит ли основание скидки соответствующую категорию номенклатуры
		/// </summary>
		/// <param name="nomenclatureCategory">Категория номенклатуры</param>
		/// <param name="discountNomenclatureCategories">Список категорий номенклатур у основания скидки</param>
		/// <returns>true/false</returns>
		private bool CanApplyToNomenclatureCategory(
			NomenclatureCategory nomenclatureCategory,
			IEnumerable<DiscountReasonNomenclatureCategory> discountNomenclatureCategories
			)
		{
			return discountNomenclatureCategories.Any(x => x.NomenclatureCategory == nomenclatureCategory);
		}
		
		/// <summary>
		/// Содержит ли основание скидки ссылку на указанную номенклатуру
		/// </summary>
		/// <param name="nomenclatureId">Id номенклатуры</param>
		/// <param name="discountNomenclatures">Список номенклатур основания скидки</param>
		/// <returns>ture/false</returns>
		private bool CanApplyToNomenclature(int nomenclatureId, IEnumerable<Nomenclature> discountNomenclatures) =>
			discountNomenclatures.Any(n => n.Id == nomenclatureId);

		/// <summary>
		/// Содержит ли основание скидки в списке товарную группу строки заказа 
		/// </summary>
		/// <param name="itemProductGroup">Товарная группа строки заказа</param>
		/// <param name="discountProductGroups">Товарные группы основания скидки</param>
		/// <returns>true/false</returns>
		private bool CanApplyToProductGroup(ProductGroup itemProductGroup, IEnumerable<ProductGroup> discountProductGroups) =>
			itemProductGroup != null
			&& discountProductGroups.Any(discountProductGroup => CanApplyToProductGroup(itemProductGroup, discountProductGroup));
		
		/// <summary>
		/// Проверяет соответствие товарных групп у основания скидки и строки заказа,
		/// с обходом всех ее родительских групп
		/// </summary>
		/// <param name="itemProductGroup">Товарная группа строки заказа</param>
		/// <param name="discountProductGroup">Товарная группа основания скидки</param>
		/// <returns>true/false</returns>
		private bool CanApplyToProductGroup(ProductGroup itemProductGroup, ProductGroup discountProductGroup)
		{
			while(true)
			{
				if(itemProductGroup == discountProductGroup)
				{
					return true;
				}

				if(itemProductGroup.Parent != null)
				{
					itemProductGroup = itemProductGroup.Parent;
					continue;
				}

				return false;
			}
		}
		
		private bool CanApplyToPromoSet(int? promoSetId, IEnumerable<int> promoSetIds)
		{
			return promoSetId.HasValue && promoSetIds.Any(id => promoSetId.Value == id);
		}
	}
}
