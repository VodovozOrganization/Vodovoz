using Microsoft.Extensions.Logging;
using QS.DomainModel.UoW;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TrueMark.Contracts;
using TrueMark.Contracts.Responses;
using TrueMarkApi.Client;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.Interfaces.TrueMark;
using Vodovoz.Core.Domain.Organizations;
using Vodovoz.Core.Domain.Repositories;
using Vodovoz.Core.Domain.Results;
using Vodovoz.Core.Domain.TrueMark;
using Vodovoz.Core.Domain.TrueMark.TrueMarkProductCodes;
using Vodovoz.EntityRepositories.TrueMark;
using Vodovoz.Models.TrueMark;
using Vodovoz.Settings.Edo;
using VodovozBusiness.Domain.Client.Specifications;
using VodovozBusiness.Models.TrueMark;
using VodovozBusiness.Services.TrueMark;
using TrueMarkCodeErrors = Vodovoz.Core.Domain.Errors.TrueMarkCodeErrors;

namespace Vodovoz.Core.Application.TrueMark
{
	public class TrueMarkCodeService : ITrueMarkCodeService
	{
		private static IList<SourceProductCodeStatus> _successfullyUsedProductCodesStatuses = new List<SourceProductCodeStatus>
		{
			SourceProductCodeStatus.Accepted,
			SourceProductCodeStatus.Changed
		};

		private readonly ILogger<TrueMarkCodeService> _logger;
		private readonly IUnitOfWork _uow;
		private readonly ITrueMarkApiClient _trueMarkApiClient;
		private readonly OurCodesChecker _ourCodesChecker;
		private readonly ITrueMarkCodesChecker _trueMarkCodesChecker;
		private readonly TrueMarkCodeParser _trueMarkCodeParser;
		private readonly ITrueMarkTransportCodeFactory _trueMarkTransportCodeFactory;
		private readonly ITrueMarkGroupCodeFactory _trueMarkGroupCodeFactory;
		private readonly ITrueMarkIdentificationCodeFactory _trueMarkIdentificationCodeFactory;
		private readonly IStagingTrueMarkCodeFactory _stagingTrueMarkCodeFactory;
		private readonly IGenericRepository<TrueMarkIdentificationCode> _trueMarkIdentificationCodeRepository;
		private readonly IGenericRepository<TrueMarkProductCode> _trueMarkProductCodeRepository;
		private readonly IGenericRepository<TrueMarkGroupCode> _trueMarkGroupCodeRepository;
		private readonly IGenericRepository<TrueMarkTransportCode> _trueMarkTransportCodeRepository;
		private readonly IGenericRepository<StagingTrueMarkCode> _stagingTrueMarkCodeRepository;
		private readonly IGenericRepository<OrganizationEntity> _organizationRepository;
		private readonly ITrueMarkRepository _trueMarkRepository;
		private readonly IEdoSettings _edoSettings;

		public TrueMarkCodeService(
			ILogger<TrueMarkCodeService> logger,
			IUnitOfWork uow,
			ITrueMarkApiClient trueMarkApiClient,
			OurCodesChecker ourCodesChecker,
			ITrueMarkCodesChecker trueMarkCodesChecker,
			TrueMarkCodeParser trueMarkCodeParser,
			ITrueMarkTransportCodeFactory trueMarkTransportCodeFactory,
			ITrueMarkGroupCodeFactory trueMarkGroupCodeFactory,
			ITrueMarkIdentificationCodeFactory trueMarkIdentificationCodeFactory,
			IStagingTrueMarkCodeFactory stagingTrueMarkCodeFactory,
			IGenericRepository<TrueMarkIdentificationCode> trueMarkIdentificationCodeRepository,
			IGenericRepository<TrueMarkProductCode> trueMarkProductCodeRepository,
			IGenericRepository<TrueMarkGroupCode> trueMarkGroupCodeRepository,
			IGenericRepository<TrueMarkTransportCode> trueMarkTransportCodeRepository,
			IGenericRepository<StagingTrueMarkCode> stagingTrueMarkCodeRepository,
			IGenericRepository<OrganizationEntity> organizationRepository,
			ITrueMarkRepository trueMarkRepository,
			IEdoSettings edoSettings
			)
		{
			_logger = logger
				?? throw new ArgumentNullException(nameof(logger));
			_uow = uow
				?? throw new ArgumentNullException(nameof(uow));
			_trueMarkApiClient = trueMarkApiClient
				?? throw new ArgumentNullException(nameof(trueMarkApiClient));
			_ourCodesChecker = ourCodesChecker
				?? throw new ArgumentNullException(nameof(ourCodesChecker));
			_trueMarkCodesChecker = trueMarkCodesChecker
				?? throw new ArgumentNullException(nameof(trueMarkCodesChecker));
			_trueMarkCodeParser = trueMarkCodeParser
				?? throw new ArgumentNullException(nameof(trueMarkCodeParser));
			_trueMarkTransportCodeFactory = trueMarkTransportCodeFactory
				?? throw new ArgumentNullException(nameof(trueMarkTransportCodeFactory));
			_trueMarkGroupCodeFactory = trueMarkGroupCodeFactory
				?? throw new ArgumentNullException(nameof(trueMarkGroupCodeFactory));
			_trueMarkIdentificationCodeFactory = trueMarkIdentificationCodeFactory
				?? throw new ArgumentNullException(nameof(trueMarkIdentificationCodeFactory));
			_stagingTrueMarkCodeFactory = stagingTrueMarkCodeFactory
				?? throw new ArgumentNullException(nameof(stagingTrueMarkCodeFactory));
			_trueMarkIdentificationCodeRepository = trueMarkIdentificationCodeRepository
				?? throw new ArgumentNullException(nameof(trueMarkIdentificationCodeRepository));
			_trueMarkProductCodeRepository = trueMarkProductCodeRepository
				?? throw new ArgumentNullException(nameof(trueMarkProductCodeRepository));
			_trueMarkGroupCodeRepository = trueMarkGroupCodeRepository
				?? throw new ArgumentNullException(nameof(trueMarkGroupCodeRepository));
			_trueMarkTransportCodeRepository = trueMarkTransportCodeRepository
				?? throw new ArgumentNullException(nameof(trueMarkTransportCodeRepository));
			_stagingTrueMarkCodeRepository = stagingTrueMarkCodeRepository
				?? throw new ArgumentNullException(nameof(stagingTrueMarkCodeRepository));
			_organizationRepository = organizationRepository
				?? throw new ArgumentNullException(nameof(organizationRepository));
			_trueMarkRepository = trueMarkRepository
				?? throw new ArgumentNullException(nameof(trueMarkRepository));
			_edoSettings = edoSettings
				?? throw new ArgumentNullException(nameof(edoSettings));
		}

		public IList<SourceProductCodeStatus> SuccessfullyUsedProductCodesStatuses =>
			_successfullyUsedProductCodesStatuses;

		public async Task<Result> IsTrueMarkCodeValid(
			TrueMarkIdentificationCode trueMarkIdentificationCode,
			CancellationToken cancellationToken)
		{
			if(trueMarkIdentificationCode is null)
			{
				throw new ArgumentNullException(nameof(trueMarkIdentificationCode));
			}

			var result = await IsAllTrueMarkCodesValid(
				new List<TrueMarkIdentificationCode> { trueMarkIdentificationCode },
				cancellationToken);

			return result;
		}

		public async Task<Result> IsAllTrueMarkCodesValid(
			IEnumerable<TrueMarkIdentificationCode> trueMarkIdentificationCodes,
			CancellationToken cancellationToken)
		{
			if(trueMarkIdentificationCodes is null)
			{
				throw new ArgumentNullException(nameof(trueMarkIdentificationCodes));
			}

			try
			{
				var checkResults = await _trueMarkCodesChecker.CheckCodes(
					trueMarkIdentificationCodes,
					cancellationToken);

				return IsAllCodesValid(checkResults);
			}
			catch(TrueMarkException ex)
			{
				var error = TrueMarkCodeErrors.CreateTrueMarkApiRequestError(
					$"Запрос к API ЧЗ для проверки кода вернул ответ с ошибкой. " +
					$"{ex.Message}");
				_logger.LogError(ex, error.Message);
				return Result.Failure(error);
			}
			catch(Exception ex)
			{
				var error = TrueMarkCodeErrors.CreateTrueMarkApiRequestError(
					"При выполнении запроса к API ЧЗ для проверки кода возникла непредвиденная ошибка. " +
					"Обратитесь в техподдержку");
				_logger.LogError(ex, error.Message);
				return Result.Failure(error);
			}
		}

