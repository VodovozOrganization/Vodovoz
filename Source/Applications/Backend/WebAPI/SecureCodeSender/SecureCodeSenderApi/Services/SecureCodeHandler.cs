using System;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using SecureCodeSender.Contracts.Requests;
using SecureCodeSender.Contracts.Responses;
using QS.DomainModel.UoW;
using SecureCodeSenderApi.Configs;
using SecureCodeSenderApi.Errors;
using Telegram.Contracts.Requests;
using Telegram.Contracts.Response;
using Telegram.GatewayApi.Client;
using Vodovoz.Core.Domain.Repositories;
using Vodovoz.Core.Domain.Results;
using Vodovoz.Core.Domain.SecureCodes;
using Vodovoz.Settings.SecureCodes;

namespace SecureCodeSenderApi.Services
{
	public class SecureCodeHandler : ISecureCodeHandler
	{
		private readonly ILogger<SecureCodeHandler> _logger;
		private readonly IUnitOfWork _uow;
		private readonly ISecureCodeSettings _secureCodeSettings;
		private readonly IGenericRepository<GeneratedSecureCode> _generatedSecureCodeRepository;
		private readonly ITelegramGatewayApiClient _gatewayApiClient;
		private readonly INotificationApiClient _notificationApiClient;

		public SecureCodeHandler(
			ILogger<SecureCodeHandler> logger,
			IUnitOfWork uow,
			ISecureCodeSettings secureCodeSettings,
			IGenericRepository<GeneratedSecureCode> generatedSecureCodeRepository,
			ITelegramGatewayApiClient gatewayApiClient,
			INotificationApiClient notificationApiClient)
		{
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_uow = uow ?? throw new ArgumentNullException(nameof(uow));
			_secureCodeSettings = secureCodeSettings ?? throw new ArgumentNullException(nameof(secureCodeSettings));
			_generatedSecureCodeRepository =
				generatedSecureCodeRepository ?? throw new ArgumentNullException(nameof(generatedSecureCodeRepository));
			_gatewayApiClient = gatewayApiClient ?? throw new ArgumentNullException(nameof(gatewayApiClient));
			_notificationApiClient = notificationApiClient ?? throw new ArgumentNullException(nameof(notificationApiClient));
		}
		
		/// <inheritdoc/>
		public async Task<Result> GenerateAndSendSecureCode(SendSecureCodeDto sendSecureCodeDto)
		{
			var code = GenerateSecureCode();
			UpdateNotUsedCodes(sendSecureCodeDto);

			var isEmailMethod = sendSecureCodeDto.Method == SendTo.Email;

			var request = new NotificationApiSendRequest
			{
				ClientType = isEmailMethod ? "Legal" : "Physical",
				Phone = isEmailMethod ? null : BuildPhone(sendSecureCodeDto),
				Email = isEmailMethod ? sendSecureCodeDto.Target : null,
				Text = $"{code} - код для входа на сайт vodovoz-spb.ru",
				ExpiredTime = DateTime.Now.AddSeconds(_secureCodeSettings.CodeLifetimeSeconds)
			};

			var response = await _notificationApiClient.SendOtpAsync(request);

			if(response is null || !response.IsDelivered)
			{
				_logger.LogWarning(
					"Не удалось отправить код через сервис уведомлений: {ErrorDescription}",
					response?.ErrorDescription);

				return Result.Failure(
					new Error(nameof(SecureCodeHandler), ResponseMessage.Error));
			}

			var method = MapChannelToMethod(response.Channel, sendSecureCodeDto.Method);

			CreateGeneratedSecureCode(code, sendSecureCodeDto, method, response.ProviderMessageId);

			_logger.LogInformation(
				"Код отправлен через канал {Channel}, идентификатор запроса {ProviderMessageId}",
				response.Channel,
				response.ProviderMessageId);

			return Result.Success();
		}
		
