namespace DiadocApi.Client.Models
{
	/// <summary>
	/// Организация Диадока со статусом контрагента
	/// </summary>
	public class OrganizationWithCounteragentStatusResponse
	{
		public OrganizationResponse Organization { get; set; }
		public string CounteragentStatus { get; set; }
	}
}
