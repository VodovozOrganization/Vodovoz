namespace CustomerOrdersApi.Library.V8.Dto.Orders
{
	/// <summary>
	/// Запрос баланса бонусов Mindbox для внутреннего использования
	/// </summary>
	public sealed class GetMindboxBalanceDto
	{
		/// <summary>
		/// Идентификатор контрагента ERP
		/// </summary>
		public int ErpCounterpartyId { get; set; }
	}
}
