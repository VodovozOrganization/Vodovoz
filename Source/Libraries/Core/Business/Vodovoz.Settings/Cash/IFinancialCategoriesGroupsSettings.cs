namespace Vodovoz.Settings.Cash
{
	public interface IFinancialCategoriesGroupsSettings
	{
		int EmployeeSalaryFinancialExpenseCategoryId { get; }
		int FuelFinancialExpenseCategoryId { get; }
		int RouteListClosingFinancialExpenseCategoryId { get; }
		int RouteListClosingFinancialIncomeCategoryId { get; }
		int DriverReportFinancialIncomeCategoryId { get; }
		int SelfDeliveryDefaultFinancialIncomeCategoryId { get; }
		int SelfDeliveryDefaultFinancialExpenseCategoryId { get; }
		int TransferDefaultFinancialIncomeCategoryId { get; }
		int TransferDefaultFinancialExpenseCategoryId { get; }

		/// <summary>
		/// Статья расхода, по которой выдаётся сдача клиенту
		/// </summary>
		int ChangeFinancialExpenseCategoryId { get; }

		/// <summary>
		/// Статья расхода, по которой выдаётся займ сотруднику
		/// </summary>
		int EmployeeLoanFinancialExpenseCategoryId { get; }

		/// <summary>
		/// Статья прихода, подставляемая при возврате сдачи
		/// </summary>
		int ChangeFinancialIncomeCategoryId { get; }

		/// <summary>
		/// Статья прихода, подставляемая при возврате займа сотруднику
		/// </summary>
		int EmployeeLoanFinancialIncomeCategoryId { get; }
	}
}