		private Result IsAllCodesValid(IDictionary<TrueMarkIdentificationCode, ProductInstanceStatus> checkResults)
		{
			foreach(var checkResult in checkResults)
			{
				if(checkResult.Value == null)
				{
					return Result.Failure(TrueMarkCodeErrors.TrueMarkCodeNotCheckedInTrueMark);
				}

				var isCodeValidResult = IsCodeValid(checkResult.Value);

				if(isCodeValidResult.IsFailure)
				{
					return isCodeValidResult;
				}
			}

			return Result.Success();
		}

		private Result IsAllCodesValid(IEnumerable<ProductInstanceStatus> productInstanceStatuses)
		{
			foreach(var productInstanceStatus in productInstanceStatuses)
			{
				var isCodeValidResult = IsCodeValid(productInstanceStatus);
				if(isCodeValidResult.IsFailure)
				{
					return isCodeValidResult;
				}
			}
			return Result.Success();
		}

		private Result IsCodeValid(ProductInstanceStatus productInstanceStatus)
		{
			if(productInstanceStatus == null)
			{
				return Result.Failure(TrueMarkCodeErrors.TrueMarkCodeNotCheckedInTrueMark);
			}

			var isIntroducedResult = IsCodeIntroduced(productInstanceStatus);
			if(isIntroducedResult.IsFailure)
			{
				return isIntroducedResult;
			}

			if(productInstanceStatus.GeneralPackageType == GeneralPackageType.Unit)
			{
				var isHasCorrectInnResult = IsCodeHasCorrectInn(productInstanceStatus);
				if(isHasCorrectInnResult.IsFailure)
				{
					return isHasCorrectInnResult;
				}

				var isNotExpiredResult = IsCodeNotExpired(productInstanceStatus);
				if(isNotExpiredResult.IsFailure)
				{
					return isNotExpiredResult;
				}
			}

			return Result.Success();
		}

		private Result IsCodeIntroduced(ProductInstanceStatus productInstanceStatus)
		{
			if(productInstanceStatus.Status == ProductInstanceStatusEnum.Introduced)
			{
				return Result.Success();
			}
			return Result.Failure(TrueMarkCodeErrors.TrueMarkCodeIsNotIntroduced);
		}

		private Result IsCodeHasCorrectInn(ProductInstanceStatus productInstanceStatus)
		{
			if(_ourCodesChecker.IsOurOrganizationOwner(productInstanceStatus.OwnerInn))
			{
				return Result.Success();
			}

			var error = TrueMarkCodeErrors.CreateTrueMarkCodeOwnerInnIsNotCorrect(productInstanceStatus.OwnerInn);
			return Result.Failure(error);
		}

		private Result IsCodeNotExpired(ProductInstanceStatus productInstanceStatus)
		{
			if(productInstanceStatus.ExpirationDate == null)
			{
				return Result.Failure(TrueMarkCodeErrors.TrueMarkCodeIsExpired);
			}

			var additionalDays = _edoSettings.GeneralExpireDateCheckAdditinalDays;
			if(productInstanceStatus.ExpirationDate.Value.AddDays(-additionalDays) >= DateTime.Today)
			{
				return Result.Success();
			}

			return Result.Failure(TrueMarkCodeErrors.TrueMarkCodeIsExpired);
		}

		public Result IsTrueMarkIdentificationCodeNotUsed(
			TrueMarkIdentificationCode trueMarkIdentificationCode,
			int exceptProductCodeId = 0)
		{
			if(trueMarkIdentificationCode is null)
			{
				throw new ArgumentNullException(nameof(trueMarkIdentificationCode));
			}

			var sameCodes = TrueMarkProductCodesHavingRequiredResultCode(
				trueMarkIdentificationCode.Id,
				exceptProductCodeId
			);
			var isCodeAlreadyUsed = sameCodes.Any();

			if(isCodeAlreadyUsed)
			{
				var error = TrueMarkCodeErrors.CreateTrueMarkCodeIsAlreadyUsed(trueMarkIdentificationCode.Id);
				return Result.Failure(error);
			}

			return Result.Success();
		}

		private IEnumerable<TrueMarkProductCode> TrueMarkProductCodesHavingRequiredResultCode(
			int resultCodeId,
			int exceptProductCodeId = 0
			)
		{
			return _trueMarkProductCodeRepository.Get(
				_uow,
				x => x.ResultCode.Id == resultCodeId
					&& _successfullyUsedProductCodesStatuses.Contains(x.SourceCodeStatus)
					&& (exceptProductCodeId == 0 || x.Id != exceptProductCodeId)
			);
		}

		public Result<TrueMarkAnyCode> TryGetSavedTrueMarkCodeByScannedCode(string scannedCode)
			=> TryGetSavedTrueMarkCodeByScannedCode(_uow, scannedCode);

		public Result<TrueMarkAnyCode> TryGetSavedTrueMarkCodeByScannedCode(IUnitOfWork uow, string scannedCode)
		{
			// Проверяем КИ
			if(_trueMarkIdentificationCodeRepository
				.Get(
					uow,
					x => x.RawCode == scannedCode && !x.IsInvalid,
					1)
				.FirstOrDefault() is TrueMarkIdentificationCode loadedIdentificationCode)
			{
				return Result.Success<TrueMarkAnyCode>(loadedIdentificationCode);
			}

			// Проверяем КИГУ
			if(_trueMarkGroupCodeRepository
				.Get(
					uow,
					x => x.RawCode == scannedCode && !x.IsInvalid,
					1)
				.FirstOrDefault() is TrueMarkGroupCode loadedGroupCode)
			{
				return Result.Success<TrueMarkAnyCode>(loadedGroupCode);
			}

			// Возможно КИТУ
			if(_trueMarkTransportCodeRepository
				.Get(
					uow,
					x => x.RawCode == scannedCode && !x.IsInvalid,
					1)
				.FirstOrDefault() is TrueMarkTransportCode loadedTransportCode)
			{
				return Result.Success<TrueMarkAnyCode>(loadedTransportCode);
			}

			return TrueMarkCodeErrors.MissingPersistedTrueMarkCode;
		}

		public Result<TrueMarkAnyCode> TryGetSavedTrueMarkCodeByScannedCode(IUnitOfWork uow, ITrueMarkCode parsedCode)
		{
			return TryGetSavedTrueMarkCodeByGtinAndSerialNumber(uow, parsedCode.Gtin, parsedCode.SerialNumber);
		}

		private Result<TrueMarkAnyCode> TryGetSavedTrueMarkCodeByGtinAndSerialNumber(IUnitOfWork uow, string gtin, string serialNumber)
		{
			// Проверяем КИ
			if(_trueMarkIdentificationCodeRepository
				   .Get(
					   uow,
					   x => x.Gtin == gtin
							&& x.SerialNumber == serialNumber
							&& !x.IsInvalid,
					   1)
				   .FirstOrDefault() is TrueMarkIdentificationCode loadedIdentificationCode)
			{
				return Result.Success<TrueMarkAnyCode>(loadedIdentificationCode);
			}

			// Проверяем КИГУ
			if(_trueMarkGroupCodeRepository
				   .Get(
					   uow,
					   x => x.GTIN == gtin
							&& x.SerialNumber == serialNumber
							&& !x.IsInvalid,
					   1)
				   .FirstOrDefault() is TrueMarkGroupCode loadedGroupCode)
			{
				return Result.Success<TrueMarkAnyCode>(loadedGroupCode);
			}

			return TrueMarkCodeErrors.MissingPersistedTrueMarkCode;
		}

