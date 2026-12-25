using System;
using System.Globalization;
using Vodovoz.Reports.Editing.ModifierActions;

namespace Vodovoz.Reports.Editing.Modifiers
{
	/// <summary>
	/// Замена организации на Аква Лайн в счёте по заказу
	/// </summary>
	public class AquaLineOrderBillModifier : ReportModifierBase
	{
		private const string _organizationDataSetName = "Organization";
		private const string _signaturesDataSetName = "Signatures";
		private const string _stampDataSetName = "Stamp";
		private const string _contractTextboxName = "Textbox23";

		private const string _contractOrganizationId = "counterparty_contract.organization_id";
		private const string _stampContractOrganizationId = "cc.organization_id";
		private const string _billDate = "orders.bill_date";
		private const string _specialAccountId = "counterparty.our_organization_account_for_bills";

		private const string _aquaLineOrganizationId = "GET_PARAMETER('aqua_line_organization_id')";

		/// <summary>
		/// Настройка изменений счёта
		/// </summary>
		/// <param name="organizationVersionDate">Дата, на которую берётся версия организации</param>
		/// <param name="contractSuffix">Дополнение к основанию, null - не дополнять</param>
		public void Setup(DateTime organizationVersionDate, string contractSuffix)
		{
			var versionDate = $"'{organizationVersionDate.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)}'";

			AddAction(new ReplaceDataSetQueryText(_organizationDataSetName, _contractOrganizationId, _aquaLineOrganizationId));
			AddAction(new ReplaceDataSetQueryText(_organizationDataSetName, _billDate, versionDate));
			AddAction(new ReplaceDataSetQueryText(_organizationDataSetName, _specialAccountId, "NULL"));

			AddAction(new ReplaceDataSetQueryText(_signaturesDataSetName, _contractOrganizationId, _aquaLineOrganizationId));
			AddAction(new ReplaceDataSetQueryText(_signaturesDataSetName, _billDate, versionDate));

			AddAction(new ReplaceDataSetQueryText(_stampDataSetName, _stampContractOrganizationId, _aquaLineOrganizationId));

			if(!string.IsNullOrWhiteSpace(contractSuffix))
			{
				AddAction(new FindAndModifyTextbox(
					_contractTextboxName,
					textbox => textbox.Value = $"={{special_contract_number}} + '{contractSuffix}'"));
			}
		}
	}
}
