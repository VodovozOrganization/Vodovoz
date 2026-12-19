namespace DiadocApi.Models
{
	/// <summary>
	/// Данные документа Диадока
	/// </summary>
	public class DocumentResponse
	{
		/// <summary>
		/// Идентификатор сообщения
		/// </summary>
		public string MessageId { get; set; }

		/// <summary>
		/// Идентификатор сущности
		/// </summary>
		public string EntityId { get; set; }

		/// <summary>
		/// Тип документа
		/// </summary>
		public string TypeNamedId { get; set; }

		/// <summary>
		/// Функция документа
		/// </summary>
		public string Function { get; set; }

		/// <summary>
		/// Версия формата документа
		/// </summary>
		public string Version { get; set; }

		/// <summary>
		/// Заголовок документа
		/// </summary>
		public string Title { get; set; }

		/// <summary>
		/// Имя файла
		/// </summary>
		public string FileName { get; set; }

		/// <summary>
		/// Направление документа
		/// </summary>
		public string DocumentDirection { get; set; }

		/// <summary>
		/// Удалён ли документ
		/// </summary>
		public bool IsDeleted { get; set; }
	}
}
