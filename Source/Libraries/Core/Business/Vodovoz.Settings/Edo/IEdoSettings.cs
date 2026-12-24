using System;
using System.Collections.Generic;

namespace Vodovoz.Settings.Edo
{
	public interface IEdoSettings
	{
		string TaxcomIntegratorId { get; }
		string TaxcomBaseAddressUri { get; }
		string TaxcomLogin { get; }
		string TaxcomPassword { get; }
		string TaxcomCheckContragentUri { get;}
		string TaxcomSendContactsUri { get; }
		string TaxcomGetContactListUpdatesUri { get; }
		string TrueMarkApiBaseUrl { get; }
		string TrueMarkApiParticipantsUri { get; }
		string TrueMarkApiToken { get; }
		int EdoCheckPeriodDays { get; }
		int TaxcomManualInvitationFileId { get; }
		int TrueMarkCodesHandleInterval { get; }
		bool NewEdoProcessing { get; }
		int CodePoolCheckCodesDepth { get; }
		int CodePoolCheckIntervalMinutes { get; }
		
		/// <summary>
		/// Максимальное количество попыток подбора валидного кода из пула по одному GTIN
		/// </summary>
		int CodePoolTakeValidCodeAttempts { get; }
		
		int[] OrganizationsHavingAccountsInTrueMark { get; }
		bool CodePoolLoaderToNewPool { get; }

		/// <summary>
		/// Количество дней не принятия документооборота клиентом, 
		/// после которого будет создана заявка на вывод кодов из оборота
		/// </summary>
		int WithdrawalDocflowTimeoutDays { get; }

		/// <summary>
		/// Интервал в минутах, через который будет запускаться процесс очистки просроченных кодов из пула
		/// </summary>
		int ExpiredCodesCleanerIntervalMinutes { get; }

		/// <summary>
		/// Интервал в часах, через который будет вызываться процесс очистки использованных кодов из пула
		/// </summary>
		int UsedCodesCleanerIntervalHours { get; }

		/// <summary>
		/// Эндпоинт для получения статуса документооборота в Taxcom
		/// </summary>
		string TaxcomGetDocflowStatusEndpoint { get; }

		/// <summary>
		/// Словарь сопоставления ID организации с базовым адресом Taxcom
		/// </summary>
		IReadOnlyDictionary<int, string> TaxcomOrganizationBaseAddresses { get; }

		/// <summary>
		/// Запас дней к проверке срока годности при проверке из пула кодов
		/// </summary>
		int CodePoolExpireDateCheckAdditinalDays { get; }

		/// <summary>
		/// Запас дней к проверке срока годности при проверке в момент обработки кодов в общем
		/// </summary>
		int GeneralExpireDateCheckAdditinalDays { get; }

		/// <summary>
		/// Дата, с которой у документооборота Такском хранится статус прослеживаемости в ЧЗ.
		/// У документооборотов, созданных раньше, статуса может не быть, даже если коды прошли через ЧЗ
		/// </summary>
		DateTime TrueMarkTraceabilityStatusStorageStartDate { get; }
	}
}