		public async Task<Result<TrueMarkAnyCode>> GetTrueMarkCodeByScannedCode(IUnitOfWork uow, string scannedCode, CancellationToken cancellationToken = default)
		{
			if(_trueMarkCodeParser.TryParse(scannedCode, out var parsedCode))
			{
				var result = TryGetSavedTrueMarkCodeByScannedCode(uow, parsedCode);

				if(result.IsSuccess
					|| result.Errors.Any(x => x != TrueMarkCodeErrors.MissingPersistedTrueMarkCode))
				{
					return result;
				}
			}
			else
			{
				var result = TryGetSavedTrueMarkCodeByScannedCode(uow, scannedCode);

				if(result.IsSuccess
					|| result.Errors.Any(x => x != TrueMarkCodeErrors.MissingPersistedTrueMarkCode))
				{
					return result;
				}
			}

			// Не нашлось сохраненных кодов и нет других ошибок
			// пытаемся получить коды из API

			ProductInstancesInfoResponse productInstanceInfo = null;

			try
			{
				var requestCode = parsedCode is null ? scannedCode : $"01{parsedCode.Gtin}21{parsedCode.SerialNumber}";

				productInstanceInfo = await _trueMarkApiClient.GetProductInstanceInfoAsync(new string[] { requestCode }, cancellationToken);

				if(!(productInstanceInfo.InstanceStatuses?.FirstOrDefault() is ProductInstanceStatus productInstanceStatus))
				{
					_logger.LogError("Ошибка при запросе к API TrueMark, нет информации о коде");
					return Result.Failure<TrueMarkAnyCode>(Errors.TrueMarkApi.UnknownCode);
				}

				if(productInstanceStatus.Status == ProductInstanceStatusEnum.Emitted
					|| productInstanceStatus.Status == ProductInstanceStatusEnum.Applied
					|| productInstanceStatus.Status == ProductInstanceStatusEnum.AppliedPaid)
				{
					return Result.Failure<TrueMarkAnyCode>(Errors.TrueMarkApi.CodeNotInCorrectStatus);
				}

				// Источник истины по товарной группе — ответ ЧЗ.
				// Парсер мог определить группу неверно (например, код напитка с 93 разбирается парсером воды).
				ApplyActualProductGroup(parsedCode, productInstanceStatus);
			}
			catch(Exception ex)
			{
				_logger.LogError(ex, "Ошибка при запросе к API TrueMark");
				return Result.Failure<TrueMarkAnyCode>(Errors.TrueMarkApi.CallFailed);
			}

			if((!productInstanceInfo.InstanceStatuses?.Any() ?? true)
			   || !string.IsNullOrWhiteSpace(productInstanceInfo.ErrorMessage))
			{
				return Result.Failure<TrueMarkAnyCode>(Errors.TrueMarkApi.ErrorResponse);
			}

			ProductInstanceStatus instanceStatus = productInstanceInfo.InstanceStatuses.FirstOrDefault();

			if(instanceStatus == null)
			{
				_logger.LogError("Ошибка при запросе к API TrueMark, нет информации о коде, получен пустой список с информацией о кодах");
				return Result.Failure<TrueMarkAnyCode>(Errors.TrueMarkApi.UnknownCode);
			}

			TrueMarkAnyCode trueMarkAnyCode = null;

			switch(instanceStatus.GeneralPackageType)
			{
				case GeneralPackageType.Box:
					trueMarkAnyCode = _trueMarkTransportCodeFactory.CreateFromRawCode(scannedCode);
					break;
				case GeneralPackageType.Group:
					trueMarkAnyCode = _trueMarkGroupCodeFactory.CreateFromParsedCode(parsedCode);
					break;
				case GeneralPackageType.Unit:
					trueMarkAnyCode = _trueMarkIdentificationCodeFactory.CreateFromParsedCode(parsedCode);
					break;
			}

			if(trueMarkAnyCode is null)
			{
				_logger.LogError(
					"Не удалось определить код по отсканированному значению {ScannedCode}: неизвестный тип упаковки {PackageType}",
					scannedCode,
					instanceStatus.GeneralPackageType);

				return Result.Failure<TrueMarkAnyCode>(Errors.TrueMarkApi.UnknownCode);
			}
			if(trueMarkAnyCode.IsTrueMarkGroupCode || trueMarkAnyCode.IsTrueMarkTransportCode)
			{
				var createCodesResult = await CreateCodesAsync(_trueMarkApiClient, new ProductInstanceStatus[] { instanceStatus }, cancellationToken);

				if(createCodesResult.IsFailure)
				{
					return Result.Failure<TrueMarkAnyCode>(createCodesResult.Errors);
				}

				if(trueMarkAnyCode.IsTrueMarkTransportCode)
				{
					var innerCodes = createCodesResult.Value.ToArray();

					foreach(var innerCode in innerCodes)
					{
						if(innerCode.IsTrueMarkTransportCode)
						{
							trueMarkAnyCode.TrueMarkTransportCode.AddInnerTransportCode(innerCode.TrueMarkTransportCode);
						}

						if(innerCode.IsTrueMarkGroupCode)
						{
							trueMarkAnyCode.TrueMarkTransportCode.AddInnerGroupCode(innerCode.TrueMarkGroupCode);
						}

						if(innerCode.IsTrueMarkIdentificationCode)
						{
							trueMarkAnyCode.TrueMarkTransportCode.AddInnerIdentificationCode(innerCode.TrueMarkIdentificationCode);
						}
					}
				}

				if(trueMarkAnyCode.IsTrueMarkGroupCode)
				{
					var innerCodes = createCodesResult.Value.ToArray();

					foreach(var innerCode in innerCodes)
					{
						if(innerCode.IsTrueMarkGroupCode)
						{
							trueMarkAnyCode.TrueMarkGroupCode.AddInnerGroupCode(innerCode.TrueMarkGroupCode);
						}
						if(innerCode.IsTrueMarkIdentificationCode)
						{
							trueMarkAnyCode.TrueMarkGroupCode.AddInnerIdentificationCode(innerCode.TrueMarkIdentificationCode);
						}
					}
				}
			}

			return trueMarkAnyCode;
		}

		public TrueMarkAnyCode GetParentGroupCode(IUnitOfWork unitOfWork, TrueMarkAnyCode trueMarkAnyCode)
		{
			if(trueMarkAnyCode == null)
			{
				throw new ArgumentNullException(nameof(trueMarkAnyCode), "Передано пустое значение в параметр кода");
			}

			return trueMarkAnyCode.Match(
				transportCode =>
				{
					if(transportCode.ParentTransportCodeId != null)
					{
						return GetParentGroupCode(
							unitOfWork,
							_trueMarkTransportCodeRepository
								.Get(
									unitOfWork,
									x => x.Id == transportCode.ParentTransportCodeId,
									1)
								.FirstOrDefault());
					}

					return transportCode;
				},
				groupCode =>
				{
					if(groupCode.ParentTransportCodeId != null)
					{
						return GetParentGroupCode(
							unitOfWork,
							_trueMarkTransportCodeRepository
								.Get(
									unitOfWork,
									x => x.Id == groupCode.ParentTransportCodeId,
									1)
								.FirstOrDefault());
					}

					if(groupCode.ParentGroupCodeId != null)
					{
						return GetParentGroupCode(
							unitOfWork,
							_trueMarkGroupCodeRepository
								.Get(
									unitOfWork,
									x => x.Id == groupCode.ParentGroupCodeId,
									1)
								.FirstOrDefault());
					}

					return groupCode;
				},
				identificationCode =>
				{
					if(identificationCode.ParentGroupCodeId != null)
					{
						return GetParentGroupCode(unitOfWork,
							_trueMarkGroupCodeRepository
								.Get(
									unitOfWork,
									x => x.Id == identificationCode.ParentGroupCodeId,
									1)
								.FirstOrDefault());
					}

					if(identificationCode.ParentTransportCodeId != null)
					{
						return GetParentGroupCode(
							unitOfWork,
							_trueMarkTransportCodeRepository
								.Get(
									unitOfWork,
									x => x.Id == identificationCode.ParentTransportCodeId,
									1)
								.FirstOrDefault());
					}

					return identificationCode;
				});
		}

