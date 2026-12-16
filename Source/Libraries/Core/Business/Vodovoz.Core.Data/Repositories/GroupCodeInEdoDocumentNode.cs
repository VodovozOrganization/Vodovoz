namespace Vodovoz.Core.Data.Repositories
{
	/// <summary>
	/// Групповой код, указанный в документе задачи ЭДО
	/// </summary>
	public class GroupCodeInEdoDocumentNode
	{
		/// <summary>
		/// Id группового кода
		/// </summary>
		public int GroupCodeId { get; set; }

		/// <summary>
		/// Id задачи ЭДО, в документе которой указан групповой код
		/// </summary>
		public int EdoTaskId { get; set; }
	}
}
