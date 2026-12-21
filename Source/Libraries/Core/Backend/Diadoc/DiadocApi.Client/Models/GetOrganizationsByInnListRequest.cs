using System.Collections.Generic;

namespace DiadocApi.Client.Models
{
	/// <summary>
	/// Запрос списка организаций Диадока по ИНН
	/// </summary>
	public class GetOrganizationsByInnListRequest
	{
		/// <summary>
		/// Список ИНН организаций
		/// </summary>
		public List<string> InnList { get; set; } = new List<string>();
	}
}
