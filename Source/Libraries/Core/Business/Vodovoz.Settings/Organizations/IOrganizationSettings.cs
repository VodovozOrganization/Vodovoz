using System;

namespace Vodovoz.Settings.Organizations
{
	public interface IOrganizationSettings
	{
		int GetCashlessOrganisationId { get; }
		int GetCashOrganisationId { get; }
		int BeveragesWorldOrganizationId { get; }
		int SosnovcevOrganizationId { get; }
		int VodovozOrganizationId { get; }
		int VodovozSouthOrganizationId { get; }
		int VodovozNorthOrganizationId { get; }
		int VodovozEastOrganizationId { get; }
		int VodovozDeshitsOrganizationId { get; }
		int KulerServiceOrganizationId { get; }
		int GubernatorovOrganizationId { get; }

		/// <summary>
		/// Id организации "Аква Лайн"
		/// </summary>
		int AquaLineOrganizationId { get; }

		/// <summary>
		/// Дата, с которой "Аква Лайн" учитывается в рассылках о задолженности, закрытии и открытии поставок
		/// </summary>
		DateTime AquaLineStartDate { get; }

		/// <summary>
		/// Id орагнизации МБН
		/// </summary>
		int VodovozMbnOrganizationId { get; }
		int CommonCashDistributionOrganisationId { get; }
		TimeSpan LatestCreateTimeForSouthOrganizationInByCardOrder { get; }
	}
}
