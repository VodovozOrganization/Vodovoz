using Gamma.ColumnConfig;
using QS.Project.Journal;
using Vodovoz.ViewModels.Journals.JournalNodes.Common;

namespace Vodovoz.JournalColumnsConfigs.Common
{
	public abstract class EntityWithNameAndArchiveJournalRegistrar<TJournalViewModel>
		: ColumnsConfigRegistrarBase<TJournalViewModel, EntityWithNameAndArchiveJournalNode>
	where TJournalViewModel : JournalViewModelBase
	{
		public override IColumnsConfig Configure(FluentColumnsConfig<EntityWithNameAndArchiveJournalNode> config) =>
			config
				.AddColumn("Номер")
					.AddNumericRenderer(node => node.Id)
				.AddColumn("Название")
					.AddTextRenderer(node => node.Name)
				.AddColumn("Архивная")
					.AddToggleRenderer(node => node.IsArchive).Editing(false)
				.AddColumn("")
				.Finish();
	}
}
