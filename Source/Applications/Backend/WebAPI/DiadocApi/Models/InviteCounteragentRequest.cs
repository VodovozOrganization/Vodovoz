namespace DiadocApi.Models
{
	/// <summary>
	/// Запрос приглашения контрагента к обмену
	/// </summary>
	public class InviteCounteragentRequest
	{
		/// <summary>
		/// Идентификатор ЭДО-аккаунта (ящика), которому адресовано сообщение
		/// </summary>
		public string EdoAccountId { get; set; }

		/// <summary>
		/// Идентификатор ящика контрагента
		/// </summary>
		public string BoxId { get; set; }

		/// <summary>
		/// ИНН контрагента
		/// </summary>
		public string Inn { get; set; }

		/// <summary>
		/// Сообщение контрагенту
		/// </summary>
		public string MessageToCounteragent { get; set; }
	}
}
