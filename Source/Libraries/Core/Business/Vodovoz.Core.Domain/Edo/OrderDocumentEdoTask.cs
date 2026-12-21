using System.ComponentModel.DataAnnotations;
using Vodovoz.Core.Domain.Edo.Bills;

namespace Vodovoz.Core.Domain.Edo
{
	/// <summary>
	/// Задача ЭДО документа заказа
	/// </summary>
	public class OrderDocumentEdoTask : EdoTask
	{
		private InformalEdoRequest _informalEdoRequest;
		private EdoBillDocument _billDocument;

		public override EdoTaskType TaskType => EdoTaskType.InformalOrderDocument;

		/// <summary>
		/// Заявка ЭДО отправки документа заказа
		/// </summary>
		[Display(Name = "Заявка ЭДО отправки документа заказа")]
		public virtual InformalEdoRequest InformalEdoRequest
		{
			get => _informalEdoRequest;
			set => SetField(ref _informalEdoRequest, value);
		}

		/// <summary>
		/// Данные отправленного счета
		/// </summary>
		[Display(Name = "Данные отправленного счета")]
		public virtual EdoBillDocument BillDocument
		{
			get => _billDocument;
			set => SetField(ref _billDocument, value);
		}
	}
}
