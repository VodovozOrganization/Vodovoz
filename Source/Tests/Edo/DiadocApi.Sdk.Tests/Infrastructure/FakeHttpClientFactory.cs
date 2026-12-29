using System;
using System.Net.Http;

namespace DiadocApi.Sdk.Tests.Infrastructure
{
	/// <summary>
	/// Фабрика HttpClient для тестов авторизации
	/// </summary>
	internal class FakeHttpClientFactory : IHttpClientFactory
	{
		private readonly HttpMessageHandler _handler;

		public FakeHttpClientFactory(HttpMessageHandler handler)
		{
			_handler = handler;
		}

		public HttpClient CreateClient(string name)
		{
			return new HttpClient(_handler, false)
			{
				BaseAddress = new Uri("https://identity.kontur.ru")
			};
		}
	}
}
