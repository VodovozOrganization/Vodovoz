using QS.DomainModel.Entity;
using QS.DomainModel.Entity.EntityPermissions;
using QS.HistoryLog;
using QS.Report;
using System.ComponentModel.DataAnnotations;

namespace Vodovoz.Core.Domain.Orders.OrdersWithoutShipment
{
	/// <summary>
	/// Счет без отгрузки на долг
	/// </summary>
	[Appellative(Gender = GrammaticalGender.Masculine,
		NominativePlural = "счета без отгрузки на долги",
		Nominative = "счет без отгрузки на долг",
		Prepositional = "счете без отгрузки на долг",
		PrepositionalPlural = "счетах без отгрузки на долги")]
	[EntityPermission]
	[HistoryTrace]
	public class OrderWithoutShipmentForDebtEntity : OrderWithoutShipmentEntityBase
	{
		private decimal _debtSum;
		private decimal _includeNDS;
		private decimal? _valueAddedTax;
		private string _debtName = "Задолженность по акту сверки";

		/// <summary>
		/// Сумма долга
		/// </summary>
		[Display(Name = "Сумма долга")]
		public virtual decimal DebtSum
		{
			get => _debtSum;
			set => SetField(ref _debtSum, value);
		}

		/// <summary>
		/// Сумма НДС
		/// </summary>
		[Display(Name = "Включая НДС")]
		public virtual decimal IncludeNDS
		{
			get => _includeNDS;
			set => SetField(ref _includeNDS, value);
		}

		/// <summary>
		/// Ставка НДС на момент создания
		/// </summary>
		[Display(Name = "НДС на момент создания")]
		public virtual decimal? ValueAddedTax
		{
			get => _valueAddedTax;
			set => SetField(ref _valueAddedTax, value);
		}

		/// <summary>
		/// Наименование задолженности
		/// </summary>
		[Display(Name = "Наименование задолженности")]
		public virtual string DebtName
		{
			get => _debtName;
			set => SetField(ref _debtName, value);
		}

		/// <inheritdoc/>
		public override ReportInfo GetReportInfo(string connectionString = null) =>
			CreateReportInfo(connectionString, "Documents.BillWithoutShipmentForDebt", "bill_ws_for_debt_id");
	}
}
