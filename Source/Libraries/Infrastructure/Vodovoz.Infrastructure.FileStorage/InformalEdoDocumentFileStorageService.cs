using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Edo.Common.Errors;
using Edo.Common.FileStorage;
using QS.Project.DB;
using Vodovoz.Core.Application.FileStorage;
using Vodovoz.Core.Domain.Results;
using S3Errors = Vodovoz.Core.Application.Errors.S3;

namespace Vodovoz.Infrastructure.FileStorage
{
	internal sealed class InformalEdoDocumentFileStorageService : FileStorageByS3Base, IInformalEdoDocumentFileStorageService
	{
		private const int _copyBufferSize = 81920;

		private readonly IDatabaseConnectionSettings _databaseConnectionSettings;

		public InformalEdoDocumentFileStorageService(
			IS3FileStorageService s3FileStorageService,
			IDatabaseConnectionSettings databaseConnectionSettings)
			: base(s3FileStorageService)
		{
			_databaseConnectionSettings = databaseConnectionSettings
				?? throw new ArgumentNullException(nameof(databaseConnectionSettings));
		}

		protected override string BucketName => $"{_databaseConnectionSettings.DatabaseName.ToLower().Replace("_", "-")}-edo-containers";

		/// <inheritdoc/>
		public async Task<Result> SaveAsync(string fileKey, byte[] pdf, CancellationToken cancellationToken)
		{
			if(string.IsNullOrWhiteSpace(fileKey))
			{
				throw new ArgumentException("Не указан ключ файла", nameof(fileKey));
			}

			if(pdf == null || pdf.Length == 0)
			{
				return Result.Failure(InformalEdoDocumentFileStorageErrors.EmptyFile);
			}

			Result createResult;

			using(var stream = new MemoryStream(pdf, false))
			{
				createResult = await CreateFileAsync(fileKey, stream, cancellationToken);
			}

			if(createResult.IsSuccess || !createResult.Errors.Contains(S3Errors.FileAlreadyExists))
			{
				return createResult;
			}

			using(var stream = new MemoryStream(pdf, false))
			{
				return await UpdateFileAsync(fileKey, stream, cancellationToken);
			}
		}

		/// <inheritdoc/>
		public async Task<Result<byte[]>> GetAsync(string fileKey, CancellationToken cancellationToken)
		{
			if(string.IsNullOrWhiteSpace(fileKey))
			{
				throw new ArgumentException("Не указан ключ файла", nameof(fileKey));
			}

			var getResult = await GetFileAsync(fileKey, cancellationToken);

			if(getResult.IsFailure)
			{
				return Result.Failure<byte[]>(getResult.Errors);
			}

			byte[] pdf;

			using(var stream = getResult.Value)
			using(var buffer = new MemoryStream())
			{
				await stream.CopyToAsync(buffer, _copyBufferSize, cancellationToken);
				pdf = buffer.ToArray();
			}

			if(pdf.Length == 0)
			{
				return Result.Failure<byte[]>(InformalEdoDocumentFileStorageErrors.EmptyFile);
			}

			return Result.Success(pdf);
		}
	}
}
