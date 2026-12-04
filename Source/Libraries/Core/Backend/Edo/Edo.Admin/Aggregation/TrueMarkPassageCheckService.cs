using System;
using System.Linq;
using Vodovoz.Core.Data.Repositories;
using Vodovoz.Core.Domain.Documents;
using Vodovoz.Settings.Edo;

namespace Edo.Admin.Aggregation
{
	/// <summary>
	/// Проверка по признакам документов задачи, прошли ли их коды через ЧЗ.
	/// Признаки проверяются в порядке <see cref="TrueMarkPassageCheckBasis"/>, результат определяет первый сработавший
	/// </summary>
	public class TrueMarkPassageCheckService
	{
		private static readonly TrueMarkTraceabilityStatus[] _positiveTraceabilityStatuses =
		{
			TrueMarkTraceabilityStatus.Accepted,
			TrueMarkTraceabilityStatus.CancellationAccepted,
			TrueMarkTraceabilityStatus.CancellationRejected
		};

		private readonly IEdoSettings _edoSettings;

		public TrueMarkPassageCheckService(IEdoSettings edoSettings)
		{
			_edoSettings = edoSettings ?? throw new ArgumentNullException(nameof(edoSettings));
		}

		/// <summary>
		/// Проверка прохождения кодов документов задачи через ЧЗ
		/// </summary>
		/// <param name="signs">Признаки документов задачи</param>
		/// <returns>Результат проверки</returns>
		public TrueMarkPassageCheckResult Check(OrderTaskCancellationSignsNode signs)
		{
			if(signs is null)
			{
				throw new ArgumentNullException(nameof(signs));
			}

			if(signs.HasSuccessfulWithdrawal)
			{
				return Passed(TrueMarkPassageCheckBasis.SuccessfulWithdrawal);
			}

			var docflows = signs.Documents
				.SelectMany(x => x.Docflows)
				.ToList();

			var traceabilityStatuses = docflows
				.Where(x => x.TrueMarkTraceabilityStatus.HasValue)
				.Select(x => x.TrueMarkTraceabilityStatus.Value)
				.ToList();

			if(traceabilityStatuses.Any(x => _positiveTraceabilityStatuses.Contains(x)))
			{
				return Passed(TrueMarkPassageCheckBasis.PositiveTraceabilityStatus);
			}

			if(traceabilityStatuses.Contains(TrueMarkTraceabilityStatus.Rejected))
			{
				return NotPassed(TrueMarkPassageCheckBasis.TraceabilityStatusRejected);
			}

			if(signs.Documents.Any(x => x.AcceptTime.HasValue))
			{
				return Passed(TrueMarkPassageCheckBasis.AcceptedByClient);
			}

			if(docflows.Any(x => !x.TrueMarkTraceabilityStatus.HasValue && IsCreatedBeforeTraceabilityStatusStorage(x)))
			{
				return Passed(TrueMarkPassageCheckBasis.CreatedBeforeTraceabilityStatusStorage);
			}

			return NotPassed(TrueMarkPassageCheckBasis.NoSigns);
		}

		private bool IsCreatedBeforeTraceabilityStatusStorage(DocflowSignNode docflow) =>
			docflow.CreationTime < _edoSettings.TrueMarkTraceabilityStatusStorageStartDate;

		private static TrueMarkPassageCheckResult Passed(TrueMarkPassageCheckBasis basis) =>
			new TrueMarkPassageCheckResult(true, basis);

		private static TrueMarkPassageCheckResult NotPassed(TrueMarkPassageCheckBasis basis) =>
			new TrueMarkPassageCheckResult(false, basis);
	}
}