		private async Task<Result<IEnumerable<TrueMarkAnyCode>>> CreateCodesAsync(ITrueMarkApiClient truemarkClient, ProductInstanceStatus[] instanceStatuses, CancellationToken cancellationToken)
		{
			var nextIterationInstanceCodes = instanceStatuses
				.SelectMany(x => x.Childs);

			ProductInstanceStatus[] innerCodesCheckResults = null;

			List<TrueMarkAnyCode> newCodes = new List<TrueMarkAnyCode>();
			List<TrueMarkAnyCode> newInnerCodes = new List<TrueMarkAnyCode>();

			try
			{
				innerCodesCheckResults = (await truemarkClient.GetProductInstanceInfoAsync(nextIterationInstanceCodes, cancellationToken)).InstanceStatuses.ToArray();

				if(innerCodesCheckResults.Any())
				{
					var innerCodesResult = await CreateCodesAsync(truemarkClient, innerCodesCheckResults, cancellationToken);

					if(innerCodesResult.IsFailure)
					{
						return Result.Failure<IEnumerable<TrueMarkAnyCode>>(innerCodesResult.Errors);
					}

					newInnerCodes.AddRange(innerCodesResult.Value);
				}
			}
			catch(Exception ex)
			{
				_logger.LogError(ex, "Ошибка при запросе к API TrueMark");
				return Result.Failure<IEnumerable<TrueMarkAnyCode>>(Errors.TrueMarkApi.CallFailed);
			}

			foreach(var instanceStatus in innerCodesCheckResults)
			{
				if(!_ourCodesChecker.IsOurOrganizationOwner(instanceStatus.OwnerInn))
				{
					return Result.Failure<IEnumerable<TrueMarkAnyCode>>(TrueMarkCodeErrors.CreateTrueMarkCodeOwnerInnIsNotCorrect(instanceStatus.OwnerInn));
				}

				if(instanceStatus.GeneralPackageType == GeneralPackageType.Box)
				{
					newCodes.Add(_trueMarkTransportCodeFactory.CreateFromProductInstanceStatus(instanceStatus));
				}
				else if(instanceStatus.GeneralPackageType == GeneralPackageType.Group)
				{
					var savedGroupCode = FindSavedGroupCode(instanceStatus);
					newCodes.Add(savedGroupCode != null
						? (TrueMarkAnyCode)savedGroupCode
						: _trueMarkGroupCodeFactory.CreateFromProductInstanceStatus(instanceStatus));
				}
				else if(instanceStatus.GeneralPackageType == GeneralPackageType.Unit)
				{
					var savedIdentificationCode = FindSavedIdentificationCode(instanceStatus);
					newCodes.Add(savedIdentificationCode != null
						? (TrueMarkAnyCode)savedIdentificationCode
						: _trueMarkIdentificationCodeFactory.CreateFromProductInstanceStatus(instanceStatus));
				}
			}

			var newTransportCodes = newCodes
				.Where(x => x.IsTrueMarkTransportCode)
				.Select(x => x.TrueMarkTransportCode)
				.ToArray();

			var newGroupCodes = newCodes
				.Where(x => x.IsTrueMarkGroupCode)
				.Select(x => x.TrueMarkGroupCode)
				.ToArray();

			foreach(var innerCode in newInnerCodes)
			{
				innerCode.Match(
					transportCode =>
					{
						newTransportCodes
							.FirstOrDefault(ntc => innerCodesCheckResults
								.FirstOrDefault(iccr => iccr.Childs.Contains(transportCode.RawCode))
								?.IdentificationCode == ntc.RawCode)
							?.AddInnerTransportCode(transportCode);

						return true;
					},
					groupCode =>
					{
						newTransportCodes
							.FirstOrDefault(ntc => innerCodesCheckResults
								.FirstOrDefault(iccr => iccr.Childs.Contains(groupCode.IdentificationCode))
								?.IdentificationCode == ntc.RawCode)
							?.AddInnerGroupCode(groupCode);

						newGroupCodes
							.FirstOrDefault(ngc => innerCodesCheckResults
								.FirstOrDefault(iccr => iccr.Childs.Contains(groupCode.IdentificationCode))
								?.IdentificationCode == ngc.IdentificationCode)
							?.AddInnerGroupCode(groupCode);

						return true;
					},
					identificationCode =>
					{
						newTransportCodes
							.FirstOrDefault(ntc => innerCodesCheckResults
								.FirstOrDefault(iccr => iccr.Childs.Contains(identificationCode.RawCode))
								?.IdentificationCode == ntc.RawCode)
							?.AddInnerIdentificationCode(identificationCode);

						newGroupCodes
							.FirstOrDefault(ngc => innerCodesCheckResults
								.FirstOrDefault(iccr => iccr.Childs.Contains(identificationCode.IdentificationCode))
								?.IdentificationCode == ngc.IdentificationCode)
							?.AddInnerIdentificationCode(identificationCode);

						return true;
					});
			}

			newInnerCodes.Clear();
			return newCodes;
		}

		public async Task<Result<IDictionary<string, TrueMarkAnyCode>>> GetTrueMarkAnyCodesByScannedCodes(
			IEnumerable<string> scannedCodes,
			CancellationToken cancellationToken = default)
		{
			return await CreateTrueMarkAnyCodesByScannedCodesUsingDataFromTrueMark(scannedCodes, cancellationToken);
		}

		private async Task<Result<IDictionary<string, TrueMarkAnyCode>>> CreateTrueMarkAnyCodesByScannedCodesUsingDataFromTrueMark(
			IEnumerable<string> scannedCodes,
			CancellationToken cancellationToken)
		{
			var scannedCodesData = new Dictionary<string, TrueMarkAnyCode>();
			var codes = new List<TrueMarkAnyCode>();

			var requestCodesData = CreateRequestCodesDataByScannedCodes(scannedCodes);
			var requestCodesInstanseStatusesDataResult = await GetProductInstanceStatuses(requestCodesData.Keys, cancellationToken);

			if(requestCodesInstanseStatusesDataResult.IsFailure)
			{
				return Result.Failure<IDictionary<string, TrueMarkAnyCode>>(requestCodesInstanseStatusesDataResult.Errors);
			}

			var codesInstanseStatuses = requestCodesInstanseStatusesDataResult.Value.Select(x => x.Value).ToList();

			foreach(var codeInstanseStatusData in requestCodesInstanseStatusesDataResult.Value)
			{
				var requestCode = codeInstanseStatusData.Key;
				var instanceStatus = codeInstanseStatusData.Value;

				// Фабрика бросает исключение, если у группового или единичного кода нет группы,
				// поэтому отсекаем такой код здесь, оставаясь в контракте Result.
				if(instanceStatus.GeneralPackageType != GeneralPackageType.Box
					&& instanceStatus.ProductGroup is null)
				{
					_logger.LogError(
						"Для кода {IdentificationCode} ЧЗ не вернул товарную группу, группа не поддерживается",
						instanceStatus.IdentificationCode);

					return Result.Failure<IDictionary<string, TrueMarkAnyCode>>(
						TrueMarkCodeErrors.CreateProductGroupNotSupported(instanceStatus.IdentificationCode));
				}

				// Источник истины по товарной группе — ответ ЧЗ.
				// Парсер мог не участвовать или определить группу неверно.
				ITrueMarkCode requestParsedCode = null;
				if(requestCodesData.TryGetValue(requestCode, out var requestCodeData))
				{
					requestParsedCode = requestCodeData.ParsedCode;
				}

				ApplyActualProductGroup(requestParsedCode, instanceStatus);

				TrueMarkAnyCode trueMarkAnyCode = null;

				switch(instanceStatus.GeneralPackageType)
				{
					case GeneralPackageType.Box:
						trueMarkAnyCode = _trueMarkTransportCodeFactory.CreateFromRawCode(requestCode);
						break;
					case GeneralPackageType.Group:
						var parsedGroupCode = requestCodesData.ContainsKey(requestCode)
							? requestCodesData[requestCode].ParsedCode
							: null;

						// Если парсер не распознал групповой код (например, пришла строка без кода проверки),
						// ищем уже сохранённый код, чтобы не создавать дубль существующего.
						var savedGroupCode = parsedGroupCode == null ? FindSavedGroupCode(instanceStatus) : null;

						trueMarkAnyCode = parsedGroupCode != null
							? _trueMarkGroupCodeFactory.CreateFromParsedCode(parsedGroupCode)
							: savedGroupCode != null
								? (TrueMarkAnyCode)savedGroupCode
								: _trueMarkGroupCodeFactory.CreateFromProductInstanceStatus(instanceStatus);
						break;
					case GeneralPackageType.Unit:
						var parsedIdentificationCode = requestCodesData.ContainsKey(requestCode)
							? requestCodesData[requestCode].ParsedCode
							: null;

						// Если парсер код не распознал (например, пришёл код идентификации без кода проверки),
						// ищем уже сохранённый код, чтобы не создавать дубль существующего.
						var savedIdentificationCode = parsedIdentificationCode == null ? FindSavedIdentificationCode(instanceStatus) : null;

						trueMarkAnyCode = parsedIdentificationCode != null
							? _trueMarkIdentificationCodeFactory.CreateFromParsedCode(parsedIdentificationCode)
							: savedIdentificationCode != null
								? (TrueMarkAnyCode)savedIdentificationCode
								: _trueMarkIdentificationCodeFactory.CreateFromProductInstanceStatus(instanceStatus);
						break;
					default:
						trueMarkAnyCode = null;
						break;
				}

				if(trueMarkAnyCode != null)
				{
					codes.Add(trueMarkAnyCode);
				}

				if(!requestCodesData.TryGetValue(requestCode, out var scannedCodeData))
				{
					continue;
				}

				if(scannedCodesData.ContainsKey(scannedCodeData.ScannedCode))
				{
					continue;
				}

				scannedCodesData.Add(scannedCodeData.ScannedCode, trueMarkAnyCode);
			}

			var newTransportCodes = codes
				.Where(x => x.IsTrueMarkTransportCode)
				.Select(x => x.TrueMarkTransportCode)
				.ToArray();

			var newGroupCodes = codes
				.Where(x => x.IsTrueMarkGroupCode)
				.Select(x => x.TrueMarkGroupCode)
				.ToArray();

			foreach(var code in codes)
			{
				code.Match(
					transportCode =>
					{
						newTransportCodes
							.FirstOrDefault(ntc => codesInstanseStatuses
								.FirstOrDefault(iccr => iccr.Childs.Contains(transportCode.RawCode))
								?.IdentificationCode == ntc.RawCode)
							?.AddInnerTransportCode(transportCode);

						return true;
					},
					groupCode =>
					{
						newTransportCodes
							.FirstOrDefault(ntc => codesInstanseStatuses
								.FirstOrDefault(iccr => iccr.Childs.Contains(groupCode.IdentificationCode))
								?.IdentificationCode == ntc.RawCode)
							?.AddInnerGroupCode(groupCode);

						newGroupCodes
							.FirstOrDefault(ngc => codesInstanseStatuses
								.FirstOrDefault(iccr => iccr.Childs.Contains(groupCode.IdentificationCode))
								?.IdentificationCode == ngc.IdentificationCode)
							?.AddInnerGroupCode(groupCode);

						return true;
					},
					identificationCode =>
					{
						newTransportCodes
							.FirstOrDefault(ntc => codesInstanseStatuses
								.FirstOrDefault(iccr => iccr.Childs.Contains(identificationCode.IdentificationCode))
								?.IdentificationCode == ntc.RawCode)
							?.AddInnerIdentificationCode(identificationCode);

						newGroupCodes
							.FirstOrDefault(ngc => codesInstanseStatuses
								.FirstOrDefault(iccr => iccr.Childs.Contains(identificationCode.IdentificationCode))
								?.IdentificationCode == ngc.IdentificationCode)
							?.AddInnerIdentificationCode(identificationCode);

						return true;
					});
			}

			return scannedCodesData;
		}

