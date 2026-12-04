namespace Edo.Admin.Aggregation
{
	/// <summary>
	/// Результат проверки прохождения кодов документов задачи через ЧЗ
	/// </summary>
	public class TrueMarkPassageCheckResult
	{
		/// <summary>
		/// Создание результата проверки
		/// </summary>
		/// <param name="codesPassed">Коды прошли через ЧЗ</param>
		/// <param name="basis">Основание результата</param>
		public TrueMarkPassageCheckResult(bool codesPassed, TrueMarkPassageCheckBasis basis)
		{
			CodesPassed = codesPassed;
			Basis = basis;
		}

		/// <summary>
		/// Коды прошли через ЧЗ
		/// </summary>
		public bool CodesPassed { get; }

		/// <summary>
		/// Основание результата
		/// </summary>
		public TrueMarkPassageCheckBasis Basis { get; }
	}
}
