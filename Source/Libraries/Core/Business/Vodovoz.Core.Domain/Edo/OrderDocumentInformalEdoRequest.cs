using QS.DomainModel.Entity;
using System.ComponentModel.DataAnnotations;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Core.Domain.Orders.Documents;

namespace Vodovoz.Core.Domain.Edo
{
	/// <summary>
	/// Неформализованная заявка ЭДО на отправку документа заказа
	/// </summary>
	[Appellative(Gender = GrammaticalGender.Feminine,
		Nominative = "заявка на отправку документа заказа по ЭДО",
		NominativePlural = "заявки на отправку документов заказа по ЭДО"
	)]
	public class OrderDocumentInformalEdoRequest : InformalEdoRequest
	{
		private OrderDocumentEntity _orderDocument;

		/// <summary>
		/// Отправляемый документ заказа
		/// </summary>
		[Display(Name = "Документ заказа")]
		public virtual OrderDocumentEntity OrderDocument
		{
			get => _orderDocument;
			set => SetField(ref _orderDocument, value);
		}

		/// <inheritdoc/>
		public override InformalEdoRequestType Type => InformalEdoRequestType.OrderDocument;

		/// <inheritdoc/>
		public override OrderDocumentType? TargetDocumentType => OrderDocument?.Type;
	}
}
