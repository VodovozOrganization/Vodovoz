namespace Vodovoz.Core.Data.Repositories
{
	/// <summary>
	/// Тип документа, в котором используется код товара
	/// </summary>
	public enum TrueMarkCodeHistoryProductCodeDocumentType
	{
		/// <summary>
		/// Тип не определён
		/// </summary>
		None,

		/// <summary>
		/// Маршрутный лист
		/// </summary>
		RouteList,

		/// <summary>
		/// Талон погрузки
		/// </summary>
		CarLoadDocument,

		/// <summary>
		/// Документ самовывоза
		/// </summary>
		SelfDeliveryDocument
	}
}
