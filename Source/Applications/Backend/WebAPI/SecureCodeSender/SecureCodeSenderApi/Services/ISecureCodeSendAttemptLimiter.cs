using System.Threading;
using System.Threading.Tasks;

namespace SecureCodeSenderApi.Services
{
	/// <summary>
	/// Ограничитель количества отправок кодов на один номер за сутки
	/// </summary>
	public interface ISecureCodeSendAttemptLimiter
	{
		/// <summary>
		/// Учитывает попытку отправки и сообщает, не исчерпан ли лимит
		/// </summary>
		/// <param name="phoneNumber">Номер телефона получателя</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns><c>true</c>, если отправка разрешена, иначе <c>false</c></returns>
		Task<bool> TryIncrementAsync(string phoneNumber, CancellationToken cancellationToken = default);
	}
}