		private IDictionary<string, (string ScannedCode, ITrueMarkCode ParsedCode)> CreateRequestCodesDataByScannedCodes(IEnumerable<string> scannedCodes)
		{
			IList<(string ScannedCode, string RequestCode, ITrueMarkCode ParsedCode)> codes = scannedCodes
				.Select(x => (x, _trueMarkCodeParser.TryParse(x, out var parsedCode) ? $"01{parsedCode.Gtin}21{parsedCode.SerialNumber}" : x, parsedCode))
				.ToList();

			var requestCodes = codes
				.GroupBy(x => x.RequestCode)
				.ToDictionary(x => x.Key, x => x.Select(c => (c.ScannedCode, c.ParsedCode)).FirstOrDefault());

			return requestCodes;
		}

		public Result<TrueMarkAnyCode> TryGetSavedTrueMarkAnyCode(IUnitOfWork uow, TrueMarkAnyCode trueMarkAnyCode)
		{
			Result<TrueMarkAnyCode> getSavedCodeResult = null;

			trueMarkAnyCode.Match(
					transportCode =>
					{
						getSavedCodeResult = TryGetSavedTrueMarkCodeByScannedCode(uow, transportCode.RawCode);
						return true;
					},
					groupCode =>
					{
						getSavedCodeResult = TryGetSavedTrueMarkCodeByGtinAndSerialNumber(uow, groupCode.GTIN, groupCode.SerialNumber);
						return true;
					},
					identificationCode =>
					{
						getSavedCodeResult = TryGetSavedTrueMarkCodeByGtinAndSerialNumber(uow, identificationCode.Gtin, identificationCode.SerialNumber);
						return true;
					});

			return getSavedCodeResult;
		}

		private async Task<Result<IDictionary<string, ProductInstanceStatus>>> GetProductInstanceStatuses(IEnumerable<string> requestCodes, CancellationToken cancellationToken)
		{
			var result = new Dictionary<string, ProductInstanceStatus>();

			while(requestCodes != null && requestCodes.Any())
			{
				var statusesResult = await RequestProductInstanceStatuses(requestCodes, cancellationToken);

				if(statusesResult.IsFailure)
				{
					return statusesResult;
				}

				foreach(var status in statusesResult.Value)
				{
					if(result.ContainsKey(status.Key))
					{
						continue;
					}
					result.Add(status.Key, status.Value);
				}

				requestCodes = statusesResult.Value
					.Select(x => x.Value)
					.Where(x => x.GeneralPackageType != GeneralPackageType.Unit)
					.SelectMany(x => x.Childs)
					.ToList();
			}

			return result;
		}

		private async Task<Result<IDictionary<string, ProductInstanceStatus>>> RequestProductInstanceStatuses(IEnumerable<string> requestCodes, CancellationToken cancellationToken)
		{
			var instancesStatuses = Enumerable.Empty<ProductInstanceStatus>();

			try
			{
				var productInstancesInfo = await _trueMarkApiClient.GetProductInstanceInfoAsync(requestCodes, cancellationToken);

				if(productInstancesInfo != null
					&& (productInstancesInfo.InstanceStatuses is null
					|| !productInstancesInfo.InstanceStatuses.Any())
					&& productInstancesInfo.NoCodesFound)
				{
					_logger.LogError("Ошибка при запросе к API TrueMark, нет информации о кодах");
					return Result.Failure<IDictionary<string, ProductInstanceStatus>>(Errors.TrueMarkApi.UnknownCode);
				}

				if(productInstancesInfo is null
					|| !string.IsNullOrWhiteSpace(productInstancesInfo.ErrorMessage))
				{
					_logger.LogError("Ошибка при запросе к Api TrueMark, ошибка в ответе от Api");
					return Result.Failure<IDictionary<string, ProductInstanceStatus>>(Errors.TrueMarkApi.ErrorResponse);
				}

				instancesStatuses = productInstancesInfo.InstanceStatuses;
			}
			catch(Exception ex)
			{
				_logger.LogError(ex, "Ошибка при запросе к API TrueMark");
				return Result.Failure<IDictionary<string, ProductInstanceStatus>>(Errors.TrueMarkApi.CallFailed);
			}

			var result = new Dictionary<string, ProductInstanceStatus>();

			foreach(var instanceStatus in instancesStatuses)
			{
				var requestCode = requestCodes.FirstOrDefault(rc => rc == instanceStatus.IdentificationCode);

				if(string.IsNullOrWhiteSpace(requestCode))
				{
					_logger.LogError(
						"В ответе ЧЗ код не совпал с запрошенным: {IdentificationCode}",
						instanceStatus.IdentificationCode);

					return Result.Failure<IDictionary<string, ProductInstanceStatus>>(Errors.TrueMarkApi.UnknownCode);
				}

				if(result.ContainsKey(requestCode))
				{
					continue;
				}

				result.Add(requestCode, instanceStatus);
			}

			return result;
		}

		public async Task<Result<StagingTrueMarkCode>> CreateStagingTrueMarkCode(
			IUnitOfWork uow,
			string scannedCode,
			StagingTrueMarkCodeRelatedDocumentType relatedDocumentType,
			int relatedDocumentId,
			int? orderItemId,
			CancellationToken cancellationToken = default)
		{
			var createCodeResult =
				await CreateStagingTrueMarkCodeByScannedCodeUsingDataFromTrueMark(
					scannedCode,
					relatedDocumentType,
					relatedDocumentId,
					orderItemId,
					cancellationToken);

			if(createCodeResult.IsFailure)
			{
				var error = createCodeResult.Errors.FirstOrDefault();
				return Result.Failure<StagingTrueMarkCode>(error);
			}

			var stagingTrueMarkCode = createCodeResult.Value;

			var existingRootCodeResult =
				await GetStagingTrueMarkCodeSavedDuplicates(uow, stagingTrueMarkCode, cancellationToken);

			if(existingRootCodeResult.IsFailure)
			{
				var error = existingRootCodeResult.Errors.FirstOrDefault();
				return Result.Failure<StagingTrueMarkCode>(error);
			}

			if(existingRootCodeResult.Value.Any())
			{
				return Result.Failure<StagingTrueMarkCode>(TrueMarkCodeErrors.StagingTrueMarkCodeDuplicate);
			}

			var existingInnerCodesResult =
				await GetStagingTrueMarkCodesSavedDuplicates(uow, stagingTrueMarkCode.AllCodes, cancellationToken);

			if(existingInnerCodesResult.IsFailure)
			{
				var error = existingInnerCodesResult.Errors.FirstOrDefault();
				return Result.Failure<StagingTrueMarkCode>(error);
			}

			if(existingInnerCodesResult.Value.Any())
			{
				foreach(var existingCode in existingInnerCodesResult.Value)
				{
					var getCodePredicate = StagingTrueMarkCodeSpecification.CreateForStagingCodeDuplicates(existingCode).Expression.Compile();

					var duplicatedAddingCode = stagingTrueMarkCode.AllCodes
						.FirstOrDefault(getCodePredicate);

					if(duplicatedAddingCode is null)
					{
						continue;
					}

					foreach(var code in stagingTrueMarkCode.AllCodes)
					{
						if(code.InnerCodes.Any(getCodePredicate))
						{
							code.RemoveInnerCode(duplicatedAddingCode);
							code.AddInnerCode(existingCode);
						}
					}
				}
			}

			return Result.Success(stagingTrueMarkCode);
		}

