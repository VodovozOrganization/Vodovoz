using System.Threading;
using System.Threading.Tasks;

namespace DiadocApi.Sdk.Auth
{
	/// <summary>
	/// Поставщик access-токена Диадока для SDK.
	/// SDK сам формирует заголовок Authorization, поэтому ему нужен сам токен, а не заголовок
	/// </summary>
	public interface IDiadocBearerTokenProvider
	{
		/// <summary>
		/// Возвращает действующий access-токен
		/// </summary>
		/// <param name="cancellationToken">Токен отмены</param>
		Task<string> GetAccessTokenAsync(CancellationToken cancellationToken = default);

		/// <summary>
		/// Сбрасывает закэшированный токен
		/// </summary>
		void Invalidate();
	}
}
