using Vodovoz.Core.Domain.Organizations;

namespace Vodovoz.EntityRepositories.Cash
{
	/// <summary>
	/// Подразделение с уровнем и вышестоящим
	/// </summary>
	public sealed class CashFlowReportSubdivisionNode
	{
		/// <summary>
		/// Идентификатор подразделения
		/// </summary>
		public int Id { get; set; }

		/// <summary>
		/// Название подразделения
		/// </summary>
		public string Name { get; set; }

		/// <summary>
		/// Уровень подразделения
		/// </summary>
		public SubdivisionLevel Level { get; set; }

		/// <summary>
		/// Идентификатор вышестоящего подразделения
		/// </summary>
		public int? ParentId { get; set; }
	}
}
