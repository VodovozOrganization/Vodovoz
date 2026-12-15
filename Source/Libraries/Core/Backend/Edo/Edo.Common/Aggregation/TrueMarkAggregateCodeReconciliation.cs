using System;
using System.Collections.Generic;
using System.Linq;
using TrueMark.Contracts;
using Vodovoz.Core.Domain.TrueMark;

namespace Edo.Common.Aggregation
{
	/// <summary>
	/// Результат сверки агрегатного кода с ЧЗ: статус, состав и владелец
	/// </summary>
	public class TrueMarkAggregateCodeReconciliation
	{
		private static readonly ProductInstanceStatusEnum[] _unfitStatuses =
		{
			ProductInstanceStatusEnum.Disaggregated,
			ProductInstanceStatusEnum.Disaggregation,
			ProductInstanceStatusEnum.Retired,
			ProductInstanceStatusEnum.Withdrawn,
			ProductInstanceStatusEnum.WrittenOff
		};

		private TrueMarkAggregateCodeReconciliation(
			TrueMarkAnyCode code,
			bool isUnfit,
			bool cannotBeSpecifiedWhole,
			IEnumerable<TrueMarkAnyCode> childrenToUnlink,
			IEnumerable<string> reasons)
		{
			Code = code;
			IsUnfit = isUnfit;
			CannotBeSpecifiedWhole = cannotBeSpecifiedWhole;
			ChildrenToUnlink = childrenToUnlink.ToList();
			Reasons = reasons.ToList();
		}

		/// <summary>
		/// Групповой или транспортный код
		/// </summary>
		public TrueMarkAnyCode Code { get; }

		/// <summary>
		/// Вид агрегатного кода
		/// </summary>
		public TrueMarkAggregateCodeKind Kind =>
			Code.IsTrueMarkTransportCode ? TrueMarkAggregateCodeKind.Transport : TrueMarkAggregateCodeKind.Group;

		/// <summary>
		/// Код для журнала и текстов: у группового кода - IdentificationCode, у транспортного - RawCode
		/// </summary>
		public string DisplayCode => GetTrueMarkCode(Code);

		/// <summary>
		/// ЧЗ подтвердил, что агрегатный код непригоден
		/// </summary>
		public bool IsUnfit { get; }

		/// <summary>
		/// Агрегатный код нельзя указать в документе целиком, его связи при этом не меняются
		/// </summary>
		public bool CannotBeSpecifiedWhole { get; }

		/// <summary>
		/// Вложенные коды, которые по ЧЗ числятся вне агрегатного кода
		/// </summary>
		public IReadOnlyList<TrueMarkAnyCode> ChildrenToUnlink { get; }

		/// <summary>
		/// Агрегатный код можно указать в документе целиком, не меняя его связи
		/// </summary>
		public bool CanBeSpecifiedWholeWithoutLinkChanges => !IsUnfit && !CannotBeSpecifiedWhole && !ChildrenToUnlink.Any();

		/// <summary>
		/// Все причины решения
		/// </summary>
		public IReadOnlyList<string> Reasons { get; }

		/// <summary>
		/// Причины одной строкой для журнала
		/// </summary>
		/// <returns>Причины через «; »</returns>
		public string ReasonsToString() => string.Join("; ", Reasons);

		/// <summary>
		/// Код, по которому ЧЗ отвечает о коде и указывает его в составе и родителе:
		/// у транспортного кода - RawCode, у группового и экземплярного - IdentificationCode
		/// </summary>
		/// <param name="code">Код</param>
		/// <returns>Код для ЧЗ</returns>
		public static string GetTrueMarkCode(TrueMarkAnyCode code)
		{
			if(code is null)
			{
				throw new ArgumentNullException(nameof(code));
			}

			return code.Match(
				transportCode => transportCode.RawCode,
				groupCode => groupCode.IdentificationCode,
				identificationCode => identificationCode.IdentificationCode);
		}

