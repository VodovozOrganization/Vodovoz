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
			bool isExcludedFromDocument,
			IEnumerable<TrueMarkAnyCode> childrenToUnlink,
			IEnumerable<string> reasons)
		{
			Code = code;
			IsUnfit = isUnfit;
			IsExcludedFromDocument = isExcludedFromDocument;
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
		public TrueMarkAggregateCodeKind Kind => GetKind(Code);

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
		public bool IsExcludedFromDocument { get; }

		/// <summary>
		/// Вложенные коды, которые по ЧЗ числятся вне агрегатного кода
		/// </summary>
		public IReadOnlyList<TrueMarkAnyCode> ChildrenToUnlink { get; }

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
		/// <returns>Результат сверки агрегатного кода</returns>
		public static TrueMarkAggregateCodeReconciliation Create(
			TrueMarkAnyCode aggregateCode,
			IReadOnlyDictionary<string, ProductInstanceStatus> aggregateCodeStatuses,
			IDictionary<string, EdoTaskItemTrueMarkStatus> itemsStatuses,
			IReadOnlyCollection<string> ourOrganizationInns)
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

			var key = GetTrueMarkCode(aggregateCode);
			var kindNameGenitive = aggregateCode.IsTrueMarkTransportCode ? "паллеты" : "упаковки";

			if(!aggregateCodeStatuses.TryGetValue(key, out var answer) || answer is null)
			{
				return Excluded(aggregateCode, "в ЧЗ нет данных");
			}

			if(answer.Status.HasValue && _unfitStatuses.Contains(answer.Status.Value))
			{
				return Unfit(aggregateCode, $"в ЧЗ статус {answer.Status}");
			}

			if(answer.Status != ProductInstanceStatusEnum.Introduced)
			{
				var statusName = answer.Status?.ToString() ?? "не распознан";

				return Excluded(aggregateCode, $"в ЧЗ статус {statusName}");
			}

			var composition = new HashSet<string>(answer.Childs ?? Enumerable.Empty<string>());
			var answerReasons = new List<string>();

			if(!composition.Any())
			{
				answerReasons.Add($"в ЧЗ нет состава {kindNameGenitive}");
			}

			if(string.IsNullOrWhiteSpace(answer.OwnerInn))
			{
				answerReasons.Add("в ЧЗ не указан владелец");
			}

			if(answerReasons.Any())
			{
				return Excluded(aggregateCode, answerReasons.ToArray());
			}

			var innerCodes = aggregateCode.GetInnerCodes();
			var innerCodeKeys = new HashSet<string>(innerCodes.Select(GetTrueMarkCode));
			var childrenToUnlink = new List<TrueMarkAnyCode>();
			var outsideReasons = new List<string>();
			var incompleteReasons = new List<string>();

			foreach(var innerCode in innerCodes)
			{
				var innerKey = GetTrueMarkCode(innerCode);

				if(composition.Contains(innerKey))
				{
					continue;
				}

				var innerAnswer = GetAnswer(innerCode, innerKey, aggregateCodeStatuses, itemsStatuses);

				if(innerAnswer != null && innerAnswer.ParentId != key)
				{
					childrenToUnlink.Add(innerCode);
					outsideReasons.Add($"в ЧЗ код {innerKey} числится вне {kindNameGenitive}");
					continue;
				}

				incompleteReasons.Add($"в ЧЗ нет данных о вложенном коде {innerKey}");
			}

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

			if(childrenToUnlink.Any() || incompleteReasons.Any() || mismatchReasons.Any())
			{
				return new TrueMarkAggregateCodeReconciliation(
					aggregateCode,
					false,
					incompleteReasons.Any() || mismatchReasons.Any(),
					childrenToUnlink,
					outsideReasons.Concat(incompleteReasons).Concat(mismatchReasons));
			}

			if(!ourOrganizationInns.Contains(answer.OwnerInn))
			{
				return Excluded(aggregateCode, "в ЧЗ принадлежит другой организации");
			}

			return new TrueMarkAggregateCodeReconciliation(
				aggregateCode,
				false,
				false,
				Array.Empty<TrueMarkAnyCode>(),
				Array.Empty<string>());
		}

		/// <summary>
		/// Вид агрегатного кода
		/// </summary>
		/// <param name="code">Групповой или транспортный код</param>
		/// <returns>Вид агрегатного кода</returns>
		public static TrueMarkAggregateCodeKind GetKind(TrueMarkAnyCode code) =>
			code.IsTrueMarkTransportCode ? TrueMarkAggregateCodeKind.Transport : TrueMarkAggregateCodeKind.Group;

		/// <summary>
		/// Собственный ответ ЧЗ по вложенному коду: у экземплярного - из статусов элементов задачи, у агрегатного - из ответа
		/// по агрегатным кодам
		/// </summary>
		private static ProductInstanceStatus GetAnswer(
			TrueMarkAnyCode innerCode,
			string innerKey,
			IReadOnlyDictionary<string, ProductInstanceStatus> aggregateCodeStatuses,
			IDictionary<string, EdoTaskItemTrueMarkStatus> itemsStatuses)
		{
			if(innerCode.IsTrueMarkIdentificationCode)
			{
				return itemsStatuses.TryGetValue(innerKey, out var itemStatus) ? itemStatus?.ProductInstanceStatus : null;
			}

			return aggregateCodeStatuses.TryGetValue(innerKey, out var answer) ? answer : null;
		}

		private static TrueMarkAggregateCodeReconciliation Unfit(TrueMarkAnyCode aggregateCode, params string[] reasons) =>
			new TrueMarkAggregateCodeReconciliation(aggregateCode, true, false, Array.Empty<TrueMarkAnyCode>(), reasons);

		private static TrueMarkAggregateCodeReconciliation Excluded(TrueMarkAnyCode aggregateCode, params string[] reasons) =>
			new TrueMarkAggregateCodeReconciliation(aggregateCode, false, true, Array.Empty<TrueMarkAnyCode>(), reasons);
	}
}
