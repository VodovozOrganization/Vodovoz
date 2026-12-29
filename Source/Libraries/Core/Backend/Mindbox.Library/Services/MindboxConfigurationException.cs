using System;

namespace Mindbox.Library.Services
{
	/// <summary>
	/// Ошибка конфигурации контура Mindbox, не требующая повторной отправки запроса
	/// </summary>
	public sealed class MindboxConfigurationException : Exception
	{
		/// <summary>
		/// Создаёт исключение ошибки конфигурации Mindbox
		/// </summary>
		/// <param name="message">Описание ошибки конфигурации</param>
		public MindboxConfigurationException(string message)
			: base(message)
		{
		}
	}
}
