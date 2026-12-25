using System;

namespace DiadocApi.Sdk
{
	/// <summary>
	/// Ошибка авторизации в API Диадока
	/// </summary>
	public class DiadocAuthenticationException : Exception
	{
		/// <summary>
		/// Создаёт ошибку авторизации
		/// </summary>
		/// <param name="message">Описание ошибки</param>
		public DiadocAuthenticationException(string message) : base(message)
		{
		}

		/// <summary>
		/// Создаёт ошибку авторизации с вложенным исключением
		/// </summary>
		/// <param name="message">Описание ошибки</param>
		/// <param name="innerException">Вложенное исключение</param>
		public DiadocAuthenticationException(string message, Exception innerException) : base(message, innerException)
		{
		}
	}
}
