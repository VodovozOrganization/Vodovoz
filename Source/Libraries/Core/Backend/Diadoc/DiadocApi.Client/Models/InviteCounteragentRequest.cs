namespace DiadocApi.Client.Models
{
	/// <summary>
	/// Запрос приглашения контрагента к обмену
	/// </summary>
	public class InviteCounteragentRequest
	{
		public string EdoAccountId { get; set; }
		public string BoxId { get; set; }
		public string Inn { get; set; }
		public string MessageToCounteragent { get; set; }
	}
}
