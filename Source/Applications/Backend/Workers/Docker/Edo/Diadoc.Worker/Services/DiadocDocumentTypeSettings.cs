namespace Edo.Diadoc.Worker.Services
{
	/// <summary>
	/// Параметры типа документа Диадока
	/// </summary>
	public class DiadocDocumentTypeSettings
	{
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
	}
}
