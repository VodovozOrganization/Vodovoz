using Vodovoz.Domain.Client;
using Vodovoz.Domain.Orders;
using Vodovoz.Domain.Organizations;

namespace Vodovoz
{
	/// <summary>
	/// Снимок исходного состояния заказа при смене формы оплаты в «Ведении МЛ»
	/// для отката изменений при отмене или для переподбора организации по форме оплаты
	/// </summary>
	internal sealed class OrderPaymentTypeChangeState
	{
		public Order Order { get; set; }
		public PaymentType PreviousPaymentType { get; set; }
		public Organization PreviousOrganization { get; set; }
		public Organization PreviousOurOrganization { get; set; }
		public PaymentByTerminalSource? PreviousTerminalSource { get; set; }
		public Organization OrganizationByPaymentType { get; set; }
	}
}
