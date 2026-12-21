namespace DiadocApi.Client.Models
{
	/// <summary>
	/// Организация Диадока со статусом контрагента
	/// </summary>
	public class OrganizationWithCounteragentStatusResponse
	{
		/// <summary>
		/// Данные организации
		/// </summary>
		public OrganizationResponse Organization { get; set; }

		/// <summary>
		/// Статус контрагента в Диадоке
		/// </summary>
		public string CounteragentStatus { get; set; }
	}
}