		/// <inheritdoc/>
		public async Task<(int Response, string Message)> CheckSecureCode(CheckSecureCodeDto checkSecureCodeDto)
		{
			var savedCodeData = _generatedSecureCodeRepository.Get(
				_uow,
				x => x.Code == checkSecureCodeDto.Code
					&& x.UserPhone == checkSecureCodeDto.UserPhone
					&& x.Target == checkSecureCodeDto.Target
					&& x.UserAgent == checkSecureCodeDto.UserAgent
					&& x.ExternalCounterpartyId == checkSecureCodeDto.ExternalCounterpartyId)
				.LastOrDefault();

			if(savedCodeData is null)
			{
				//Пробуем найти код, если он отправлялся и генерировался через Telegram
				savedCodeData = _generatedSecureCodeRepository.Get(
						_uow,
						x => x.UserPhone == checkSecureCodeDto.UserPhone
							&& x.Method == SendTo.Telegram
							&& x.Target == checkSecureCodeDto.Target
							&& x.UserAgent == checkSecureCodeDto.UserAgent
							&& x.ExternalCounterpartyId == checkSecureCodeDto.ExternalCounterpartyId)
					.LastOrDefault();

				if(savedCodeData != null)
				{
					if(!string.IsNullOrWhiteSpace(savedCodeData.TelegramRequestId))
					{
						var response = await _gatewayApiClient.CheckVerificationStatus(
							CheckVerificationStatusRequest.Create(savedCodeData.TelegramRequestId, checkSecureCodeDto.Code));

						var verificationStatus = response?.Result?.VerificationStatus;
						
						if(verificationStatus != null)
						{
							switch (verificationStatus.Status)
							{
								case VerificationStatusType.CodeValid:
									_logger.LogInformation("Код {Code} для {ExternalCounterpartyId} прошел проверки",
										checkSecureCodeDto.Code,
										checkSecureCodeDto.ExternalCounterpartyId);
									return CheckSecureCodeResponses.Ok;
								case VerificationStatusType.Expired:
									_logger.LogWarning("Код {Code} для {ExternalCounterpartyId} не прошел проверку {Message}",
										checkSecureCodeDto.Code,
										checkSecureCodeDto.ExternalCounterpartyId,
										CheckSecureCodeResponses.CodeHasExpired.Message);
									return CheckSecureCodeResponses.CodeHasExpired;
							}
						}
					}
				}
				
				_logger.LogWarning("Введенный код {Code} для {ExternalCounterpartyId} не прошел проверку {Message}",
					checkSecureCodeDto.Code,
					checkSecureCodeDto.ExternalCounterpartyId,
					CheckSecureCodeResponses.WrongCode.Message);
				
				return CheckSecureCodeResponses.WrongCode;
			}

			if(savedCodeData.IsUsed.HasValue && savedCodeData.IsUsed.Value)
			{
				_logger.LogWarning("Введенный код {Code} для {ExternalCounterpartyId} не прошел проверку {Message}",
					checkSecureCodeDto.Code,
					checkSecureCodeDto.ExternalCounterpartyId,
					CheckSecureCodeResponses.CodeHasExpired.Message);
				return CheckSecureCodeResponses.CodeHasExpired;
			}

			if((DateTime.Now - savedCodeData.Created).TotalSeconds > _secureCodeSettings.CodeLifetimeSeconds)
			{
				UseCode(savedCodeData);
				_logger.LogWarning("Введенный код {Code} для {ExternalCounterpartyId} уже истек",
					checkSecureCodeDto.Code,
					checkSecureCodeDto.ExternalCounterpartyId);
				return CheckSecureCodeResponses.CodeHasExpired;
			}
			
			UseCode(savedCodeData);
			_logger.LogInformation("Введенный код {Code} для {ExternalCounterpartyId} прошел проверки",
				checkSecureCodeDto.Code,
				checkSecureCodeDto.ExternalCounterpartyId);
			return CheckSecureCodeResponses.Ok;
		}

		private string GenerateSecureCode()
		{
			var code = RandomNumberGenerator.GetInt32(100000, 1000000).ToString(CultureInfo.InvariantCulture);
			_logger.LogInformation("Сгенерирован код подтверждения");

			return code;
		}

		private void UpdateNotUsedCodes(SendSecureCodeDto sendSecureCodeDto)
		{
			//отлов действующих кодов
			var notUsedCodes = _generatedSecureCodeRepository.Get(
					_uow,
					x => x.IsUsed != null
						&& !x.IsUsed.Value
						&& x.UserPhone == sendSecureCodeDto.UserPhone
						&& x.Target == sendSecureCodeDto.Target
						&& x.UserAgent == sendSecureCodeDto.UserAgent
						&& x.ExternalCounterpartyId == sendSecureCodeDto.ExternalCounterpartyId)
				.ToArray();

			foreach(var notUsedCode in notUsedCodes)
			{
				notUsedCode.IsUsed = true;
				_uow.Save(notUsedCode);
			}

			if(_uow.HasChanges)
			{
				_uow.Commit();
			}
		}

		private GeneratedSecureCode CreateGeneratedSecureCode(
			string code,
			SendSecureCodeDto sendSecureCodeDto,
			SendTo method,
			string telegramRequestId = null)
		{
			var generatedSecureCode = GeneratedSecureCode.Create(
				code,
				method,
				sendSecureCodeDto.Target,
				sendSecureCodeDto.UserPhone,
				sendSecureCodeDto.Source,
				sendSecureCodeDto.Ip,
				sendSecureCodeDto.UserAgent,
				sendSecureCodeDto.ErpCounterpartyId,
				sendSecureCodeDto.ExternalCounterpartyId,
				telegramRequestId);

			generatedSecureCode.IsUsed = false;

			_uow.Save(generatedSecureCode);
			_uow.Commit();

			return generatedSecureCode;
		}

		private static string BuildPhone(SendSecureCodeDto sendSecureCodeDto)
		{
			var phone = string.IsNullOrWhiteSpace(sendSecureCodeDto.Target)
				? sendSecureCodeDto.UserPhone
				: sendSecureCodeDto.Target;

			if(string.IsNullOrWhiteSpace(phone))
			{
				return null;
			}

			phone = phone.Trim();

			return phone.StartsWith("+", StringComparison.Ordinal) ? phone : "+" + phone;
		}

		private static SendTo MapChannelToMethod(string channel, SendTo requestedMethod)
		{
			switch(channel)
			{
				case "Email":
					return SendTo.Email;
				case "TelegramBot":
				case "TelegramGateway":
					return SendTo.Telegram;
				default:
					return SendTo.Phone;
			}
		}
		
		private void UseCode(GeneratedSecureCode savedCodeData)
		{
			savedCodeData.IsUsed = true;
			_uow.Save(savedCodeData);
			_uow.Commit();
		}
	}
}
