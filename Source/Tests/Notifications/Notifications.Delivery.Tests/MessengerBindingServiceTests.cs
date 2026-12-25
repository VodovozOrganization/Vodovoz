using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NSubstitute;
using Notifications.Delivery;
using QS.DomainModel.UoW;
using Vodovoz.Domain.Client;
using Vodovoz.Domain.Contacts;
using Vodovoz.Domain.Notifications;
using Vodovoz.EntityRepositories;
using Vodovoz.EntityRepositories.Notifications;
using Vodovoz.Services.Notifications;
using Xunit;

namespace Notifications.Delivery.Tests
{
	public class MessengerBindingServiceTests
	{
		private const string _consentVersion = "2026-12-01";

		private readonly IMessengerLinkTokenRepository _linkTokenRepository =
			Substitute.For<IMessengerLinkTokenRepository>();

		private readonly IMessengerAccountRepository _messengerAccountRepository =
			Substitute.For<IMessengerAccountRepository>();

		private readonly IPhoneRepository _phoneRepository = Substitute.For<IPhoneRepository>();

		private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

		private MessengerBindingService CreateService() =>
			new MessengerBindingService(_linkTokenRepository, _messengerAccountRepository, _phoneRepository);

		private static MessengerLinkToken CreateToken(
			DateTime? expiresAt = null,
			DateTime? usedAt = null,
			string phone = "9991234567")
		{
			return new MessengerLinkToken
			{
				Token = "token-1",
				Phone = phone,
				Counterparty = new Counterparty { Id = 10 },
				CreatedAt = DateTime.Now,
				ExpiresAt = expiresAt ?? DateTime.Now.AddDays(7),
				UsedAt = usedAt
			};
		}

		[Fact]
		public async Task BindByTokenAsync_ValidToken_BindsAccountAndConsumesToken()
		{
			var token = CreateToken();
			_linkTokenRepository.GetByToken(_unitOfWork, "token-1").Returns(token);
			_messengerAccountRepository
				.GetByChannelAndExternalUserId(_unitOfWork, NotificationChannelKind.MaxBot, "42")
				.Returns((MessengerAccount)null);

			var result = await CreateService().BindByTokenAsync(
				_unitOfWork,
				NotificationChannelKind.MaxBot,
				"42",
				"token-1",
				_consentVersion);

			Assert.Equal(MessengerBindingResult.Bound, result);
			Assert.True(token.UsedAt.HasValue);
			Assert.Equal(10, token.Counterparty.Id);

			await _unitOfWork.Received().SaveAsync(
				Arg.Any<object>(),
				Arg.Any<bool>(),
				Arg.Any<CancellationToken>());
		}

		[Fact]
		public async Task BindByTokenAsync_UnknownToken_ReturnsUnknownToken()
		{
			_linkTokenRepository.GetByToken(_unitOfWork, "unknown").Returns((MessengerLinkToken)null);

			var result = await CreateService().BindByTokenAsync(
				_unitOfWork,
				NotificationChannelKind.VkBot,
				"42",
				"unknown",
				_consentVersion);

			Assert.Equal(MessengerBindingResult.UnknownToken, result);
		}

		[Fact]
		public async Task BindByTokenAsync_UsedToken_ReturnsTokenExpired()
		{
			_linkTokenRepository.GetByToken(_unitOfWork, "token-1").Returns(CreateToken(usedAt: DateTime.Now));

			var result = await CreateService().BindByTokenAsync(
				_unitOfWork,
				NotificationChannelKind.TelegramBot,
				"42",
				"token-1",
				_consentVersion);

			Assert.Equal(MessengerBindingResult.TokenExpired, result);
		}

