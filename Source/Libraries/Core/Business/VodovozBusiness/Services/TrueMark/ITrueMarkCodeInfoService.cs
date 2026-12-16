using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TrueMark.Contracts.Responses;

namespace VodovozBusiness.Services.TrueMark
{
	/// <summary>
	/// Сервис получения текущей информации о коде маркировки из Честного знака
	/// </summary>
	public interface ITrueMarkCodeInfoService
	{
		/// <summary>
		/// Запрашивает информацию об экземпляре товара в Честном знаке
		/// </summary>
		/// <param name="identificationCodes">Коды идентификации экземпляров</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Информация о статусах экземпляров товара</returns>
		Task<ProductInstancesInfoResponse> GetProductInstancesInfoAsync(
			IEnumerable<string> identificationCodes,
			CancellationToken cancellationToken);

		/// <summary>
		/// Запрашивает информацию о коде и рекурсивно обо всех его дочерних кодах
		/// </summary>
		/// <param name="identificationCodes">Корневые коды идентификации</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Информация о статусах корневого кода и всех дочерних кодов</returns>
		Task<ProductInstancesInfoResponse> GetProductInstancesInfoWithChildrenAsync(
			IEnumerable<string> identificationCodes,
			CancellationToken cancellationToken);
	}
}
