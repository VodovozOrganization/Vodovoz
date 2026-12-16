using Edo.Transport;
using FluentNHibernate.Conventions;
using MassTransit;
using Microsoft.Extensions.Logging;
using MoreLinq;
using NHibernate;
using QS.DomainModel.UoW;
using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.Errors;
using Vodovoz.Core.Domain.Logistics;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Core.Domain.Repositories;
using Vodovoz.Core.Domain.Results;
using Vodovoz.Core.Domain.TrueMark;
using Vodovoz.Core.Domain.TrueMark.TrueMarkProductCodes;
using Vodovoz.EntityRepositories.Orders;
using Vodovoz.EntityRepositories.TrueMark;
using VodovozBusiness.EntityRepositories.Edo;
using VodovozBusiness.Services.TrueMark;

namespace ScannedTrueMarkCodesDelayedProcessing.Library.Services
{
	public class ScannedCodesDelayedProcessingService
	{
		private readonly IList<string> _unknownCodeErrors = new List<string>
		{
			Vodovoz.Core.Application.Errors.TrueMarkApi.UnknownCode.Code,
			TrueMarkCodeErrors.ProductGroupNotSupported.Code
		};

		private readonly ILogger<ScannedCodesDelayedProcessingService> _logger;
		private readonly IUnitOfWorkFactory _unitOfWorkFactory;
		private readonly IRouteListItemTrueMarkProductCodesProcessingService _routeListItemTrueMarkProductCodesProcessingService;
		private readonly ITrueMarkCodeService _trueMarkCodeService;
		private readonly IEdoDocflowRepository _edoDocflowRepository;
		private readonly IOrderRepository _orderRepository;
		private readonly IGenericRepository<TrueMarkProductCode> _productCodeRepository;
		private readonly IGenericRepository<RouteListItemEntity> _routeListItemRepository;
		private readonly ITrueMarkRepository _trueMarkRepository;
		private readonly IEdoRequestCreatedEventPublisher _edoRequestCreatedEventPublisher;
		private readonly ITrueMarkCodesPoolCleanupService _trueMarkCodesPoolCleanupService;

		public ScannedCodesDelayedProcessingService(
			ILogger<ScannedCodesDelayedProcessingService> logger,
			IUnitOfWorkFactory unitOfWorkFactory,
			IRouteListItemTrueMarkProductCodesProcessingService routeListItemTrueMarkProductCodesProcessingService,
			ITrueMarkCodeService trueMarkCodeService,
			IEdoDocflowRepository edoDocflowRepository,
			IOrderRepository orderRepository,
			IGenericRepository<TrueMarkProductCode> productCodeRepository,
			IGenericRepository<RouteListItemEntity> routeListItemRepository,
			ITrueMarkRepository trueMarkRepository,
			IEdoRequestCreatedEventPublisher edoRequestCreatedEventPublisher,
			ITrueMarkCodesPoolCleanupService trueMarkCodesPoolCleanupService)
		{
			_logger =
				logger ?? throw new System.ArgumentNullException(nameof(logger));
			_unitOfWorkFactory =
				unitOfWorkFactory ?? throw new System.ArgumentNullException(nameof(unitOfWorkFactory));
			_routeListItemTrueMarkProductCodesProcessingService =
				routeListItemTrueMarkProductCodesProcessingService ?? throw new System.ArgumentNullException(nameof(routeListItemTrueMarkProductCodesProcessingService));
			_trueMarkCodeService =
				trueMarkCodeService ?? throw new ArgumentNullException(nameof(trueMarkCodeService));
			_edoDocflowRepository =
				edoDocflowRepository ?? throw new ArgumentNullException(nameof(edoDocflowRepository));
			_orderRepository =
				orderRepository ?? throw new ArgumentNullException(nameof(orderRepository));
			_productCodeRepository =
				productCodeRepository ?? throw new ArgumentNullException(nameof(productCodeRepository));
			_routeListItemRepository =
				routeListItemRepository ?? throw new ArgumentNullException(nameof(routeListItemRepository));
			_trueMarkRepository =
				trueMarkRepository ?? throw new ArgumentNullException(nameof(trueMarkRepository));
			_edoRequestCreatedEventPublisher = edoRequestCreatedEventPublisher
				?? throw new ArgumentNullException(nameof(edoRequestCreatedEventPublisher));
			_trueMarkCodesPoolCleanupService = trueMarkCodesPoolCleanupService
				?? throw new ArgumentNullException(nameof(trueMarkCodesPoolCleanupService));
		}

