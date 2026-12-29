using System.ComponentModel.DataAnnotations;

namespace Vodovoz.Core.Domain.Edo
{
	public enum EdoType
	{

		[Display(Name = "Такском")]
		Taxcom,

		[Display(Name = "Диадок")]
		Diadoc
	}
}
