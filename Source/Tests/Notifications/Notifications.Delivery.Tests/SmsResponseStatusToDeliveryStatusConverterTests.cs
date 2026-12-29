using System;
using Sms.External.Interface;
using Xunit;
using StatusConverter = Notifications.Delivery.Sms.SmsResponseStatusToDeliveryStatusConverter;

namespace Notifications.Delivery.Tests
{
	public class SmsResponseStatusToDeliveryStatusConverterTests
	{
		[Theory]
		[InlineData(SmsResponseStatus.MessageAccepted)]
		[InlineData(SmsResponseStatus.MessageTransmittedToTheOperator)]
		[InlineData(SmsResponseStatus.MessageOnThewWay)]
		[InlineData(SmsResponseStatus.MessageDelivered)]
		public void Convert_SuccessStatus_ReturnsAccepted(SmsResponseStatus status)
		{
			var result = StatusConverter.Convert(status);

			Assert.Equal(NotificationDeliveryStatus.Accepted, result.Status);
			Assert.True(result.IsDelivered);
		}

		[Theory]
		[InlineData(SmsResponseStatus.OutOfMoney)]
		[InlineData(SmsResponseStatus.ServiceIsUnavailable)]
		[InlineData(SmsResponseStatus.DayMessageLimit)]
		[InlineData(SmsResponseStatus.ServerErro)]
		public void Convert_TemporaryError_ReturnsRetryLater(SmsResponseStatus status)
		{
			var result = StatusConverter.Convert(status);

			Assert.Equal(NotificationDeliveryStatus.RetryLater, result.Status);
			Assert.False(result.IsDelivered);
		}

		[Theory]
		[InlineData(SmsResponseStatus.BadRecipient)]
		[InlineData(SmsResponseStatus.BlacklistedRecepient)]
		[InlineData(SmsResponseStatus.CantSendToThisNumber)]
		[InlineData(SmsResponseStatus.Rejected)]
		public void Convert_PermanentError_ReturnsFailed(SmsResponseStatus status)
		{
			var result = StatusConverter.Convert(status);

			Assert.Equal(NotificationDeliveryStatus.Failed, result.Status);
			Assert.False(result.IsDelivered);
		}

		[Fact]
		public void Convert_EverySmsStatus_IsMappedConsistentlyWithProviderSuccessRule()
		{
			foreach(SmsResponseStatus status in Enum.GetValues(typeof(SmsResponseStatus)))
			{
				var result = StatusConverter.Convert(status);

				Assert.Equal(status.IsSuccefullStatus(), result.IsDelivered);

				if(!result.IsDelivered)
				{
					Assert.False(string.IsNullOrWhiteSpace(result.ErrorDescription));
				}
			}
		}
	}
}
