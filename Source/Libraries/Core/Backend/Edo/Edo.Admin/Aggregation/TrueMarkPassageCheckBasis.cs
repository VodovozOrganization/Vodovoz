using System.ComponentModel.DataAnnotations;

namespace Edo.Admin.Aggregation
{
	/// <summary>
	/// Основание результата проверки прохождения кодов документов задачи через ЧЗ.
	/// Основания перечислены в порядке проверки, результат определяет первое сработавшее
	/// </summary>
	public enum TrueMarkPassageCheckBasis
	{
		/// <summary>
		/// Есть успешный вывод из оборота по задаче
		/// </summary>
		[Display(Name = "есть успешный вывод из оборота по задаче")]
		SuccessfulWithdrawal,

		/// <summary>
		/// Положительный статус прослеживаемости ЧЗ хоть у одного документооборота
		/// </summary>
		[Display(Name = "положительный статус прослеживаемости ЧЗ")]
		PositiveTraceabilityStatus,

		/// <summary>
		/// Статус прослеживаемости «Не принято ЧЗ» при отсутствии положительного
		/// </summary>
		[Display(Name = "статус прослеживаемости «Не принято ЧЗ»")]
		TraceabilityStatusRejected,

		/// <summary>
		/// Документ подписан клиентом
		/// </summary>
		[Display(Name = "документ подписан клиентом")]
		AcceptedByClient,

		/// <summary>
		/// Документооборот создан до начала хранения статуса прослеживаемости ЧЗ, и статуса у него нет
		/// </summary>
		[Display(Name = "документооборот создан до начала хранения статуса прослеживаемости ЧЗ, статуса нет")]
		CreatedBeforeTraceabilityStatusStorage,

		/// <summary>
		/// Признаков прохождения через ЧЗ нет
		/// </summary>
		[Display(Name = "признаков прохождения через ЧЗ нет")]
		NoSigns
	}
}
