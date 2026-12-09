namespace Vodovoz.Core.Domain.Edo
{
	/// <summary>
	/// Источник документа для неформализованной заявки ЭДО.
	/// Определяет таблицу, на которую ссылается <see cref="InformalEdoRequest.SourceDocumentId"/>.
	/// </summary>
	public enum InformalEdoRequestSourceType
	{
		/// <summary>
		/// Документ заказа (счет, особый счет, акт приема-передачи оборудования)
		/// </summary>
		OrderDocument,

		/// <summary>
		/// Счет без отгрузки на долг
		/// </summary>
		OrderWithoutShipmentForDebt,

		/// <summary>
		/// Счет без отгрузки на предоплату
		/// </summary>
		OrderWithoutShipmentForAdvancePayment,

		/// <summary>
		/// Счет без отгрузки на постоплату
		/// </summary>
		OrderWithoutShipmentForPayment
	}
}
