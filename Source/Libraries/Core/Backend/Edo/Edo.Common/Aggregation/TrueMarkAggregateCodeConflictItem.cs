using System;

namespace Edo.Common.Aggregation
{
	/// <summary>
	/// Конфликт агрегатного кода: сам код, его вид и причина конфликта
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
		/// Конфликт группового кода: вложенная бутылка числится вне него
		/// </summary>
		/// <param name="groupCode">Групповой код</param>
		/// <param name="bottleCode">Код бутылки</param>
		/// <returns>Конфликт агрегатного кода</returns>
		public static TrueMarkAggregateCodeConflictItem BottleOutsideGroup(string groupCode, string bottleCode) =>
			new TrueMarkAggregateCodeConflictItem(groupCode, TrueMarkAggregateCodeKind.Group, $"в ЧЗ бутылка {bottleCode} числится вне упаковки");

		/// <summary>
		/// Конфликт транспортного кода: вложенный код числится вне него
		/// </summary>
		/// <param name="transportCode">Транспортный код</param>
		/// <param name="innerCode">Вложенный код</param>
		/// <returns>Конфликт агрегатного кода</returns>
		public static TrueMarkAggregateCodeConflictItem CodeOutsideTransport(string transportCode, string innerCode) =>
			new TrueMarkAggregateCodeConflictItem(transportCode, TrueMarkAggregateCodeKind.Transport, $"в ЧЗ код {innerCode} числится вне паллеты");

		/// <summary>
		/// Конфликт группового кода: в его составе нет ни одной нашей бутылки
		/// </summary>
		/// <param name="groupCode">Групповой код</param>
		/// <returns>Конфликт агрегатного кода</returns>
		public static TrueMarkAggregateCodeConflictItem GroupWithoutOwnBottles(string groupCode) =>
			new TrueMarkAggregateCodeConflictItem(groupCode, TrueMarkAggregateCodeKind.Group, "в ЧЗ в ней нет ни одной нашей бутылки");

		/// <summary>
		/// Конфликт транспортного кода: в его составе нет ни одного нашего кода
		/// </summary>
		/// <param name="transportCode">Транспортный код</param>
		/// <returns>Конфликт агрегатного кода</returns>
		public static TrueMarkAggregateCodeConflictItem TransportWithoutOwnCodes(string transportCode) =>
			new TrueMarkAggregateCodeConflictItem(transportCode, TrueMarkAggregateCodeKind.Transport, "в ЧЗ в ней нет ни одного нашего кода");

		/// <summary>
		/// Конфликт транспортного кода: его состав не получен
		/// </summary>
		/// <param name="transportCode">Транспортный код</param>
		/// <returns>Конфликт агрегатного кода</returns>
		public static TrueMarkAggregateCodeConflictItem TransportWithoutComposition(string transportCode) =>
			new TrueMarkAggregateCodeConflictItem(transportCode, TrueMarkAggregateCodeKind.Transport, "в ЧЗ нет состава паллеты");

		/// <summary>
		/// Конфликт транспортного кода: он принадлежит другой организации
		/// </summary>
		/// <param name="transportCode">Транспортный код</param>
		/// <returns>Конфликт агрегатного кода</returns>
		public static TrueMarkAggregateCodeConflictItem TransportOfAnotherOrganization(string transportCode) =>
			new TrueMarkAggregateCodeConflictItem(transportCode, TrueMarkAggregateCodeKind.Transport, "в ЧЗ паллета принадлежит другой организации");

		/// <summary>
		/// Описание конфликта
		/// </summary>
		/// <returns>Вид агрегатного кода, сам код и причина конфликта</returns>
		public override string ToString()
		{
			var kindName = Kind == TrueMarkAggregateCodeKind.Transport ? "Паллета" : "Упаковка";

			return $"{kindName} {DisplayCode}: {Reason}";
		}
	}
}