		public Result<StagingTrueMarkCode> GetSavedStagingTrueMarkCodeByScannedCode(
			IUnitOfWork uow,
			string scannedCode,
			StagingTrueMarkCodeRelatedDocumentType relatedDocumentType,
			int relatedDocumentId,
			int? orderItemId)
		{
			StagingTrueMarkCode stagingTrueMarkCode;

			if(_trueMarkCodeParser.TryParse(scannedCode, out var parsedCode))
			{
				stagingTrueMarkCode = _stagingTrueMarkCodeRepository.GetFirstOrDefault(
					uow,
					StagingTrueMarkCodeSpecification.CreateForRelatedDocumentOrderIdCodeData(
						false,
						parsedCode.SourceCode,
						parsedCode.Gtin,
						parsedCode.SerialNumber,
						relatedDocumentType,
						relatedDocumentId,
						orderItemId));
			}
			else
			{
				stagingTrueMarkCode = _stagingTrueMarkCodeRepository.GetFirstOrDefault(
					uow,
					StagingTrueMarkCodeSpecification.CreateForRelatedDocumentOrderIdCodeData(
						true,
						scannedCode,
						string.Empty,
						string.Empty,
						relatedDocumentType,
						relatedDocumentId,
						orderItemId));
			}

			if(stagingTrueMarkCode is null)
			{
				return Result.Failure<StagingTrueMarkCode>(TrueMarkCodeErrors.TrueMarkCodeForRouteListItemNotFound);
			}

			return Result.Success(stagingTrueMarkCode);
		}

		public async Task<Result<StagingTrueMarkCode>> CreateStagingTrueMarkCodeByScannedCodeUsingDataFromTrueMark(
			string scannedCode,
			StagingTrueMarkCodeRelatedDocumentType relatedDocumentType,
			int relatedDocumentId,
			int? orderItemId,
			CancellationToken cancellationToken = default
		)
		{
			var codes = new List<StagingTrueMarkCode>();

			var requestCodesData = CreateRequestCodesDataByScannedCodes(new List<string> { scannedCode });
			var requestCodesInstanceStatusesDataResult = await GetProductInstanceStatuses(requestCodesData.Keys, cancellationToken);

			if(requestCodesInstanceStatusesDataResult.IsFailure)
			{
				return Result.Failure<StagingTrueMarkCode>(requestCodesInstanceStatusesDataResult.Errors);
			}

			var codesInstanceStatuses = requestCodesInstanceStatusesDataResult.Value.Select(x => x.Value).ToList();

			var isAllCodesValidResult = IsAllCodesValid(codesInstanceStatuses.Where(x => x.GeneralPackageType == GeneralPackageType.Unit));

			if(isAllCodesValidResult.IsFailure)
			{
				return Result.Failure<StagingTrueMarkCode>(isAllCodesValidResult.Errors);
			}

			foreach(var codeInstanceStatusData in requestCodesInstanceStatusesDataResult.Value)
			{
				var requestCode = codeInstanceStatusData.Key;
				var instanceStatus = codeInstanceStatusData.Value;

				// Серийный номер обязателен для единичных и групповых кодов: без него код не идентифицируется,
				// а записи с пустым SerialNumber конфликтуют по ключу (Gtin, SerialNumber) и дают ложные дубли.
				// Для транспортного кода (Box) проверка не применяется: КИТУ разбирается из сырой строки,
				// GS1-серийника не содержит, и его отсутствие — норма, а не ошибка.
				var isUnitOrGroupPackage =
					instanceStatus.GeneralPackageType == GeneralPackageType.Unit
					|| instanceStatus.GeneralPackageType == GeneralPackageType.Group;

				if(isUnitOrGroupPackage
					&& string.IsNullOrEmpty(
						TrueMarkCodeHelper.ExtractSerialNumber(instanceStatus.IdentificationCode, instanceStatus.Gtin)))
				{
					_logger.LogError(
						"Не удалось извлечь серийный номер из кода {IdentificationCode}",
						instanceStatus.IdentificationCode);

					return Result.Failure<StagingTrueMarkCode>(
						TrueMarkCodeErrors.CreateSerialNumberNotExtracted(instanceStatus.IdentificationCode));
				}

				StagingTrueMarkCode code = null;
				ITrueMarkCode parsedCode = null;

				if(requestCodesData.TryGetValue(requestCode, out var requestCodeData))
				{
					parsedCode = requestCodeData.ParsedCode;
				}

				// Источник истины по товарной группе — ответ ЧЗ.
				// Парсер мог определить группу неверно (например, код напитка с 93 разбирается парсером воды).
				ApplyActualProductGroup(parsedCode, instanceStatus);

				switch(instanceStatus.GeneralPackageType)
				{
					case GeneralPackageType.Box:
						code = _stagingTrueMarkCodeFactory.CreateTransportCodeFromRawCode(requestCode, relatedDocumentType, relatedDocumentId, orderItemId);
						break;
					case GeneralPackageType.Group:
						if(instanceStatus.ProductGroup is null)
						{
							_logger.LogError(
								"Для кода {IdentificationCode} ЧЗ не вернул товарную группу, группа не поддерживается",
								instanceStatus.IdentificationCode);

							return Result.Failure<StagingTrueMarkCode>(TrueMarkCodeErrors.CreateProductGroupNotSupported(instanceStatus.IdentificationCode));
						}

						code =
							parsedCode != null
							? _stagingTrueMarkCodeFactory.CreateGroupCodeFromParsedCode(parsedCode, relatedDocumentType, relatedDocumentId, orderItemId)
							: _stagingTrueMarkCodeFactory.CreateGroupCodeFromProductInstanceStatus(instanceStatus, relatedDocumentType, relatedDocumentId, orderItemId);
						break;
					case GeneralPackageType.Unit:
						if(instanceStatus.ProductGroup is null)
						{
							_logger.LogError(
								"Для кода {IdentificationCode} ЧЗ не вернул товарную группу, группа не поддерживается",
								instanceStatus.IdentificationCode);

							return Result.Failure<StagingTrueMarkCode>(TrueMarkCodeErrors.CreateProductGroupNotSupported(instanceStatus.IdentificationCode));
						}

						code =
							parsedCode != null
							? _stagingTrueMarkCodeFactory.CreateIdentificationCodeFromParsedCode(parsedCode, relatedDocumentType, relatedDocumentId, orderItemId)
							: _stagingTrueMarkCodeFactory.CreateIdentificationCodeFromProductInstanceStatus(instanceStatus, relatedDocumentType, relatedDocumentId, orderItemId);
						break;
					default:
						_logger.LogError(
							"Для кода {IdentificationCode} ЧЗ вернул неизвестный тип упаковки: {PackageType}",
							instanceStatus.IdentificationCode,
							instanceStatus.GeneralPackageType);

						return Result.Failure<StagingTrueMarkCode>(Errors.TrueMarkApi.UnknownCode);
				}

				codes.Add(code);
			}

			var childToParentCodeInstanceStatuses = codesInstanceStatuses
				.SelectMany(status => status.Childs.Select(child => (Child: child, Parent: status.IdentificationCode)))
				.ToLookup(x => x.Child, x => x.Parent);

			var codeByIdentificationCode = codes.ToLookup(c => c.IdentificationCode);

			foreach(var code in codes)
			{
				var parentIdentificationCode = childToParentCodeInstanceStatuses[code.IdentificationCode].FirstOrDefault();

				if(parentIdentificationCode is null)
				{
					continue;
				}

				var parentCode = codeByIdentificationCode[parentIdentificationCode].FirstOrDefault();
				parentCode?.AddInnerCode(code);
			}

			var rootCode = codes.First(x => x.ParentCodeId == null);

			return rootCode;
		}

