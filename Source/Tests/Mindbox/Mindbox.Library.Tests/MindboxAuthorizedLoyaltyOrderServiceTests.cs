using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Mindbox.Library.Contracts;
using Mindbox.Library.Services;
using NSubstitute;
using Vodovoz.Settings.Database.Mindbox;
using Xunit;

namespace Mindbox.Library.Tests
{
	public sealed class MindboxAuthorizedLoyaltyOrderServiceTests
	{
		[Fact]
		public async Task CancelAsync_SendsCanceledStatusForExternalOrderId()
		{
			var client = Substitute.For<IMindboxClient>();
			var settings = Substitute.For<IMindboxSettings>();
			settings.OrderIdName.Returns("externalID");

			MindboxOrderLinesStatusRequest capturedRequest = null;
			var capturedTransactionId = Guid.Empty;

			client.UpdateOrderLinesStatusAsync(
					Arg.Any<MindboxOrderLinesStatusRequest>(),
					Arg.Any<Guid>(),
					Arg.Any<CancellationToken>())
				.Returns(callInfo =>
				{
					capturedRequest = callInfo.Arg<MindboxOrderLinesStatusRequest>();
					capturedTransactionId = callInfo.Arg<Guid>();
					return Task.FromResult(MindboxOperationResult.Success(200, "Success", 10, "{}"));
				});

			var service = new MindboxAuthorizedLoyaltyOrderService(
				client,
				settings,
				Substitute.For<IMindboxAlertSender>(),
				Substitute.For<ILogger<MindboxAuthorizedLoyaltyOrderService>>());
			var transactionId = Guid.NewGuid();

			var result = await service.CancelAsync(123, transactionId, CancellationToken.None);

			Assert.True(result.IsSuccess);
			Assert.NotNull(capturedRequest);
			Assert.Equal("Canceled", capturedRequest.OrderLinesStatus);
			Assert.Equal("123", capturedRequest.Order.Ids["externalID"]);
			Assert.Equal(transactionId, capturedTransactionId);
		}

		[Fact]
		public void Failure_PreservesMindboxOrderId()
		{
			var result = MindboxLoyaltyOrderResult.Failure(
				MindboxLoyaltyOrderOutcome.BonusesChanged,
				"Бонусы изменились",
				200,
				"Success",
				"Processed",
				null,
				10,
				987);

			Assert.Equal(MindboxLoyaltyOrderOutcome.BonusesChanged, result.Outcome);
			Assert.Equal(987, result.MindboxOrderId);
		}
	}
}
