using System.Collections.Generic;

namespace DiadocApi.Client.Models
{
	/// <summary>
	/// Организация Диадока
	/// </summary>
	public class OrganizationResponse
	{
		public string OrgId { get; set; }
		public string Inn { get; set; }
		public string Kpp { get; set; }
		public string FullName { get; set; }
		public string ShortName { get; set; }
		public List<OrganizationBoxResponse> Boxes { get; set; } = new List<OrganizationBoxResponse>();
	}
}
