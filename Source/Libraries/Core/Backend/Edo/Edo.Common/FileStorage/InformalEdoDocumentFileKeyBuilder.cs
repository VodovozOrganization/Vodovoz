namespace Edo.Common.FileStorage
{
	/// <summary>
	/// Построитель ключей PDF неформализованных документов ЭДО в хранилище
	/// </summary>
	public static class InformalEdoDocumentFileKeyBuilder
	{
		/// <summary>
		/// Строит ключ PDF документа задачи
		/// </summary>
		/// <param name="taskId">Id задачи неформализованного документа</param>
		/// <returns>Ключ файла в хранилище</returns>
		public static string BuildFileKey(int taskId) => $"informal-documents/task-{taskId}.pdf";
	}
}
