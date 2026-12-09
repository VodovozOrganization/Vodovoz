using System.ComponentModel.DataAnnotations;
using Vodovoz.Core.Domain.Orders;

namespace Vodovoz.Core.Domain.Edo
{
	/// <summary>
	/// Неформализованная заявка ЭДО
	/// </summary>
	public class InformalEdoRequest : EdoRequest
	{
		private OrderEntity _order;
		private OrderDocumentEdoTask _task;
		private OrderDocumentType _orderDocumentType;
		private int? _sourceDocumentId;

		/// <summary>
		/// Заявка относится к счету на оплату
		/// </summary>
		public virtual bool IsBill => OrderDocumentType == OrderDocumentType.Bill
			|| OrderDocumentType == OrderDocumentType.SpecialBill
			|| OrderDocumentType == OrderDocumentType.BillWSForDebt
			|| OrderDocumentType == OrderDocumentType.BillWSForAdvancePayment
			|| OrderDocumentType == OrderDocumentType.BillWSForPayment;

		/// <summary>
		/// Идентификатор исходного документа, который отправляется по ЭДО.
		/// Тип документа определяется по ссылке на документ.
		/// </summary>
		public virtual int? SourceDocumentId
		{
			get => _sourceDocumentId;
			set => SetField(ref _sourceDocumentId, value);
		}

		/// <summary>
		/// Код заказа c документом заказа
		/// </summary>
		[Display(Name = "Код заказа")]
		public virtual OrderEntity Order
		{
			get => _order;
			set => SetField(ref _order, value);
		}

		/// <summary>
		/// Задача ЭДО
		/// </summary>
		[Display(Name = "Задача ЭДО")]
		public virtual new OrderDocumentEdoTask Task
		{
			get => _task;
			set => SetField(ref _task, value);
		}

		public override EdoDocumentType DocumentType => EdoDocumentType.InformalOrderDocument;

		/// <summary>
		/// Тип документа заказа. Читается из документа, на который ссылается заявка.
		/// </summary>
		[Display(Name = "Тип документа заказа")]
		public virtual OrderDocumentType OrderDocumentType
		{
			get => _orderDocumentType;
			set => SetField(ref _orderDocumentType, value);
		}
	}
}
