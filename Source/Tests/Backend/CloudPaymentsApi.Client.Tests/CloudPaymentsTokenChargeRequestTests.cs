using System.Text.Json;
using CloudPaymentsApi.Library.Requests;
using Xunit;

namespace CloudPaymentsApi.Client.Tests
{
	public class CloudPaymentsTokenChargeRequestTests
	{
		private static readonly JsonSerializerOptions Options = new JsonSerializerOptions
		{
			DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
		};

		[Fact]
		public void Serialize_AllFields_ProducesExpectedJson()
		{
			var request = new CloudPaymentsTokenChargeRequest(
				amount: 1500.50m,
				currency: "RUB",
				accountId: "acc-42",
				token: "tok-1234567890",
				invoiceId: 987654,
				description: "Автозаказ №123")
			{
				Email = "user@example.com",
				JsonData = "{\"source\":\"erp_autoorder\"}"
			};

			var json = JsonSerializer.Serialize(request, Options);

			Assert.Contains("\"Amount\":1500.5", json);
			Assert.Contains("\"Currency\":\"RUB\"", json);
			Assert.Contains("\"AccountId\":\"acc-42\"", json);
			Assert.Contains("\"Token\":\"tok-1234567890\"", json);
			Assert.Contains("\"InvoiceId\":987654", json);
			Assert.Contains("\"Description\":\"Автозаказ №123\"", json);
			Assert.Contains("\"TrInitiatorCode\":0", json);
			Assert.Contains("\"PaymentScheduled\":1", json);
			Assert.Contains("\"Email\":\"user@example.com\"", json);
			Assert.Contains("erp_autoorder", json);
		}

		[Fact]
		public void Serialize_NullOptionalFields_AreOmitted()
		{
			var request = new CloudPaymentsTokenChargeRequest(
				amount: 100m,
				currency: "RUB",
				accountId: "acc-42",
				token: "tok-1",
				invoiceId: 1,
				description: "test");

			var json = JsonSerializer.Serialize(request, Options);

			Assert.DoesNotContain("JsonData", json);
			Assert.DoesNotContain("Email", json);
		}
	}
}
