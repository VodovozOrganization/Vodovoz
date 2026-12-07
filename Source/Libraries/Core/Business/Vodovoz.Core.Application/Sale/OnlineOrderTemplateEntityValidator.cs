using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using Vodovoz.Core.Domain.Goods;
using Vodovoz.Core.Domain.Sale;
using VodovozBusiness.Domain.Sale;

namespace Vodovoz.Core.Application.Sale
{
	public class OnlineOrderTemplateEntityValidator
	{
		public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
		{
			var entity = validationContext.ObjectInstance;

			if(!(entity is OnlineOrderTemplateValidationEntity templateValidationEntity))
			{
				throw new InvalidOperationException(
					$"Для валидации шаблона автозаказа, он должен быть преобразован в {typeof(OnlineOrderTemplateValidationEntity)}");
			}

			if(!templateValidationEntity.SaleItems.Any()
				&& !templateValidationEntity.PromoSets.Any()
				&& !templateValidationEntity.FreeRentPackages.Any())
			{
				yield return new ValidationResult("В шаблоне должны находиться товары на продажу или промонаборы");
			}
			
			foreach (var validationResult in ValidateDeliveryPointAndCounterparty(templateValidationEntity))
			{
				yield return validationResult;
			}

			foreach (var validationResult1 in ValidateScheduleProperties(templateValidationEntity))
			{
				yield return validationResult1;
			}
			
			if(templateValidationEntity.ContactPhone is null)
			{
				yield return new ValidationResult("Номер для связи должен быть заполнен");
			}

			if(!templateValidationEntity.CallBeforeArrivalMinutes.HasValue)
			{
				yield return new ValidationResult("Номер для связи должен быть заполнен");
			}

			var hasWater = templateValidationEntity.SaleItems
				.Any(x => x.Nomenclature.Category == NomenclatureCategory.water
					&& x.Nomenclature.TareVolume == TareVolume.Vol19L);
			
			hasWater |= templateValidationEntity.PromoSets.Any(x =>
				x.PromoSet.PromotionalSetItems.Any(i => i.Nomenclature.Category == NomenclatureCategory.water
					&& i.Nomenclature.TareVolume == TareVolume.Vol19L));

			if(hasWater && !templateValidationEntity.BottlesReturn.HasValue)
			{
				yield return new ValidationResult("Необходимо указать планируемую тару на возврат");
			}

			if(templateValidationEntity.PaymentType == OnlineOrderTemplatePaymentType.Cash
				&& !templateValidationEntity.Trifle.HasValue)
			{
				yield return new ValidationResult("При наличной оплате необходимо указать сдачу с");
			}

			
		}

		public IEnumerable<ValidationResult> ValidateForItemAdding(ValidationContext validationContext)
		{
			var entity = validationContext.ObjectInstance;

			if(!(entity is OnlineOrderTemplateValidationEntity templateValidationEntity))
			{
				throw new InvalidOperationException(
					$"Для валидации шаблона автозаказа, он должен быть преобразован в {typeof(OnlineOrderTemplateValidationEntity)}");
			}

			foreach (var validationResult in ValidateDeliveryPointAndCounterparty(templateValidationEntity))
			{
				yield return validationResult;
			}

			foreach (var validationResult1 in ValidateScheduleProperties(templateValidationEntity))
			{
				yield return validationResult1;
			}
		}

		private IEnumerable<ValidationResult> ValidateDeliveryPointAndCounterparty(OnlineOrderTemplateValidationEntity templateValidationEntity)
		{
			if(templateValidationEntity.DeliveryPoint is null)
			{
				yield return new ValidationResult("Точка доставки должна быть заполнена");
			}
			else if(!templateValidationEntity.DeliveryPoint.IsActive)
			{
				yield return new ValidationResult("Точка доставки должна быть активной");
			}

			if(templateValidationEntity.Counterparty is null)
			{
				yield return new ValidationResult("Контрагент должен быть заполнен");
			}
			else if(templateValidationEntity.Counterparty.IsArchive)
			{
				yield return new ValidationResult("Контрагент должен быть активным(не архивным)");
			}
		}

		private IEnumerable<ValidationResult> ValidateScheduleProperties(OnlineOrderTemplateValidationEntity templateValidationEntity)
		{
			if(templateValidationEntity.DeliverySchedule is null)
			{
				yield return new ValidationResult("Интервал доставки должен быть заполнен");
			}
			else if(templateValidationEntity.DeliverySchedule.IsArchive)
			{
				yield return new ValidationResult("Интервал доставки должен быть активным(не архивным)");
			}
			
			if(templateValidationEntity.ScheduleType == TemplateDeliveryScheduleType.Weekly)
			{
				if(!templateValidationEntity.RepeatEveryWeeks.HasValue)
				{
					yield return new ValidationResult("Нужно указать периодичность");
				}
				
				if(!templateValidationEntity.Weekday.HasValue)
				{
					yield return new ValidationResult("Нужно указать день недели для доставки автозаказа");
				}
				
				if(!templateValidationEntity.FirstDeliveryTime.HasValue)
				{
					yield return new ValidationResult("Нужно указать первичную дату доставки ");
				}
				
				if(!templateValidationEntity.FirstDeliveryTime.HasValue)
				{
					yield return new ValidationResult("Нужно указать первичную дату доставки ");
				}
				else if(
					templateValidationEntity.Id == 0
					&& templateValidationEntity.FirstDeliveryTime < DateTime.Today)
				{
					yield return new ValidationResult("Нельзя устанавливать первичную дату доставки раньше сегодня");
				}
			}
			
			if(templateValidationEntity.ScheduleType == TemplateDeliveryScheduleType.Monthly)
			{
				if(!templateValidationEntity.DayOfMonth.HasValue)
				{
					yield return new ValidationResult("Нужно указать число месяца для доставки автозаказа");
				}
			}
		}

		public static OnlineOrderTemplateEntityValidator Create() => new OnlineOrderTemplateEntityValidator();
	}
}
