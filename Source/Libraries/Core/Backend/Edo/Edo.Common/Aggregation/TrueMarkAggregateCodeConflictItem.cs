using System;

namespace Edo.Common.Aggregation
{
	/// <summary>
	/// Конфликт агрегатного кода или причина решения по нему: сам код, его вид и причина
	/// </summary>
	public class TrueMarkAggregateCodeConflictItem
	{
		private TrueMarkAggregateCodeConflictItem(string aggregateCode, TrueMarkAggregateCodeKind kind, string reason)
		{
			DisplayCode = aggregateCode ?? throw new ArgumentNullException(nameof(aggregateCode));
			Kind = kind;
			Reason = reason;
		}

		/// <summary>
		/// Код для текстов: у группового кода - IdentificationCode, у транспортного - RawCode
		/// </summary>
		public string DisplayCode { get; }

		/// <summary>
		/// Вид агрегатного кода
		/// </summary>
		public TrueMarkAggregateCodeKind Kind { get; }

		/// <summary>
		/// Причина конфликта
		/// </summary>
		public string Reason { get; }

		/// <summary>
		/// Конфликт из-за недопустимого статуса агрегатного кода
		/// </summary>
		/// <param name="aggregateCode">Агрегатный код</param>
		/// <param name="kind">Вид агрегатного кода</param>
		/// <param name="trueMarkStatus">Статус агрегатного кода в ЧЗ</param>
		/// <returns>Конфликт агрегатного кода</returns>
		public static TrueMarkAggregateCodeConflictItem InvalidStatus(string aggregateCode, TrueMarkAggregateCodeKind kind, string trueMarkStatus) =>
			new TrueMarkAggregateCodeConflictItem(aggregateCode, kind, $"в ЧЗ статус {trueMarkStatus}");

		/// <summary>
		/// Конфликт агрегатного кода: вложенный код числится вне него
		/// </summary>
		/// <param name="aggregateCode">Агрегатный код</param>
		/// <param name="kind">Вид агрегатного кода</param>
		/// <param name="innerCode">Вложенный код</param>
		/// <returns>Конфликт агрегатного кода</returns>
		public static TrueMarkAggregateCodeConflictItem CodeOutside(string aggregateCode, TrueMarkAggregateCodeKind kind, string innerCode) =>
			new TrueMarkAggregateCodeConflictItem(aggregateCode, kind, $"в ЧЗ код {innerCode} числится вне {GetKindNameGenitive(kind)}");

		/// <summary>
		/// Конфликт агрегатного кода: в его составе нет ни одного нашего кода
		/// </summary>
		/// <param name="aggregateCode">Агрегатный код</param>
		/// <param name="kind">Вид агрегатного кода</param>
		/// <returns>Конфликт агрегатного кода</returns>
		public static TrueMarkAggregateCodeConflictItem WithoutOwnCodes(string aggregateCode, TrueMarkAggregateCodeKind kind) =>
			new TrueMarkAggregateCodeConflictItem(aggregateCode, kind, "в ЧЗ в ней нет ни одного нашего кода");

		/// <summary>
		/// Конфликт агрегатного кода: его состав не получен
		/// </summary>
		/// <param name="aggregateCode">Агрегатный код</param>
		/// <param name="kind">Вид агрегатного кода</param>
		/// <returns>Конфликт агрегатного кода</returns>
		public static TrueMarkAggregateCodeConflictItem WithoutComposition(string aggregateCode, TrueMarkAggregateCodeKind kind) =>
			new TrueMarkAggregateCodeConflictItem(aggregateCode, kind, $"в ЧЗ нет состава {GetKindNameGenitive(kind)}");

		/// <summary>
		/// Конфликт агрегатного кода: он принадлежит другой организации
		/// </summary>
		/// <param name="aggregateCode">Агрегатный код</param>
		/// <param name="kind">Вид агрегатного кода</param>
		/// <returns>Конфликт агрегатного кода</returns>
		public static TrueMarkAggregateCodeConflictItem OfAnotherOrganization(string aggregateCode, TrueMarkAggregateCodeKind kind) =>
			new TrueMarkAggregateCodeConflictItem(aggregateCode, kind, "в ЧЗ принадлежит другой организации");

