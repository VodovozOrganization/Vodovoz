using FluentNHibernate.Mapping;
using Vodovoz.Core.Domain.Edo;

namespace Vodovoz.Core.Data.NHibernate.Mapping.Edo
{
	public class OutgoingInformalEdoDocumentMap : SubclassMap<OutgoingInformalEdoDocument>
	{
		public OutgoingInformalEdoDocumentMap()
		{
			DiscriminatorValue(nameof(OutgoingEdoDocumentType.InformalOrderDocument));

			Map(x => x.InformalDocumentTaskId)
				.Column("informal_document_task_id");

			Map(x => x.PdfFileKey)
				.Column("pdf_file_key");

			Map(x => x.MainDocumentId)
				.Column("main_document_id");

			Map(x => x.FileName)
				.Column("file_name");

			Map(x => x.DocumentNumber)
				.Column("document_number");

			Map(x => x.DocumentDate)
				.Column("document_date");

			Map(x => x.DocumentSum)
				.Column("document_sum");

			References(x => x.Sender)
				.Column("sender_participant_id")
				.Cascade.All();

			References(x => x.Receiver)
				.Column("receiver_participant_id")
				.Cascade.All();
		}
	}
}

