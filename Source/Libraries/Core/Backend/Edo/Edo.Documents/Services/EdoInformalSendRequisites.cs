using System;
using Vodovoz.Core.Domain.Edo;

namespace Edo.Documents.Services
{
	/// <summary>
	/// Реквизиты отправки неформализованного документа ЭДО
	/// </summary>
	public class EdoInformalSendRequisites
	{
		/// <summary>
		/// Имя файла документа
		/// </summary>
		public string FileName { get; set; }

		/// <summary>
		/// Номер документа
		/// </summary>
		public string DocumentNumber { get; set; }

		/// <summary>
		/// Дата документа
		/// </summary>
		public DateTime DocumentDate { get; set; }

		/// <summary>
		/// Сумма документа
		/// </summary>
		public decimal DocumentSum { get; set; }

		/// <summary>
		/// Отправитель
		/// </summary>
		public InformalEdoDocumentParticipant Sender { get; set; }

		/// <summary>
		/// Получатель
		/// </summary>
		public InformalEdoDocumentParticipant Receiver { get; set; }
	}
}
