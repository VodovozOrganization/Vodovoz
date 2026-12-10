using System.Text.Json;
using CloudPaymentsApi.Library.Models;
using Xunit;

namespace CloudPaymentsApi.Client.Tests
{
	public class CloudPaymentsTokenChargeResultTests
	{
		private static readonly JsonSerializerOptions Options = new JsonSerializerOptions
		{
			PropertyNameCaseInsensitive = true,
			Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
		};

		[Fact]
		public void Deserialize_SuccessCompleted_MapsAllFields()
		{
			var json = "{\"TransactionId\":555001,\"Status\":\"Completed\",\"StatusCode\":3,\"Amount\":1500.50,\"RecurrentPaymentId\":777,\"CardLastFour\":\"4321\",\"CardType\":\"Visa\"}";

			var result = JsonSerializer.Deserialize<CloudPaymentsTokenChargeResult>(json, Options);

			Assert.NotNull(result);
			Assert.Equal(555001, result.TransactionId);
			Assert.Equal(CloudPaymentsTransactionStatus.Completed, result.Status);
			Assert.Equal(3, result.StatusCode);
			Assert.Equal(1500.50m, result.Amount);
			Assert.Equal(777, result.RecurrentPaymentId);
			Assert.Equal("4321", result.CardLastFour);
			Assert.Equal("Visa", result.CardType);
			Assert.Null(result.ReasonCode);
			Assert.Null(result.AcsUrl);
		}

		[Fact]
		public void Deserialize_BankDecline_MapsReasonCode()
		{
			var json = "{\"TransactionId\":555002,\"Status\":\"Declined\",\"StatusCode\":5,\"Amount\":1500.50,\"ReasonCode\":\"51\"}";

			var result = JsonSerializer.Deserialize<CloudPaymentsTokenChargeResult>(json, Options);

			Assert.NotNull(result);
			Assert.Equal(CloudPaymentsTransactionStatus.Declined, result.Status);
			Assert.Equal(5, result.StatusCode);
			Assert.Equal("51", result.ReasonCode);
		}

		[Fact]
		public void Deserialize_ThreeDSecure_MapsAcsUrl()
		{
			var json = "{\"TransactionId\":555003,\"Status\":\"AwaitingAuthentication\",\"StatusCode\":1,\"Amount\":900.00,\"AcsUrl\":\"https://acs.example.com/3ds\"}";

			var result = JsonSerializer.Deserialize<CloudPaymentsTokenChargeResult>(json, Options);

			Assert.NotNull(result);
			Assert.Equal(CloudPaymentsTransactionStatus.AwaitingAuthentication, result.Status);
			Assert.Equal("https://acs.example.com/3ds", result.AcsUrl);
		}

		[Fact]
		public void Deserialize_FailureEnvelope_DoesNotThrow()
		{
			var json = "{\"Success\":false,\"Message\":\"Token not found\",\"ErrorCode\":\"404\"}";

			var response = JsonSerializer.Deserialize<CloudPaymentsApi.Library.Responses.CloudPaymentsResponse<CloudPaymentsTokenChargeResult>>(json, Options);

			Assert.NotNull(response);
			Assert.False(response.Success);
			Assert.Equal("Token not found", response.Message);
			Assert.Equal("404", response.ErrorCode);
			Assert.Null(response.Model);
		}
	}
}