		public async Task ProcessScannedCodesAsync(CancellationToken cancellationToken)
		{
			var notProcessedCodesRouteListAddressIds = await GetNotProcessedDriversScannedCodesRouteListAddressIds(cancellationToken);

			if(!notProcessedCodesRouteListAddressIds.Any())
			{
				_logger.LogInformation("Нет отсканированных кодов ЧЗ для обработки. Ожидаем следующего запуска.");
				return;
			}

			foreach(var routeListAddressId in notProcessedCodesRouteListAddressIds)
			{
				try
				{
					await ProcessDriverScannedCodesByRouteListAddressId(routeListAddressId, cancellationToken);
				}
				catch(OperationCanceledException) when(cancellationToken.IsCancellationRequested)
				{
					throw;
				}
				catch(Exception ex)
				{
					_logger.LogError(
						ex,
						"Ошибка при обработке отсканированных кодов ЧЗ для адреса МЛ {RouteListAddressId}. Exception: {ExceptionMessage}",
						routeListAddressId,
						ex.Message);
				}
			}
		}

		private async Task ProcessDriverScannedCodesByRouteListAddressId(int routeListAddressId, CancellationToken cancellationToken)
		{
			using(var uow = _unitOfWorkFactory.CreateWithoutRoot(nameof(ScannedCodesDelayedProcessingService)))
			{
				var scannedCodesData = await _edoDocflowRepository
					.GetNotProcessedDriversScannedCodesDataByRouteListItemId(uow, routeListAddressId, cancellationToken);

				if(!scannedCodesData.Any())
				{
					_logger.LogInformation("Нет отсканированных кодов ЧЗ для обработки для адреса МЛ {RouteListItemId}", routeListAddressId);
					return;
				}

				_logger.LogInformation("Обработка отсканированных кодов ЧЗ адреса МЛ {RouteListItemId} количество: {Count}",
					routeListAddressId,
					scannedCodesData.Count());

				var routeListAddress = _routeListItemRepository.GetFirstOrDefault(uow, x => x.Id == routeListAddressId);

				if(routeListAddress is null)
				{
					_logger.LogWarning("Не найден адрес МЛ с идентификатором {RouteListItemId}", routeListAddressId);
					return;
				}

				// В ситуациях, когда водитель сканирует транспортный код в заказе для собственных нужд,
				// экземплярные коды, входящие в его состав пересылаются нам, причем коды поступают обрезанные (без чек-кода) 
				// и со спецсимволами \u001d в начале и конце
				// Это поведение неправильно, но пока решено оставить так
				// Но чтобы коды обрабатывались в дальнейшем корректно (в TrueMarkIdentificationCodeFactory в начало и конец добавляются спецсимволы),
				// нужно удалить спецсимволы, которые уже есть в начале и конце обрезанного кода
				scannedCodesData
					.ForEach(x => x.DriversScannedCode.RawCode = RemoveSpecialSymbolsIfNeed(x.DriversScannedCode.RawCode));

				await CheckScannedCodesAndAddToRouteListItems(uow, scannedCodesData, routeListAddress, cancellationToken);

				var newEdoRequests =
					await CreateEdoRequests(uow, routeListAddress, scannedCodesData.Select(x => x.DriversScannedCode), cancellationToken);

				// События пишутся в outbox транзакции uow и уйдут после Commit вместе с заявками
				foreach(var newEdoRequest in newEdoRequests)
				{
					await _edoRequestCreatedEventPublisher.Publish(
						uow,
						newEdoRequest.Id,
						"Обработка отсканированных кодов ЧЗ",
						cancellationToken);
				}

				if(uow.HasChanges)
				{
					await uow.CommitAsync(cancellationToken);
				}

				_logger.LogInformation("Обработка отсканированных кодов ЧЗ завершена");
			}
		}

		private async Task<IEnumerable<int>> GetNotProcessedDriversScannedCodesRouteListAddressIds(CancellationToken cancellationToken)
		{
			using(var uow = _unitOfWorkFactory.CreateWithoutRoot(nameof(ScannedCodesDelayedProcessingService)))
			{
				return await _edoDocflowRepository.GetNotProcessedDriversScannedCodesRouteListAddressIds(uow, cancellationToken);
			}
		}

