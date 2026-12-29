using System.Collections.Generic;

namespace DiadocApi.Client.Models
{
	/// <summary>
	/// Организация Диадока
	/// </summary>
	public class OrganizationResponse
	{
		/// <summary>
		/// Идентификатор организации
		/// </summary>
		public string OrgId { get; set; }

		/// <summary>
		/// ИНН организации
		/// </summary>
		public string Inn { get; set; }

		/// <summary>
		/// КПП организации
		/// </summary>
		public string Kpp { get; set; }

		/// <summary>
		/// Полное наименование
		/// </summary>
		public string FullName { get; set; }

		/// <summary>
		/// Краткое наименование
		/// </summary>
		public string ShortName { get; set; }

		/// <summary>
		/// Ящики организации
		/// </summary>
		public List<OrganizationBoxResponse> Boxes { get; set; } = new List<OrganizationBoxResponse>();
	}
}
