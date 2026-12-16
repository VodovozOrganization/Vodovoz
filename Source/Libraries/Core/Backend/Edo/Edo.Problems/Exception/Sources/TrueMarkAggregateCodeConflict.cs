using Edo.Common;
using Vodovoz.Core.Domain.Edo;

namespace Edo.Problems.Exception.Sources
{
	public class TrueMarkAggregateCodeConflict : EdoTaskProblemExceptionSource
	{
		public override string Name => nameof(TrueMarkAggregateCodeConflictException);
		public override string Description => "Упаковку или паллету нельзя использовать в перепродаже или тендере без изменения связей кодов";
		public override string Recommendation => "Пересканируйте бутылки поштучно или согласуйте с клиентом изменение заказа";
		public override EdoProblemImportance Importance => EdoProblemImportance.Problem;
	}
}
