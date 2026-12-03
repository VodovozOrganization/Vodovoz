using TrueMark.Contracts.Responses;

namespace Vodovoz.ViewModels.TrueMark
{
	/// <summary>
	/// Результат запроса информации о кодах маркировки в ЧЗ
	/// </summary>
	internal sealed class TrueMarkApiInfoResult
	{
		/// <summary>
		/// Ответ Честного знака
		/// </summary>
		public ProductInstancesInfoResponse Response { get; set; }

		/// <summary>
		/// Сообщение об ошибке
		/// </summary>
		public string ErrorMessage { get; set; }
	}
}