		/// <summary>
		/// Сверка агрегатного кода по ответу ЧЗ
		/// </summary>
		/// <param name="aggregateCode">Групповой или транспортный код</param>
		/// <param name="aggregateCodeStatuses">Ответ ЧЗ по агрегатным кодам по коду</param>
		/// <param name="itemsStatuses">Статусы кодов элементов задачи по коду; код без ответа ЧЗ доказательством не служит</param>
		/// <param name="ourOrganizationInns">ИНН наших организаций: владелец агрегатного кода - любая из них</param>
		/// <param name="isOwnerCheckedFirst">Владелец проверяется раньше состава</param>
		/// <returns>Результат сверки агрегатного кода</returns>
		public static TrueMarkAggregateCodeReconciliation Create(
			TrueMarkAnyCode aggregateCode,
			IReadOnlyDictionary<string, ProductInstanceStatus> aggregateCodeStatuses,
			IDictionary<string, EdoTaskItemTrueMarkStatus> itemsStatuses,
			IReadOnlyCollection<string> ourOrganizationInns,
			bool isOwnerCheckedFirst = false)
		{
			if(aggregateCode is null)
			{
				throw new ArgumentNullException(nameof(aggregateCode));
			}

			if(aggregateCode.IsTrueMarkIdentificationCode)
			{
				throw new ArgumentException("Агрегатным может быть только групповой или транспортный код", nameof(aggregateCode));
			}

			if(aggregateCodeStatuses is null)
			{
				throw new ArgumentNullException(nameof(aggregateCodeStatuses));
			}

			if(itemsStatuses is null)
			{
				throw new ArgumentNullException(nameof(itemsStatuses));
			}

			if(ourOrganizationInns is null)
			{
				throw new ArgumentNullException(nameof(ourOrganizationInns));
			}

			aggregateCodeStatuses.TryGetValue(GetTrueMarkCode(aggregateCode), out var answer);

			return CreateIfStatusIsUnsuitable(aggregateCode, answer)
				?? (isOwnerCheckedFirst ? CreateIfOwnerIsForeign(aggregateCode, answer, ourOrganizationInns) : null)
				?? CreateIfAnswerIsIncomplete(aggregateCode, answer)
				?? CreateIfCompositionDiffers(aggregateCode, answer, aggregateCodeStatuses, itemsStatuses)
				?? CreateIfOwnerIsForeign(aggregateCode, answer, ourOrganizationInns)
				?? new TrueMarkAggregateCodeReconciliation(
					aggregateCode,
					false,
					false,
					Array.Empty<TrueMarkAnyCode>(),
					Array.Empty<string>());
		}

		/// <summary>
		/// Результат сверки, если ответа ЧЗ нет или статус агрегатного кода не подходит, иначе null
		/// </summary>
		private static TrueMarkAggregateCodeReconciliation CreateIfStatusIsUnsuitable(
			TrueMarkAnyCode aggregateCode,
			ProductInstanceStatus answer)
		{
			if(answer is null)
			{
				return NotWhole(aggregateCode, "в ЧЗ нет данных");
			}

			if(answer.Status.HasValue && _unfitStatuses.Contains(answer.Status.Value))
			{
				return Unfit(aggregateCode, $"в ЧЗ статус {answer.Status}");
			}

			if(answer.Status != ProductInstanceStatusEnum.Introduced)
			{
				var statusName = answer.Status?.ToString() ?? "не распознан";

				return NotWhole(aggregateCode, $"в ЧЗ статус {statusName}");
			}

			return null;
		}

		/// <summary>
		/// Результат сверки, если ЧЗ указал владельцем агрегатного кода не нашу организацию, иначе null
		/// </summary>
		private static TrueMarkAggregateCodeReconciliation CreateIfOwnerIsForeign(
			TrueMarkAnyCode aggregateCode,
			ProductInstanceStatus answer,
			IReadOnlyCollection<string> ourOrganizationInns) =>
			string.IsNullOrWhiteSpace(answer.OwnerInn) || ourOrganizationInns.Contains(answer.OwnerInn)
				? null
				: NotWhole(aggregateCode, "в ЧЗ принадлежит другой организации");

		/// <summary>
		/// Результат сверки, если в ответе ЧЗ нет состава или владельца агрегатного кода, иначе null
		/// </summary>
		private static TrueMarkAggregateCodeReconciliation CreateIfAnswerIsIncomplete(
			TrueMarkAnyCode aggregateCode,
			ProductInstanceStatus answer)
		{
			var reasons = new List<string>();

			if(answer.Childs is null || !answer.Childs.Any())
			{
				reasons.Add($"в ЧЗ нет состава {GetKindNameGenitive(aggregateCode)}");
			}

			if(string.IsNullOrWhiteSpace(answer.OwnerInn))
			{
				reasons.Add("в ЧЗ не указан владелец");
			}

			return reasons.Any() ? NotWhole(aggregateCode, reasons.ToArray()) : null;
		}

