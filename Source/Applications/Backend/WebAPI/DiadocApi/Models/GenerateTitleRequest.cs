namespace DiadocApi.Models
{
	/// <summary>
	/// Запрос генерации титула документа
	/// </summary>
	public class GenerateTitleRequest
	{
		/// <summary>
		/// Идентификатор ЭДО-аккаунта (ящика), которому адресовано сообщение
		/// </summary>
		public string EdoAccountId { get; set; }

		/// <summary>
		/// Тип документа
		/// </summary>
		public string DocumentTypeNamedId { get; set; }

		/// <summary>
		/// Функция документа
		/// </summary>
		public string DocumentFunction { get; set; }

		/// <summary>
		/// Версия формата документа
		/// </summary>
		public string DocumentVersion { get; set; }

		/// <summary>
		/// Номер титула
		/// </summary>
		public int TitleIndex { get; set; }

		/// <summary>
		/// Данные титула (UserDataXml) в base-64
		/// </summary>
		public string UserContractData { get; set; }

		/// <summary>
		/// Отключить проверку данных
		/// </summary>
		public bool DisableValidation { get; set; }
	}
}