		private async Task CheckScannedCodesAndAddToRouteListItems(
			IUnitOfWork uow,
			IEnumerable<DriversScannedCodeDataNode> scannedCodesData,
			RouteListItemEntity routeListAddress,
			CancellationToken cancellationToken)
		{
			var routeListItemScannedCodes = scannedCodesData
				.GroupBy(x => x.OrderItem)
				.ToDictionary(x => x.Key, x => x.Select(c => c.DriversScannedCode).ToList());

			var addedCodeKeys = await _routeListItemTrueMarkProductCodesProcessingService
				.GetAddedSourceCodeKeysAsync(uow, routeListAddress.Id, cancellationToken);

			foreach(var routeListItemScannedCode in routeListItemScannedCodes)
			{
				var scannedTrueMarkAnyCodesDataResult = await GetTrueMarkCodesByScannedCodes(
				routeListItemScannedCode.Value,
				cancellationToken);

				if(scannedTrueMarkAnyCodesDataResult.IsFailure)
				{
					foreach(var driversScannedCode in routeListItemScannedCode.Value)
					{
						var firstError = scannedTrueMarkAnyCodesDataResult.Errors.FirstOrDefault();

						var unknownCode =
							firstError != null
							&& _unknownCodeErrors.Contains(firstError.Code);

						driversScannedCode.DriversScannedTrueMarkCodeStatus = DriversScannedTrueMarkCodeStatus.Error;
						driversScannedCode.DriversScannedTrueMarkCodeError =
							unknownCode
							? DriversScannedTrueMarkCodeError.NotTrueMarkCode
							: DriversScannedTrueMarkCodeError.TrueMarkApiRequestError;

						await uow.SaveAsync(driversScannedCode, cancellationToken: cancellationToken);
					}

					continue;
				}

				var scannedTrueMarkAnyCodesData = scannedTrueMarkAnyCodesDataResult.Value;

				scannedTrueMarkAnyCodesData =
					await RemoveScannedCodesDuplicates(uow, scannedTrueMarkAnyCodesData, cancellationToken);

				scannedTrueMarkAnyCodesData =
					await RemoveNotTrueMarkCodes(uow, scannedTrueMarkAnyCodesData, cancellationToken);

				scannedTrueMarkAnyCodesData =
					await RemoveLowLevelCodesScannedDuplicates(uow, scannedTrueMarkAnyCodesData, cancellationToken);

				await AddCheckCodeToSavedCodeFromScannedCode(uow, scannedTrueMarkAnyCodesData, cancellationToken);

				scannedTrueMarkAnyCodesData =
					await RemoveExistingTransportGroupCodesAndCheckIdentificationCodes(uow, scannedTrueMarkAnyCodesData, cancellationToken);

				await AddCodesToRouteListItem(
					uow,
					scannedTrueMarkAnyCodesData,
					routeListAddress,
					routeListItemScannedCode.Key.Id,
					addedCodeKeys,
					cancellationToken);
			}
		}

		private async Task<IDictionary<DriversScannedTrueMarkCode, TrueMarkAnyCode>> RemoveScannedCodesDuplicates(
			IUnitOfWork uow,
			IDictionary<DriversScannedTrueMarkCode, TrueMarkAnyCode> codesData,
			CancellationToken cancellationToken)
		{
			var codesToRemove = codesData
				.GroupBy(x => x.Key.RawCode)
				.Where(g => g.Count() > 1)
				.SelectMany(g => g.Skip(1))
				.ToList();

			foreach(var codeData in codesToRemove)
			{
				var driversScannedCode = codeData.Key;

				_logger.LogInformation(
					"Выбрасываем отсканированный водителем кода ЧЗ {ScannedCodeId} т.к. один и тот же код был отсканирован несколько раз",
					driversScannedCode.Id);

				driversScannedCode.DriversScannedTrueMarkCodeStatus = DriversScannedTrueMarkCodeStatus.Error;
				driversScannedCode.DriversScannedTrueMarkCodeError = DriversScannedTrueMarkCodeError.Duplicate;

				await uow.SaveAsync(driversScannedCode, cancellationToken: cancellationToken);

				codesData.Remove(codeData.Key);
			}

			return codesData;
		}

