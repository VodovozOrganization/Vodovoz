using System.Threading;
using System.Threading.Tasks;
using Vodovoz.Core.Domain.Results;

namespace Edo.Common.FileStorage
{
	/// <summary>
	/// Хранилище PDF неформализованных документов ЭДО
	/// </summary>
	public interface IInformalEdoDocumentFileStorageService
	{
		/// <summary>
		/// Сохраняет PDF по ключу, существующий файл с тем же ключом перезаписывается
		/// </summary>
		/// <param name="fileKey">Ключ файла в хранилище</param>
		/// <param name="pdf">Содержимое PDF</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Результат сохранения, пустое содержимое - ошибка</returns>
		Task<Result> SaveAsync(string fileKey, byte[] pdf, CancellationToken cancellationToken);

		/// <summary>
		/// Загружает PDF по ключу
		/// </summary>
		/// <param name="fileKey">Ключ файла в хранилище</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Содержимое PDF, пустой файл - ошибка</returns>
		Task<Result<byte[]>> GetAsync(string fileKey, CancellationToken cancellationToken);
	}
}
