using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace DiadocApi.Sdk.Tests.Infrastructure
{
	/// <summary>
	/// Подменяет HTTP-обработчик и записывает отправленные запросы
	/// </summary>
	internal class FakeHttpMessageHandler : HttpMessageHandler
	{
		private readonly Func<HttpRequestMessage, HttpResponseMessage> _responseFactory;

		public FakeHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responseFactory)
		{
			_responseFactory = responseFactory ?? throw new ArgumentNullException(nameof(responseFactory));
		}

		public int RequestCount { get; private set; }

		public List<string> RequestBodies { get; } = new List<string>();

		protected override Task<HttpResponseMessage> SendAsync(
			HttpRequestMessage request,
			CancellationToken cancellationToken)
		{
			RequestCount++;
			RequestBodies.Add(request.Content?.ReadAsStringAsync().GetAwaiter().GetResult());

			return Task.FromResult(_responseFactory(request));
		}
	}
}