		private async Task<IDictionary<DriversScannedTrueMarkCode, TrueMarkAnyCode>> RemoveNotTrueMarkCodes(
			IUnitOfWork uow,
			IDictionary<DriversScannedTrueMarkCode, TrueMarkAnyCode> codesData,
			CancellationToken cancellationToken)
		{
			var codesToRemove = codesData
				.Where(c => c.Value is null)
				.ToList();

			foreach(var codeData in codesToRemove)
			{
				var driversScannedCode = codeData.Key;

				_logger.LogInformation(
					"Выбрасываем отсканированный водителем код ЧЗ {ScannedCodeId} из-за отсутствия сведений о коде в ЧЗ",
					driversScannedCode.Id);

				driversScannedCode.DriversScannedTrueMarkCodeStatus = DriversScannedTrueMarkCodeStatus.Error;
				driversScannedCode.DriversScannedTrueMarkCodeError = DriversScannedTrueMarkCodeError.NotTrueMarkCode;

				await uow.SaveAsync(driversScannedCode, cancellationToken: cancellationToken);

				codesData.Remove(codeData.Key);
			}

			return codesData;
		}

		private async Task<IDictionary<DriversScannedTrueMarkCode, TrueMarkAnyCode>> RemoveExistingTransportGroupCodesAndCheckIdentificationCodes(
			IUnitOfWork uow,
			IDictionary<DriversScannedTrueMarkCode, TrueMarkAnyCode> codesData,
			CancellationToken cancellationToken)
		{
			var codesToRemove = new List<DriversScannedTrueMarkCode>();

			foreach(var codeData in codesData)
			{
				var driversScannedCode = codeData.Key;
				var trueMarkAnyCode = codeData.Value;

				var getSavedTrueMarkCodeResult =
					_trueMarkCodeService.TryGetSavedTrueMarkAnyCode(uow, trueMarkAnyCode);

				if(getSavedTrueMarkCodeResult.IsFailure)
				{
					continue;
				}

				if(trueMarkAnyCode.IsTrueMarkTransportCode || trueMarkAnyCode.IsTrueMarkGroupCode)
				{
					codesToRemove.Add(driversScannedCode);
					continue;
				}

				codesData[driversScannedCode] = getSavedTrueMarkCodeResult.Value;
			}

			foreach(var codeToRemove in codesToRemove)
			{
				_logger.LogInformation(
					"Выбрасываем отсканированный водителем код ЧЗ {ScannedCodeId} из-за наличия кода в базе",
					codeToRemove.Id);

				codeToRemove.DriversScannedTrueMarkCodeStatus = DriversScannedTrueMarkCodeStatus.Error;
				codeToRemove.DriversScannedTrueMarkCodeError = DriversScannedTrueMarkCodeError.Duplicate;

				await uow.SaveAsync(codeToRemove, cancellationToken: cancellationToken);

				codesData.Remove(codeToRemove);
			}

			return codesData;
		}

		private async Task AddCheckCodeToSavedCodeFromScannedCode(
			IUnitOfWork unitOfWork,
			IDictionary<DriversScannedTrueMarkCode, TrueMarkAnyCode> codesData,
			CancellationToken cancellationToken)
		{
			var codesToRemove = new List<DriversScannedTrueMarkCode>();

			foreach(var codeData in codesData)
			{
				var driversScannedCode = codeData.Key;
				var trueMarkAnyCode = codeData.Value;

				var getSavedTrueMarkCodeResult =
					_trueMarkCodeService.TryGetSavedTrueMarkAnyCode(unitOfWork, trueMarkAnyCode);

				if(getSavedTrueMarkCodeResult.IsFailure)
				{
					continue;
				}

				var savedCode = getSavedTrueMarkCodeResult.Value;

				if(savedCode.IsTrueMarkTransportCode)
				{
					continue;
				}

				var savedCheckCode = savedCode.Match(transportCode => null, groupCode => groupCode.CheckCodeValue, identificationCode => identificationCode.CheckCodeValue);

				if(!string.IsNullOrWhiteSpace(savedCheckCode))
				{
					continue;
				}

				var newCheckCode = trueMarkAnyCode.Match(transportCode => null, groupCode => groupCode.CheckCodeValue, identificationCode => identificationCode.CheckCodeValue);

				if(string.IsNullOrWhiteSpace(newCheckCode))
				{
					continue;
				}

				var newRawCode = trueMarkAnyCode.Match(transportCode => null, groupCode => groupCode.RawCode, identificationCode => identificationCode.RawCode);

				await savedCode.Match(
					transportCode => Task.CompletedTask,
					groupCode =>
					{
						var sourceGroupCode = trueMarkAnyCode.Match(transportCode => null, innerGroupCode => innerGroupCode, identificationCode => null);
						if(sourceGroupCode != null)
						{
							groupCode.CheckCodeKey = sourceGroupCode.CheckCodeKey;
							groupCode.CheckCodeValue = sourceGroupCode.CheckCodeValue;
							groupCode.CryptoTailKey = sourceGroupCode.CryptoTailKey;
							groupCode.CryptoTailValue = sourceGroupCode.CryptoTailValue;
						}
						groupCode.RawCode = newRawCode;
						return unitOfWork.SaveAsync(groupCode, cancellationToken: cancellationToken);
					},
					identificationCode =>
					{
						var sourceIdentificationCode = trueMarkAnyCode.Match(transportCode => null, groupCode => null, innerIdentificationCode => innerIdentificationCode);
						if(sourceIdentificationCode != null)
						{
							identificationCode.CheckCodeKey = sourceIdentificationCode.CheckCodeKey;
							identificationCode.CheckCodeValue = sourceIdentificationCode.CheckCodeValue;
							identificationCode.CryptoTailKey = sourceIdentificationCode.CryptoTailKey;
							identificationCode.CryptoTailValue = sourceIdentificationCode.CryptoTailValue;
						}
						identificationCode.RawCode = newRawCode;
						return unitOfWork.SaveAsync(identificationCode, cancellationToken: cancellationToken);
					}
				);
			}
		}

