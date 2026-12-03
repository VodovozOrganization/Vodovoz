using QS.Project.Journal;

namespace Vodovoz.ViewModels.Journals.JournalNodes.Common
{
	public abstract class EntityWithNameAndArchiveJournalNode : JournalEntityNodeBase
	{
		public override string Title => Name;
		
		/// <summary>
		/// Наименование
		/// </summary>
		public string Name { get; set; }
		
		/// <summary>
		/// Архивный
		/// </summary>
		public bool IsArchive { get; set; }
	}
}