		[Fact]
		public async Task BindByTokenAsync_ExpiredToken_ReturnsTokenExpired()
		{
			_linkTokenRepository
				.GetByToken(_unitOfWork, "token-1")
				.Returns(CreateToken(expiresAt: DateTime.Now.AddDays(-1)));

			var result = await CreateService().BindByTokenAsync(
				_unitOfWork,
				NotificationChannelKind.TelegramBot,
				"42",
				"token-1",
				_consentVersion);

			Assert.Equal(MessengerBindingResult.TokenExpired, result);
		}

		[Fact]
		public async Task BindByTokenAsync_EmptyData_ReturnsInvalidRequest()
		{
			var service = CreateService();

			Assert.Equal(
				MessengerBindingResult.InvalidRequest,
				await service.BindByTokenAsync(
					_unitOfWork,
					NotificationChannelKind.MaxBot,
					string.Empty,
					"token-1",
					_consentVersion));

			Assert.Equal(
				MessengerBindingResult.InvalidRequest,
				await service.BindByTokenAsync(
					_unitOfWork,
					NotificationChannelKind.MaxBot,
					"42",
					string.Empty,
					_consentVersion));
		}

		[Fact]
		public async Task BindByPhoneAsync_KnownPhone_BindsAccount()
		{
			var counterparty = new Counterparty { Id = 11 };
			var phone = new Phone { Counterparty = counterparty };

			_phoneRepository
				.GetPhonesByNumber(_unitOfWork, "9991234567")
				.Returns(new List<Phone> { phone });
			_messengerAccountRepository
				.GetByChannelAndExternalUserId(_unitOfWork, NotificationChannelKind.VkBot, "77")
				.Returns((MessengerAccount)null);

			var result = await CreateService().BindByPhoneAsync(
				_unitOfWork,
				NotificationChannelKind.VkBot,
				"77",
				"+7 (999) 123-45-67",
				_consentVersion);

			Assert.Equal(MessengerBindingResult.Bound, result);
		}

		[Fact]
		public async Task BindByPhoneAsync_UnknownPhone_ReturnsPhoneNotFound()
		{
			_phoneRepository
				.GetPhonesByNumber(_unitOfWork, "9990000000")
				.Returns(new List<Phone>());

			var result = await CreateService().BindByPhoneAsync(
				_unitOfWork,
				NotificationChannelKind.VkBot,
				"77",
				"9990000000",
				_consentVersion);

			Assert.Equal(MessengerBindingResult.PhoneNotFound, result);
		}

		[Fact]
		public async Task BindByPhoneAsync_BrokenPhone_ReturnsInvalidRequest()
		{
			var result = await CreateService().BindByPhoneAsync(
				_unitOfWork,
				NotificationChannelKind.VkBot,
				"77",
				"12-34",
				_consentVersion);

			Assert.Equal(MessengerBindingResult.InvalidRequest, result);
		}

		[Fact]
		public async Task UnbindAsync_ExistingAccount_DeactivatesIt()
		{
			var account = new MessengerAccount
			{
				ChannelKind = NotificationChannelKind.TelegramBot,
				ExternalUserId = "42",
				IsActive = true
			};

			_messengerAccountRepository
				.GetByChannelAndExternalUserId(_unitOfWork, NotificationChannelKind.TelegramBot, "42")
				.Returns(account);

			await CreateService().UnbindAsync(_unitOfWork, NotificationChannelKind.TelegramBot, "42");

			Assert.False(account.IsActive);
			Assert.True(account.ConsentRevokedAt.HasValue);
		}

		[Fact]
		public async Task UnbindAsync_UnknownAccount_DoesNothing()
		{
			_messengerAccountRepository
				.GetByChannelAndExternalUserId(_unitOfWork, NotificationChannelKind.TelegramBot, "42")
				.Returns((MessengerAccount)null);

			await CreateService().UnbindAsync(_unitOfWork, NotificationChannelKind.TelegramBot, "42");

			await _unitOfWork.DidNotReceive().SaveAsync(
				Arg.Any<object>(),
				Arg.Any<bool>(),
				Arg.Any<CancellationToken>());
		}
	}
}