		private async Task<IDictionary<DriversScannedTrueMarkCode, TrueMarkAnyCode>> RemoveLowLevelCodesScannedDuplicates(
			IUnitOfWork uow,
			IDictionary<DriversScannedTrueMarkCode, TrueMarkAnyCode> codesData,
			CancellationToken cancellationToken)
		{
			var driverScannedCodesTrueMarkCodes = new Dictionary<DriversScannedTrueMarkCode, IEnumerable<TrueMarkAnyCode>>();

			foreach(var codeDataToCheck in codesData)
			{
				var allTrueMarkCodes = codeDataToCheck.Value.Match(
					transportCode => transportCode.GetAllCodes().ToArray(),
					groupCode => groupCode.GetAllCodes().ToArray(),
					identificationCode => new TrueMarkAnyCode[] { identificationCode });

				driverScannedCodesTrueMarkCodes.Add(codeDataToCheck.Key, allTrueMarkCodes);
			}

			foreach(var codeData in codesData)
			{
				var containsCodeFunc = TrueMarkAnyCodeListContainsCodeFunc(codeData.Value);

				var otherTrueMarkAnyCodes = driverScannedCodesTrueMarkCodes
					.Where(x => x.Key.Id != codeData.Key.Id)
					.SelectMany(x => x.Value)
					.ToList();

				var isCodeHasScannedHighLevelCode = otherTrueMarkAnyCodes
					.Any(containsCodeFunc);

				if(!isCodeHasScannedHighLevelCode)
				{
					continue;
				}

				var driversScannedCodeToRemove = codeData.Key;

				_logger.LogInformation(
					"Выбрасываем отсканированный водителем код ЧЗ {ScannedCodeId} из-за наличия отсканированного кода более высокого уровня кода",
					driversScannedCodeToRemove.Id);

				driversScannedCodeToRemove.DriversScannedTrueMarkCodeStatus = DriversScannedTrueMarkCodeStatus.Error;
				driversScannedCodeToRemove.DriversScannedTrueMarkCodeError = DriversScannedTrueMarkCodeError.HighLevelCodesScanned;

				await uow.SaveAsync(driversScannedCodeToRemove, cancellationToken: cancellationToken);

				codesData.Remove(codeData.Key);
			}

			return codesData;
		}

		private Func<TrueMarkAnyCode, bool> TrueMarkAnyCodeListContainsCodeFunc(TrueMarkAnyCode code)
		{
			return c => code.Match(
				transportCode => c.IsTrueMarkTransportCode
					&& c.TrueMarkTransportCode.RawCode == transportCode.RawCode,
				groupCode => c.IsTrueMarkGroupCode
					&& c.TrueMarkGroupCode.GTIN == groupCode.GTIN
					&& c.TrueMarkGroupCode.SerialNumber == groupCode.SerialNumber,
				identificationCode => c.IsTrueMarkIdentificationCode
					&& c.TrueMarkIdentificationCode.Gtin == identificationCode.Gtin
					&& c.TrueMarkIdentificationCode.SerialNumber == identificationCode.SerialNumber);
		}


