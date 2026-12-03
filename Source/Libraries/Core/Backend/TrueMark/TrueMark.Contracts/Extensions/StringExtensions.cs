using System.Collections.Generic;
using TrueMark.Contracts;

namespace TrueMark.Api.Extensions
{
	/// <summary>
	/// Расширение для конвертации строки в Enum
	/// </summary>
	public static class ProductInstanceStatusEnumExtensions
	{
		/// <summary>
		/// Конвертация строки в ProductInstanceStatusEnum
		/// </summary>
		/// <param name="statusString"></param>
		/// <returns></returns>
		public static ProductInstanceStatusEnum? ToProductInstanceStatusEnum(this string statusString)
		{
			switch(statusString)
			{
				case "EMITTED": return ProductInstanceStatusEnum.Emitted;
				case "APPLIED": return ProductInstanceStatusEnum.Applied;
				case "APPLIED_PAID": return ProductInstanceStatusEnum.AppliedPaid;
				case "INTRODUCED": return ProductInstanceStatusEnum.Introduced;
				case "WRITTEN_OFF": return ProductInstanceStatusEnum.WrittenOff;
				case "RETIRED": return ProductInstanceStatusEnum.Retired;
				case "WITHDRAWN": return ProductInstanceStatusEnum.Withdrawn;
				case "DISAGGREGATION": return ProductInstanceStatusEnum.Disaggregation;
				case "DISAGGREGATED": return ProductInstanceStatusEnum.Disaggregated;
				case "APPLIED_NOT_PAID": return ProductInstanceStatusEnum.AppliedNotPaid;
				default: return null;
			}
		}

		/// <summary>
		/// Конвертация товарной группы из ответа ЧЗ.
		/// </summary>
		/// <param name="productGroupString">Значение productGroup из ответа ЧЗ</param>
		/// <returns>Товарная группа или null</returns>
		public static TrueMarkProductGroup? ToProductGroupEnum(this string productGroupString)
		{
			switch(productGroupString)
			{
				case "water": return TrueMarkProductGroup.water;
				case "petfood": return TrueMarkProductGroup.petfood;
				case "softdrinks": return TrueMarkProductGroup.softdrinks;
				default: return null;
			}
		}

		/// <summary>
		/// Конвертация списка товарных групп из ответа ЧЗ: неизвестные значения и дубли пропускаются.
		/// </summary>
		/// <param name="productGroupsStrings">Значения productGroups из ответа ЧЗ</param>
		/// <returns>Список известных товарных групп</returns>
		public static IReadOnlyList<TrueMarkProductGroup> ToProductGroupsEnum(this IEnumerable<string> productGroupsStrings)
		{
			var result = new List<TrueMarkProductGroup>();

			if(productGroupsStrings == null)
			{
				return result;
			}

			foreach(var productGroupString in productGroupsStrings)
			{
				var productGroup = productGroupString.ToProductGroupEnum();

				if(productGroup.HasValue && !result.Contains(productGroup.Value))
				{
					result.Add(productGroup.Value);
				}
			}

			return result;
		}
	}
}
