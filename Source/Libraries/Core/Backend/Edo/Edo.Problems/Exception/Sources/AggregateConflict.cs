using Edo.Common;
using Vodovoz.Core.Domain.Edo;

namespace Edo.Problems.Exception.Sources
{
	public class AggregateConflict : EdoTaskProblemExceptionSource
	{
		public override string Name => nameof(AggregateConflictException);
		public override string Description => "Упаковку или паллету нельзя использовать в перепродаже или тендере без изменения связей кодов";
		public override string Recommendation => "Пересканируйте бутылки поштучно или согласуйте с клиентом изменение заказа";
		public override EdoProblemImportance Importance => EdoProblemImportance.Problem;
	}
}