		private async Task<Result<IEnumerable<StagingTrueMarkCode>>> GetStagingTrueMarkCodesSavedDuplicates(
			IUnitOfWork uow,
			IEnumerable<StagingTrueMarkCode> codes,
			CancellationToken cancellationToken)
		{
			var existingCodes = new List<StagingTrueMarkCode>();

			if(!codes.Any())
			{
				return existingCodes;
			}

			var relatedDocumentType = codes.First().RelatedDocumentType;
			var relatedDocumentId = codes.First().RelatedDocumentId;

			var addedCodesResult = await _stagingTrueMarkCodeRepository.GetAsync(
				uow,
				c => c.RelatedDocumentType == relatedDocumentType && c.RelatedDocumentId == relatedDocumentId,
				cancellationToken: cancellationToken);

			if(addedCodesResult.IsFailure)
			{
				return addedCodesResult;
			}

			foreach(var code in codes)
			{
				var existingCodesPredicate = StagingTrueMarkCodeSpecification.CreateForStagingCodeDuplicates(code).Expression.Compile();

				existingCodes.AddRange(addedCodesResult.Value
					.Where(existingCodesPredicate)
					.ToList());
			}

			return existingCodes;
		}

		private async Task<Result<IEnumerable<StagingTrueMarkCode>>> GetStagingTrueMarkCodeSavedDuplicates(
			IUnitOfWork uow,
			StagingTrueMarkCode code,
			CancellationToken cancellationToken)
		{
			return await _stagingTrueMarkCodeRepository.GetAsync(
				uow,
				StagingTrueMarkCodeSpecification.CreateForStagingCodeDuplicates(code),
				cancellationToken: cancellationToken);
		}

		public async Task<Result> IsStagingTrueMarkCodeAlreadyUsed(
			IUnitOfWork uow,
			StagingTrueMarkCode stagingTrueMarkCode,
			CancellationToken cancellationToken = default)
		{
			var usedStagingCodes =
				await _trueMarkRepository.GetUsedTrueMarkStagingCodeByStagingTrueMarkCode(uow, stagingTrueMarkCode, cancellationToken);

			if(usedStagingCodes.Any())
			{
				var codesUsedOrderId = await _trueMarkRepository.GetOrderIdByStagingCode(uow, usedStagingCodes.First(), cancellationToken);
				return Result.Failure(TrueMarkCodeErrors.CreateTrueMarkCodeIsAlreadyUsedInOrder(codesUsedOrderId ?? 0));
			}

			var usedProductCodes =
				await _trueMarkRepository.GetUsedTrueMarkProductCodeByStagingTrueMarkCode(uow, stagingTrueMarkCode, cancellationToken);

			if(usedProductCodes.Any())
			{
				var codesUsedOrderId = await _trueMarkRepository.GetOrderIdByTrueMarkProductCode(uow, usedProductCodes.First(), cancellationToken);
				return Result.Failure(TrueMarkCodeErrors.CreateTrueMarkCodeIsAlreadyUsedInOrder(codesUsedOrderId ?? 0));
			}

			return Result.Success();
		}

		public async Task<IEnumerable<StagingTrueMarkCode>> GetAllTrueMarkStagingCodesByRelatedDocument(
			IUnitOfWork uow,
			StagingTrueMarkCodeRelatedDocumentType relatedDocumentType,
			int relatedDocumentId,
			CancellationToken cancellationToken = default)
		{
			var allCodesResult =
				await _stagingTrueMarkCodeRepository.GetAsync(
					uow,
					StagingTrueMarkCodeSpecification.CreateForRelatedDocument(relatedDocumentType, relatedDocumentId),
					cancellationToken: cancellationToken);

			return allCodesResult.Value;
		}

		public async Task<Result> DeleteAllTrueMarkStagingCodesByRelatedDocument(
			IUnitOfWork uow,
			StagingTrueMarkCodeRelatedDocumentType relatedDocumentType,
			int relatedDocumentId,
			CancellationToken cancellationToken = default)
		{
			var allCodesResult =
				await _stagingTrueMarkCodeRepository.GetAsync(
					uow,
					StagingTrueMarkCodeSpecification.CreateForRelatedDocument(relatedDocumentType, relatedDocumentId),
					cancellationToken: cancellationToken);

			var rootCodes = allCodesResult.Value
				.Where(x => x.ParentCodeId == null)
				.ToList();

			foreach(var rootCode in rootCodes)
			{
				await uow.DeleteAsync(rootCode, cancellationToken);
			}

			return Result.Success();
		}

		public async Task<Result<IEnumerable<TrueMarkAnyCode>>> CreateTrueMarkAnyCodesFromStagingCodes(
			IUnitOfWork uow,
			IEnumerable<StagingTrueMarkCode> stagingCodes,
			CancellationToken cancellationToken = default)
		{
			var codesData = await GetSavedOrCreateTrueMarkAnyCodesByStagingCodes(uow, stagingCodes, cancellationToken);

			var trueMarkAnyCodes = new List<TrueMarkAnyCode>();

			foreach(var stagingCode in stagingCodes)
			{
				if(!codesData.TryGetValue(stagingCode, out var trueMarkAnyCode))
				{
					throw new InvalidOperationException($"Код ЧЗ с Id {stagingCode.Id} не найден в сохраненных или созданных кодах.");
				}

				if(stagingCode.InnerCodes.Any())
				{
					foreach(var innerCode in stagingCode.InnerCodes)
					{
						if(!codesData.TryGetValue(innerCode, out var innerTrueMarkAnyCode))
						{
							throw new InvalidOperationException($"Внутренний код ЧЗ с Id {innerCode.Id} не найден в сохраненных или созданных кодах.");
						}
						trueMarkAnyCode.AddInnerTrueMarkAnyCode(innerTrueMarkAnyCode);
					}
				}

				if(stagingCode.ParentCodeId is null)
				{
					trueMarkAnyCodes.Add(trueMarkAnyCode);
				}
			}

			return Result.Success<IEnumerable<TrueMarkAnyCode>>(trueMarkAnyCodes);
		}

		private async Task<IDictionary<StagingTrueMarkCode, TrueMarkAnyCode>> GetSavedOrCreateTrueMarkAnyCodesByStagingCodes(
			IUnitOfWork uow,
			IEnumerable<StagingTrueMarkCode> stagingCodes,
			CancellationToken cancellationToken)
		{
			var transportSagingCodes = stagingCodes
				.Where(x => x.CodeType == StagingTrueMarkCodeType.Transport)
				.ToList();

			var groupStagingCodes = stagingCodes
				.Where(x => x.CodeType == StagingTrueMarkCodeType.Group)
				.ToList();

			var identificationStagingCodes = stagingCodes
				.Where(x => x.CodeType == StagingTrueMarkCodeType.Identification)
				.ToList();

			var codesData = new Dictionary<StagingTrueMarkCode, TrueMarkAnyCode>();

			if(transportSagingCodes.Any())
			{
				var transportCodesData =
					await GetSavedOrCreateTrueMarkAnyCodesByTransportStagingCodes(uow, transportSagingCodes, cancellationToken);

				foreach(var transportCodeData in transportCodesData)
				{
					if(codesData.ContainsKey(transportCodeData.Key))
					{
						continue;
					}
					codesData.Add(transportCodeData.Key, transportCodeData.Value);
				}
			}

			if(groupStagingCodes.Any())
			{
				var groupCodesData =
					await GetSavedOrCreateTrueMarkAnyCodesByGroupStagingCodes(uow, groupStagingCodes, cancellationToken);

				foreach(var groupCodeData in groupCodesData)
				{
					if(codesData.ContainsKey(groupCodeData.Key))
					{
						continue;
					}
					codesData.Add(groupCodeData.Key, groupCodeData.Value);
				}
			}

			if(identificationStagingCodes.Any())
			{
				var identificationCodesData =
					await GetSavedOrCreateTrueMarkAnyCodesByIdentificationStagingCodes(uow, identificationStagingCodes, cancellationToken);

				foreach(var identificationCodeData in identificationCodesData)
				{
					if(codesData.ContainsKey(identificationCodeData.Key))
					{
						continue;
					}
					codesData.Add(identificationCodeData.Key, identificationCodeData.Value);
				}
			}

			return codesData;
		}

