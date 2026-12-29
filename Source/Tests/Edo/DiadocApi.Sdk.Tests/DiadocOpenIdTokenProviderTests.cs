using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using DiadocApi.Sdk.Auth;
using DiadocApi.Sdk.Configs;
using DiadocApi.Sdk.Tests.Infrastructure;
using NUnit.Framework;

namespace DiadocApi.Sdk.Tests
{
	public class DiadocOpenIdTokenProviderTests
	{
		[Test]
		public async Task GetAccessToken_RequestsTokenAndCachesIt()
		{
			var handler = new FakeHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
			{
				Content = new StringContent(
					"{\"access_token\":\"token-1\",\"token_type\":\"Bearer\",\"expires_in\":86400,\"refresh_token\":\"refresh-2\"}")
			});

			var options = new DiadocApiOptions
			{
				ClientId = "client-id",
				ClientSecret = "client-secret",
				RefreshToken = "refresh-1"
			};
			var store = new InMemoryDiadocRefreshTokenStore("refresh-1");
			var provider = new DiadocOpenIdTokenProvider(new FakeHttpClientFactory(handler), options, store);

			var first = await provider.GetAccessTokenAsync();
			var second = await provider.GetAccessTokenAsync();

			Assert.AreEqual("token-1", first);
			Assert.AreEqual("token-1", second);
			Assert.AreEqual(1, handler.RequestCount);
			Assert.AreEqual("refresh-2", await store.GetRefreshTokenAsync());
		}

		[Test]
		public async Task GetAccessToken_SendsRefreshTokenRequest()
		{
			var handler = new FakeHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
			{
				Content = new StringContent("{\"access_token\":\"token-1\",\"expires_in\":86400}")
			});

			var options = new DiadocApiOptions
			{
				ClientId = "client-id",
				ClientSecret = "client-secret",
				RefreshToken = "refresh-1"
			};
			var provider = new DiadocOpenIdTokenProvider(
				new FakeHttpClientFactory(handler),
				options,
				new InMemoryDiadocRefreshTokenStore("refresh-1"));

			await provider.GetAccessTokenAsync();

			var body = handler.RequestBodies[0];

			StringAssert.Contains("grant_type=refresh_token", body);
			StringAssert.Contains("client_id=client-id", body);
			StringAssert.Contains("client_secret=client-secret", body);
			StringAssert.Contains("refresh_token=refresh-1", body);
		}

		[Test]
		public async Task Invalidate_ForcesNewToken()
		{
			var calls = 0;
			var handler = new FakeHttpMessageHandler(_ =>
			{
				calls++;
				return new HttpResponseMessage(HttpStatusCode.OK)
				{
					Content = new StringContent($"{{\"access_token\":\"token-{calls}\",\"expires_in\":86400}}")
				};
			});

			var options = new DiadocApiOptions
			{
				ClientId = "client-id",
				ClientSecret = "client-secret",
				RefreshToken = "refresh-1"
			};
			var provider = new DiadocOpenIdTokenProvider(
				new FakeHttpClientFactory(handler),
				options,
				new InMemoryDiadocRefreshTokenStore("refresh-1"));

			var first = await provider.GetAccessTokenAsync();
			provider.Invalidate();
			var second = await provider.GetAccessTokenAsync();

			Assert.AreEqual("token-1", first);
			Assert.AreEqual("token-2", second);
			Assert.AreEqual(2, handler.RequestCount);
		}
	}
}
