using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.TrueMark;

namespace Edo.Documents.Services
{
	/// <summary>
	/// Управляет связями упаковок при формировании УПД заказа.
	/// </summary>
	public interface IUpdTransportCodeService
	{
		/// <summary>
		/// Разбирает упаковку экземплярного кода, сохраняя соседние групповые упаковки.
		/// </summary>
		/// <param name="code">Код разбираемой упаковки или отдельной бутылки.</param>
		/// <param name="cancellationToken">Токен отмены.</param>
		/// <returns>Задача сохранения изменённых связей упаковок.</returns>
		Task DisaggregateCodeAsync(TrueMarkAnyCode code, CancellationToken cancellationToken);

		/// <summary>
		/// Снимает связи с транспортниками, не соответствующими позициям УПД, и с указанными корневыми транспортниками
		/// </summary>
		/// <param name="documentEdoTask">Задача создания УПД</param>
		/// <param name="rootTransportCodeIdsToDetach">Id корневых транспортных кодов, которые нельзя указать в документе</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Задача проверки и сохранения изменённых кодов</returns>
		Task DetachIncompleteTransportCodesAsync(
			DocumentEdoTask documentEdoTask,
			IReadOnlyCollection<int> rootTransportCodeIdsToDetach,
			CancellationToken cancellationToken);

		/// <summary>
		/// Id корневых транспортных кодов кодов задачи, весь состав которых указан в УПД задачи ровно один раз
		/// и с верным количеством в позициях
		/// </summary>
		/// <param name="documentEdoTask">Задача создания УПД</param>
		/// <returns>Id полных корневых транспортных кодов</returns>
		IReadOnlyCollection<int> GetCompleteRootTransportCodeIds(DocumentEdoTask documentEdoTask);
	}
}
