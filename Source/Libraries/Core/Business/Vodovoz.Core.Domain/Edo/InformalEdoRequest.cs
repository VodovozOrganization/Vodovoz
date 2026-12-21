using System.ComponentModel.DataAnnotations;
using Vodovoz.Core.Domain.Orders;

namespace Vodovoz.Core.Domain.Edo
{
	/// <summary>
	/// Неформализованная заявка ЭДО
	/// </summary>
	public abstract class InformalEdoRequest : EdoRequest
	{
		private OrderEntity _order;
		private OrderDocumentEdoTask _task;
		private OrderDocumentType? _legacyOrderDocumentType;
		private int? _legacySourceDocumentId;

		/// <summary>
		/// Тип заявки
		/// </summary>
		[Display(Name = "Тип заявки")]
		public new abstract InformalEdoRequestType Type { get; }

		/// <summary>
		/// Тип документа, на который создана заявка, пусто - документ не задан
		/// </summary>
		[Display(Name = "Тип документа заявки")]
		public abstract OrderDocumentType? TargetDocumentType { get; }

		/// <summary>
		/// Заявка относится к счету на оплату
		/// </summary>
		public virtual bool IsBill => TargetDocumentType == OrderDocumentType.Bill
			|| TargetDocumentType == OrderDocumentType.SpecialBill
			|| TargetDocumentType == OrderDocumentType.BillWSForDebt
			|| TargetDocumentType == OrderDocumentType.BillWSForAdvancePayment
			|| TargetDocumentType == OrderDocumentType.BillWSForPayment;

		/// <summary>
		/// Устаревшее, удаляется: тип документа заказа
		/// </summary>
		[Display(Name = "Тип документа заказа (устаревшее)")]
		public virtual OrderDocumentType? LegacyOrderDocumentType
		{
			get => _legacyOrderDocumentType;
			set => SetField(ref _legacyOrderDocumentType, value);
		}

		/// <summary>
		/// Устаревшее, удаляется: идентификатор исходного документа в таблице, определяемой типом документа
		/// </summary>
		[Display(Name = "Код исходного документа (устаревшее)")]
		public virtual int? LegacySourceDocumentId
		{
			get => _legacySourceDocumentId;
			set => SetField(ref _legacySourceDocumentId, value);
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

		/// <inheritdoc/>
		public override EdoDocumentType DocumentType => EdoDocumentType.InformalOrderDocument;
	}
}