		private async Task AddCodesToRouteListItem(
			IUnitOfWork uow,
			IDictionary<DriversScannedTrueMarkCode, TrueMarkAnyCode> codesData,
			RouteListItemEntity routeListAddress,
			int orderItemId,
			ISet<(string Gtin, string SerialNumber)> addedCodeKeys,
			CancellationToken cancellationToken)
		{
			foreach(var codeData in codesData)
			{
				var driversScannedCode = codeData.Key;
				var trueMarkAnyCode = codeData.Value;

				var isCodeAlreadyExists = false;
				var isCodeHasDuplicate = false;
				int codeDuplicatesCount = 0;

				var productCodeStatus = driversScannedCode.IsDefective ? SourceProductCodeStatus.Problem : SourceProductCodeStatus.New;
				var productCodeProblem = driversScannedCode.IsDefective ? ProductCodeProblem.Defect : ProductCodeProblem.None;

				var driversScannedCodeStatus = DriversScannedTrueMarkCodeStatus.Succeed;
				var driversScannedCodeError = DriversScannedTrueMarkCodeError.None;

				try
				{
					if(trueMarkAnyCode.IsTrueMarkIdentificationCode)
					{
						var identificationCode = trueMarkAnyCode.TrueMarkIdentificationCode;
						isCodeAlreadyExists = identificationCode.Id > 0;

						if(isCodeAlreadyExists)
						{
							var codeDuplicates = GetProductCodesHavingRequiredResultCodeIds(uow, identificationCode.Id);
							isCodeHasDuplicate = codeDuplicates.Any();
							codeDuplicatesCount = codeDuplicates.Count();
						}

						if(isCodeHasDuplicate)
						{
							productCodeStatus = SourceProductCodeStatus.Problem;
							productCodeProblem = ProductCodeProblem.Duplicate;

							driversScannedCodeStatus = DriversScannedTrueMarkCodeStatus.Error;
							driversScannedCodeError = DriversScannedTrueMarkCodeError.Duplicate;
						}
					}

					await _routeListItemTrueMarkProductCodesProcessingService.AddTrueMarkAnyCodeToRouteListItemNoCodeStatusCheck(
						uow,
						routeListAddress,
						orderItemId,
						trueMarkAnyCode,
						productCodeStatus,
						productCodeProblem,
						addedCodeKeys,
						cancellationToken);

					if(!isCodeHasDuplicate)
					{
						await _trueMarkCodesPoolCleanupService.RemoveTrueMarkAnyCodeFromPoolIfPresentAsync(
							trueMarkAnyCode,
							cancellationToken);
					}

					driversScannedCode.DriversScannedTrueMarkCodeStatus = driversScannedCodeStatus;
					driversScannedCode.DriversScannedTrueMarkCodeError = driversScannedCodeError;
				}
				catch(Exception ex) when(IsDatabaseOrCancellationException(ex))
				{
					_logger.LogError(
						ex,
						"При добавлении отсканированного водителем кода ЧЗ {ScannedCodeId} к адресу маршрутного листа {RouteListAddressId}," +
						" строка закза {OrderItemId} возникла ошибка при сохранении данных",
						driversScannedCode.Id,
						routeListAddress.Id,
						orderItemId);

					driversScannedCode.DriversScannedTrueMarkCodeStatus = DriversScannedTrueMarkCodeStatus.Error;
					driversScannedCode.DriversScannedTrueMarkCodeError = DriversScannedTrueMarkCodeError.Exception;
				}
				catch(Exception ex)
				{
					_logger.LogError(
						ex,
						"Ошибка при добавлении отсканированного водителем кода ЧЗ {ScannedCodeId} к адресу маршрутного листа {RouteListAddressId}, строка закза {OrderItemId}",
						driversScannedCode.Id,
						routeListAddress.Id,
						orderItemId);

					driversScannedCode.DriversScannedTrueMarkCodeStatus = DriversScannedTrueMarkCodeStatus.Error;
					driversScannedCode.DriversScannedTrueMarkCodeError = DriversScannedTrueMarkCodeError.Exception;
				}

				await uow.SaveAsync(driversScannedCode, cancellationToken: cancellationToken);
			}
		}