		/// <summary>
		/// Результат сверки, если состав агрегатного кода в нашей базе и в ЧЗ различается, иначе null
		/// </summary>
		private static TrueMarkAggregateCodeReconciliation CreateIfCompositionDiffers(
			TrueMarkAnyCode aggregateCode,
			ProductInstanceStatus answer,
			IReadOnlyDictionary<string, ProductInstanceStatus> aggregateCodeStatuses,
			IDictionary<string, EdoTaskItemTrueMarkStatus> itemsStatuses)
		{
			var composition = new HashSet<string>(answer.Childs);
			var innerCodes = aggregateCode.GetInnerCodes();
			var innerCodeKeys = new HashSet<string>(innerCodes.Select(GetTrueMarkCode));

			var codesNotInComposition = innerCodes
				.Where(x => !composition.Contains(GetTrueMarkCode(x)))
				.ToLookup(x => IsOutsideAggregateCode(x, aggregateCode, aggregateCodeStatuses, itemsStatuses));

			var childrenToUnlink = codesNotInComposition[true].ToList();

			var outsideReasons = childrenToUnlink
				.Select(x => $"в ЧЗ код {GetTrueMarkCode(x)} числится вне {GetKindNameGenitive(aggregateCode)}");

			var incompleteReasons = codesNotInComposition[false]
				.Select(x => $"в ЧЗ нет данных о вложенном коде {GetTrueMarkCode(x)}")
				.ToList();

			var mismatchReasons = composition
				.Where(x => !innerCodeKeys.Contains(x))
				.Select(x => $"в ЧЗ в составе есть код {x}, которого нет в нашей базе")
				.ToList();

			if(innerCodes.Any() && childrenToUnlink.Count == innerCodes.Count)
			{
				return Unfit(
					aggregateCode,
					outsideReasons.Concat(mismatchReasons).Append("в ЧЗ в ней нет ни одного нашего кода").ToArray());
			}

			var cannotBeSpecifiedWhole = incompleteReasons.Any() || mismatchReasons.Any();

			if(!childrenToUnlink.Any() && !cannotBeSpecifiedWhole)
			{
				return null;
			}

			return new TrueMarkAggregateCodeReconciliation(
				aggregateCode,
				false,
				cannotBeSpecifiedWhole,
				childrenToUnlink,
				outsideReasons.Concat(incompleteReasons).Concat(mismatchReasons));
		}

		/// <summary>
		/// По ответу ЧЗ о самом вложенном коде он числится вне агрегатного кода
		/// </summary>
		private static bool IsOutsideAggregateCode(
			TrueMarkAnyCode innerCode,
			TrueMarkAnyCode aggregateCode,
			IReadOnlyDictionary<string, ProductInstanceStatus> aggregateCodeStatuses,
			IDictionary<string, EdoTaskItemTrueMarkStatus> itemsStatuses)
		{
			var innerKey = GetTrueMarkCode(innerCode);
			ProductInstanceStatus innerAnswer;

			if(innerCode.IsTrueMarkIdentificationCode)
			{
				itemsStatuses.TryGetValue(innerKey, out var itemStatus);
				innerAnswer = itemStatus?.ProductInstanceStatus;
			}
			else
			{
				aggregateCodeStatuses.TryGetValue(innerKey, out innerAnswer);
			}

			return innerAnswer != null && innerAnswer.ParentId != GetTrueMarkCode(aggregateCode);
		}

		private static string GetKindNameGenitive(TrueMarkAnyCode aggregateCode) =>
			aggregateCode.IsTrueMarkTransportCode ? "паллеты" : "упаковки";

		private static TrueMarkAggregateCodeReconciliation Unfit(TrueMarkAnyCode aggregateCode, params string[] reasons) =>
			new TrueMarkAggregateCodeReconciliation(aggregateCode, true, false, Array.Empty<TrueMarkAnyCode>(), reasons);

		private static TrueMarkAggregateCodeReconciliation NotWhole(TrueMarkAnyCode aggregateCode, params string[] reasons) =>
			new TrueMarkAggregateCodeReconciliation(aggregateCode, false, true, Array.Empty<TrueMarkAnyCode>(), reasons);
	}
}
