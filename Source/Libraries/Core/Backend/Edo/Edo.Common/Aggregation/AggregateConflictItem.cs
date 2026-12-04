using System;

namespace Edo.Common.Aggregation
{
	/// <summary>
	/// Конфликт агрегата: код агрегата, его вид и причина конфликта
	/// </summary>
	public class AggregateConflictItem
	{
		private AggregateConflictItem(string aggregateCode, AggregateKind kind, string reason)
		{
			AggregateCode = aggregateCode ?? throw new ArgumentNullException(nameof(aggregateCode));
			Kind = kind;
			Reason = reason;
		}

		/// <summary>
		/// Код агрегата: у группового кода - IdentificationCode, у транспортного - RawCode
		/// </summary>
		public string AggregateCode { get; }

		/// <summary>
		/// Вид агрегата
		/// </summary>
		public AggregateKind Kind { get; }

		/// <summary>
		/// Причина конфликта
		/// </summary>
		public string Reason { get; }

		/// <summary>
		/// Конфликт из-за недопустимого статуса агрегата
		/// </summary>
		/// <param name="aggregateCode">Код агрегата</param>
		/// <param name="kind">Вид агрегата</param>
		/// <param name="trueMarkStatus">Статус агрегата в ЧЗ</param>
		/// <returns>Конфликт агрегата</returns>
		public static AggregateConflictItem InvalidStatus(string aggregateCode, AggregateKind kind, string trueMarkStatus) =>
			new AggregateConflictItem(aggregateCode, kind, $"в ЧЗ статус {trueMarkStatus}");

		/// <summary>
		/// Конфликт группового кода: вложенная бутылка числится вне него
		/// </summary>
		/// <param name="groupCode">Групповой код</param>
		/// <param name="bottleCode">Код бутылки</param>
		/// <returns>Конфликт агрегата</returns>
		public static AggregateConflictItem BottleOutsideGroup(string groupCode, string bottleCode) =>
			new AggregateConflictItem(groupCode, AggregateKind.Group, $"в ЧЗ бутылка {bottleCode} числится вне упаковки");

		/// <summary>
		/// Конфликт транспортного кода: вложенный код числится вне него
		/// </summary>
		/// <param name="transportCode">Транспортный код</param>
		/// <param name="innerCode">Вложенный код</param>
		/// <returns>Конфликт агрегата</returns>
		public static AggregateConflictItem CodeOutsideTransport(string transportCode, string innerCode) =>
			new AggregateConflictItem(transportCode, AggregateKind.Transport, $"в ЧЗ код {innerCode} числится вне паллеты");

		/// <summary>
		/// Конфликт группового кода: в его составе нет ни одной нашей бутылки
		/// </summary>
		/// <param name="groupCode">Групповой код</param>
		/// <returns>Конфликт агрегата</returns>
		public static AggregateConflictItem GroupWithoutOwnBottles(string groupCode) =>
			new AggregateConflictItem(groupCode, AggregateKind.Group, "в ЧЗ в ней нет ни одной нашей бутылки");

		/// <summary>
		/// Конфликт транспортного кода: в его составе нет ни одного нашего кода
		/// </summary>
		/// <param name="transportCode">Транспортный код</param>
		/// <returns>Конфликт агрегата</returns>
		public static AggregateConflictItem TransportWithoutOwnCodes(string transportCode) =>
			new AggregateConflictItem(transportCode, AggregateKind.Transport, "в ЧЗ в ней нет ни одного нашего кода");

		/// <summary>
		/// Конфликт транспортного кода: его состав не получен
		/// </summary>
		/// <param name="transportCode">Транспортный код</param>
		/// <returns>Конфликт агрегата</returns>
		public static AggregateConflictItem TransportWithoutComposition(string transportCode) =>
			new AggregateConflictItem(transportCode, AggregateKind.Transport, "в ЧЗ нет состава паллеты");

		/// <summary>
		/// Конфликт транспортного кода: он принадлежит другой организации
		/// </summary>
		/// <param name="transportCode">Транспортный код</param>
		/// <returns>Конфликт агрегата</returns>
		public static AggregateConflictItem TransportOfAnotherOrganization(string transportCode) =>
			new AggregateConflictItem(transportCode, AggregateKind.Transport, "в ЧЗ паллета принадлежит другой организации");

		/// <summary>
		/// Описание конфликта
		/// </summary>
		/// <returns>Вид агрегата, его код и причина конфликта</returns>
		public override string ToString()
		{
			var kindName = Kind == AggregateKind.Transport ? "Паллета" : "Упаковка";

			return $"{kindName} {AggregateCode}: {Reason}";
		}
	}
}