		private async Task<IDictionary<StagingTrueMarkCode, TrueMarkAnyCode>> GetSavedOrCreateTrueMarkAnyCodesByTransportStagingCodes(
			IUnitOfWork uow,
			IEnumerable<StagingTrueMarkCode> stagingCodes,
			CancellationToken cancellationToken)
		{
			if(stagingCodes.Any(x => x.CodeType != StagingTrueMarkCodeType.Transport))
			{
				throw new ArgumentException(
					"Метод поддерживает только транспортные коды ЧЗ, переданы коды других типов",
					nameof(stagingCodes));
			}

			var savedCodesResult = await _trueMarkTransportCodeRepository
				.GetAsync(
					uow,
					TrueMarkTransportCodeSpecification.CreateForRawCodes(stagingCodes.Select(x => x.RawCode)),
					cancellationToken: cancellationToken);

			if(savedCodesResult.IsFailure)
			{
				var error = savedCodesResult.Errors.FirstOrDefault();
				throw new InvalidOperationException($"Ошибка при получении сохраненных транспортных кодов ЧЗ: {error?.Message}");
			}

			var savedCodes = savedCodesResult.Value.ToDictionary(x => x.RawCode);

			var codesData = new Dictionary<StagingTrueMarkCode, TrueMarkAnyCode>();

			foreach(var stagingCode in stagingCodes)
			{
				if(savedCodes.TryGetValue(stagingCode.RawCode, out var savedCode))
				{
					codesData.Add(stagingCode, savedCode);
				}
				else
				{
					var newTrueMarkAnyCode = _trueMarkTransportCodeFactory.CreateFromStagingCode(stagingCode);
					codesData.Add(stagingCode, newTrueMarkAnyCode);
				}
			}

			return codesData;
		}

		private async Task<IDictionary<StagingTrueMarkCode, TrueMarkAnyCode>> GetSavedOrCreateTrueMarkAnyCodesByGroupStagingCodes(
			IUnitOfWork uow,
			IEnumerable<StagingTrueMarkCode> stagingCodes,
			CancellationToken cancellationToken)
		{
			if(stagingCodes.Any(x => x.CodeType != StagingTrueMarkCodeType.Group))
			{
				throw new ArgumentException(
					"Метод поддерживает только групповые коды ЧЗ, переданы коды других типов",
					nameof(stagingCodes));
			}

			var savedCodesResult = await _trueMarkGroupCodeRepository
				.GetAsync(
					uow,
					TrueMarkGroupCodeSpecification.CreateForSerialNumbers(stagingCodes.Select(x => x.SerialNumber)),
					cancellationToken: cancellationToken);

			if(savedCodesResult.IsFailure)
			{
				var error = savedCodesResult.Errors.FirstOrDefault();
				throw new InvalidOperationException($"Ошибка при получении сохраненных групповых кодов ЧЗ: {error?.Message}");
			}

			var savedCodes = savedCodesResult.Value.ToDictionary(x => (x.SerialNumber, x.GTIN));

			var codesData = new Dictionary<StagingTrueMarkCode, TrueMarkAnyCode>();

			foreach(var stagingCode in stagingCodes)
			{
				if(savedCodes.TryGetValue((stagingCode.SerialNumber, stagingCode.Gtin), out var savedCode))
				{
					codesData.Add(stagingCode, savedCode);
				}
				else
				{
					var newTrueMarkAnyCode = _trueMarkGroupCodeFactory.CreateFromStagingCode(stagingCode);
					codesData.Add(stagingCode, newTrueMarkAnyCode);
				}
			}

			return codesData;
		}

		private async Task<IDictionary<StagingTrueMarkCode, TrueMarkAnyCode>> GetSavedOrCreateTrueMarkAnyCodesByIdentificationStagingCodes(
			IUnitOfWork uow,
			IEnumerable<StagingTrueMarkCode> stagingCodes,
			CancellationToken cancellationToken)
		{
			if(stagingCodes.Any(x => x.CodeType != StagingTrueMarkCodeType.Identification))
			{
				throw new ArgumentException(
					"Метод поддерживает только индивидуальные коды ЧЗ, переданы коды других типов",
					nameof(stagingCodes));
			}

			var savedCodesResult = await _trueMarkIdentificationCodeRepository
				.GetAsync(
					uow,
					TrueMarkIdentificationCodeSpecification.CreateForSerialNumbers(stagingCodes.Select(x => x.SerialNumber)),
					cancellationToken: cancellationToken);

			if(savedCodesResult.IsFailure)
			{
				var error = savedCodesResult.Errors.FirstOrDefault();
				throw new InvalidOperationException($"Ошибка при получении сохраненных индивидуальных кодов ЧЗ: {error?.Message}");
			}

			var savedCodes = savedCodesResult.Value.ToDictionary(x => (x.SerialNumber, x.Gtin));

			var codesData = new Dictionary<StagingTrueMarkCode, TrueMarkAnyCode>();

			foreach(var stagingCode in stagingCodes)
			{
				if(savedCodes.TryGetValue((stagingCode.SerialNumber, stagingCode.Gtin), out var savedCode))
				{
					codesData.Add(stagingCode, savedCode);
				}
				else
				{
					var newTrueMarkAnyCode = _trueMarkIdentificationCodeFactory.CreateFromStagingCode(stagingCode);
					codesData.Add(stagingCode, newTrueMarkAnyCode);
				}
			}

			return codesData;
		}

		/// <summary>
		/// Ищет уже сохранённый код идентификации по GTIN и серийному номеру из ответа ЧЗ.
		/// Нужно для кодов, которые парсер не распознал: например, когда пришёл только
		/// код идентификации без кода проверки (из ЧЗ или 1С) либо строка в нестандартном виде.
		/// Без поиска сервис создаёт новый код и падает на уникальном <c>raw_code</c>.
		/// </summary>
		private TrueMarkIdentificationCode FindSavedIdentificationCode(ProductInstanceStatus instanceStatus)
		{
			var serialNumber = TrueMarkCodeHelper.ExtractSerialNumber(instanceStatus.IdentificationCode, instanceStatus.Gtin);

			if(string.IsNullOrWhiteSpace(serialNumber))
			{
				return null;
			}

			return _trueMarkIdentificationCodeRepository
				.Get(_uow, x => x.Gtin == instanceStatus.Gtin && x.SerialNumber == serialNumber, 1)
				.FirstOrDefault();
		}

		/// <summary>
		/// Ищет уже сохранённый групповой код по GTIN и серийному номеру из ответа ЧЗ.
		/// Нужно для кодов, которые парсер не распознал, чтобы не создавать дубль существующего кода.
		/// </summary>
		private TrueMarkGroupCode FindSavedGroupCode(ProductInstanceStatus instanceStatus)
		{
			var serialNumber = TrueMarkCodeHelper.ExtractSerialNumber(instanceStatus.IdentificationCode, instanceStatus.Gtin);

			if(string.IsNullOrWhiteSpace(serialNumber))
			{
				return null;
			}

			return _trueMarkGroupCodeRepository
				.Get(_uow, x => x.GTIN == instanceStatus.Gtin && x.SerialNumber == serialNumber, 1)
				.FirstOrDefault();
		}

		/// <summary>
		/// Проставляет распознанному коду товарную группу из ответа ЧЗ.
		/// ЧЗ — источник истины по группе. Структура кодов воды и напитков одинаковая
		/// (01&lt;GTIN&gt;21&lt;серийник&gt; + код проверки), поэтому парсер воды разбирает
		/// и коды напитков, определяя для них группу water.
		/// </summary>
		private void ApplyActualProductGroup(ITrueMarkCode parsedCode, ProductInstanceStatus instanceStatus)
		{
			if(parsedCode == null || !instanceStatus.ProductGroup.HasValue)
			{
				return;
			}

			if(parsedCode.ProductGroup == instanceStatus.ProductGroup.Value)
			{
				return;
			}

			_logger.LogWarning(
				"Товарная группа кода {IdentificationCode}: парсер определил {ParsedGroup}, а ЧЗ вернул {RepoGroup}. Используем группу ЧЗ",
				instanceStatus.IdentificationCode,
				parsedCode.ProductGroup,
				instanceStatus.ProductGroup.Value);

			parsedCode.ProductGroup = instanceStatus.ProductGroup.Value;
		}
	}
}