		/// <summary>
		/// Конфликт агрегатного кода: он принадлежит другой нашей организации
		/// </summary>
		/// <param name="aggregateCode">Агрегатный код</param>
		/// <param name="kind">Вид агрегатного кода</param>
		/// <returns>Конфликт агрегатного кода</returns>
		public static TrueMarkAggregateCodeConflictItem OnOtherOurOrganization(string aggregateCode, TrueMarkAggregateCodeKind kind) =>
			new TrueMarkAggregateCodeConflictItem(aggregateCode, kind, "в ЧЗ числится на другой нашей организации");

		/// <summary>
		/// Конфликт агрегатного кода: в ответе ЧЗ нет данных о нём
		/// </summary>
		/// <param name="aggregateCode">Агрегатный код</param>
		/// <param name="kind">Вид агрегатного кода</param>
		/// <returns>Конфликт агрегатного кода</returns>
		public static TrueMarkAggregateCodeConflictItem NoData(string aggregateCode, TrueMarkAggregateCodeKind kind) =>
			new TrueMarkAggregateCodeConflictItem(aggregateCode, kind, "в ЧЗ нет данных");

		/// <summary>
		/// Конфликт агрегатного кода: в ответе ЧЗ не указан владелец
		/// </summary>
		/// <param name="aggregateCode">Агрегатный код</param>
		/// <param name="kind">Вид агрегатного кода</param>
		/// <returns>Конфликт агрегатного кода</returns>
		public static TrueMarkAggregateCodeConflictItem WithoutOwner(string aggregateCode, TrueMarkAggregateCodeKind kind) =>
			new TrueMarkAggregateCodeConflictItem(aggregateCode, kind, "в ЧЗ не указан владелец");

		/// <summary>
		/// Конфликт агрегатного кода: вложенного кода нет в составе по ЧЗ, а его собственных данных ЧЗ нет
		/// </summary>
		/// <param name="aggregateCode">Агрегатный код</param>
		/// <param name="kind">Вид агрегатного кода</param>
		/// <param name="innerCode">Вложенный код</param>
		/// <returns>Конфликт агрегатного кода</returns>
		public static TrueMarkAggregateCodeConflictItem InnerCodeWithoutData(string aggregateCode, TrueMarkAggregateCodeKind kind, string innerCode) =>
			new TrueMarkAggregateCodeConflictItem(aggregateCode, kind, $"в ЧЗ нет данных о вложенном коде {innerCode}");

		/// <summary>
		/// Конфликт агрегатного кода: в составе по ЧЗ есть код, которого нет среди вложенных кодов в нашей базе
		/// </summary>
		/// <param name="aggregateCode">Агрегатный код</param>
		/// <param name="kind">Вид агрегатного кода</param>
		/// <param name="innerCode">Код из состава по ЧЗ</param>
		/// <returns>Конфликт агрегатного кода</returns>
		public static TrueMarkAggregateCodeConflictItem UnknownCodeInComposition(string aggregateCode, TrueMarkAggregateCodeKind kind, string innerCode) =>
			new TrueMarkAggregateCodeConflictItem(aggregateCode, kind, $"в ЧЗ в составе есть код {innerCode}, которого нет в нашей базе");

		/// <summary>
		/// Описание конфликта
		/// </summary>
		/// <returns>Вид агрегатного кода, сам код и причина конфликта</returns>
		public override string ToString()
		{
			var kindName = Kind == TrueMarkAggregateCodeKind.Transport ? "Паллета" : "Упаковка";

			return $"{kindName} {DisplayCode}: {Reason}";
		}

		private static string GetKindNameGenitive(TrueMarkAggregateCodeKind kind) =>
			kind == TrueMarkAggregateCodeKind.Transport ? "паллеты" : "упаковки";
	}
}
