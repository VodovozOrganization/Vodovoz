using System;
using Vodovoz.Core.Domain.TrueMark.TrueMarkProductCodes;

namespace Vodovoz.Core.Data.Repositories
{
	/// <summary>
	/// Код товара ЧЗ, связанный с экземплярным кодом
	/// </summary>
	public sealed class TrueMarkCodeHistoryProductCode
	{
		/// <summary>
		/// Идентификатор
		/// </summary>
		public int Id { get; set; }

		/// <summary>
		/// Отображаемый тип кода товара
		/// </summary>
		public string Type { get; set; }

		/// <summary>
		/// Статус исходного кода
		/// </summary>
		public SourceProductCodeStatus Status { get; set; }

		/// <summary>
		/// Проблема кода
		/// </summary>
		public ProductCodeProblem Problem { get; set; }

		/// <summary>
		/// Исходный код
		/// </summary>
		public string SourceCode { get; set; }

		/// <summary>
		/// Результирующий код
		/// </summary>
		public string ResultCode { get; set; }

		/// <summary>
		/// Время последнего изменения
		/// </summary>
		public DateTime? LastModified { get; set; }

		/// <summary>
		/// Идентификатор заказа
		/// </summary>
		public int? OrderId { get; set; }

		/// <summary>
		/// Идентификатор задачи ЭДО
		/// </summary>
		public int? TaskId { get; set; }

		/// <summary>
		/// Идентификатор заявки на отправку документов клиенту
		/// </summary>
		public int? CustomerEdoRequestId { get; set; }

		/// <summary>
		/// Время заявки на отправку документов клиенту
		/// </summary>
		public DateTime? CustomerEdoRequestTime { get; set; }

		/// <summary>
		/// Тип документа, в котором был отсканирован или добавлен код
		/// </summary>
		public TrueMarkCodeHistoryProductCodeDocumentType SourceDocumentType { get; set; }

		/// <summary>
		/// Идентификатор документа, в котором был отсканирован или добавлен код
		/// </summary>
		public int? SourceDocumentId { get; set; }
	}
}