		private async Task<Result<IDictionary<DriversScannedTrueMarkCode, TrueMarkAnyCode>>> GetTrueMarkCodesByScannedCodes(
			IEnumerable<DriversScannedTrueMarkCode> driversScannedCodes,
			CancellationToken cancellationToken)
		{
			var rawScannedCodes = driversScannedCodes.Select(x => x.RawCode).Distinct().ToList();
			var trueMarkAnyCodesDataResult = await _trueMarkCodeService.GetTrueMarkAnyCodesByScannedCodes(rawScannedCodes, cancellationToken);

			if(trueMarkAnyCodesDataResult.IsFailure)
			{
				return Result.Failure<IDictionary<DriversScannedTrueMarkCode, TrueMarkAnyCode>>(trueMarkAnyCodesDataResult.Errors);
			}

			var driversScannedCodesData = new Dictionary<DriversScannedTrueMarkCode, TrueMarkAnyCode>();
			var trueMarkAnyCodesData = trueMarkAnyCodesDataResult.Value;

			foreach(var driversScannedCode in driversScannedCodes)
			{
				if(trueMarkAnyCodesData.TryGetValue(driversScannedCode.RawCode, out var trueMarkAnyCode))
				{
					driversScannedCodesData.Add(driversScannedCode, trueMarkAnyCode);
				}
			}

			return driversScannedCodesData;
		}

		private IEnumerable<TrueMarkProductCode> GetProductCodesHavingRequiredResultCodeIds(IUnitOfWork uow, int resultCodeId) =>
			_productCodeRepository
			.Get(uow, x => resultCodeId == x.ResultCode.Id)
			.Distinct()
			.ToList();

		private async Task<IEnumerable<PrimaryEdoRequest>> CreateEdoRequests(
			IUnitOfWork uow,
			RouteListItemEntity routeListAddress,
			IEnumerable<DriversScannedTrueMarkCode> orderDriversScannedCodes,
			CancellationToken cancellationToken)
		{
			var newEdoRequests = new List<PrimaryEdoRequest>();
			var order = routeListAddress.Order;

			var isAllDriversScannedCodesInOrderProcessed =
					orderDriversScannedCodes.All(x => x.DriversScannedTrueMarkCodeStatus != DriversScannedTrueMarkCodeStatus.None);

			var existingEdoRequests = await _edoDocflowRepository
				.GetOrderEdoRequestsByOrderId(uow, order.Id, cancellationToken);

			var isOrderEdoRequestExists = existingEdoRequests
				.Any(x => x.Order.Id == order.Id && x.DocumentType == EdoDocumentType.UPD);

			var isOrderOnClosingStatus = OrderEntity.GetOnClosingOrderStatuses.Contains(order.OrderStatus);

			if(isAllDriversScannedCodesInOrderProcessed
				&& !isOrderEdoRequestExists
				&& isOrderOnClosingStatus)
			{
				_logger.LogInformation(
					"Создание заявки на ЭДО для заказа {OrderId}, адрес {RouteListAddressId}",
					routeListAddress.Order.Id,
					routeListAddress.Id);

				var edoRequest = await CreateEdoRequest(uow, routeListAddress, cancellationToken);

				newEdoRequests.Add(edoRequest);
			}

			return newEdoRequests;
		}

		private async Task<PrimaryEdoRequest> CreateEdoRequest(IUnitOfWork uow, RouteListItemEntity routeListAddress, CancellationToken cancellationToken)
		{
			var edoRequest = new PrimaryEdoRequest
			{
				Time = DateTime.Now,
				Source = EdoRequestSource.Driver,
				DocumentType = EdoDocumentType.UPD,
				Order = routeListAddress.Order,
			};

			var routeListAddressCodes = await _trueMarkRepository.GetRouteListItemProductCodesAsync(uow, routeListAddress.Id, cancellationToken);

			foreach(var code in routeListAddressCodes)
			{
				edoRequest.ProductCodes.Add(code);
			}

			uow.Save(edoRequest);

			return edoRequest;
		}

		private static bool IsDatabaseOrCancellationException(Exception ex) =>
			ex is HibernateException
			|| ex is DbException
			|| ex is OperationCanceledException;

		private string RemoveSpecialSymbolsIfNeed(string code)
		{
			var innerGroupOrIdentificationCodePattern = @"^\u001d01[0-9]{14}21.{13}\u001d$";

			if(Regex.IsMatch(code, innerGroupOrIdentificationCodePattern))
			{
				code = code.Substring(1, code.Length - 2);
			}

			return code;
		}
	}
}
