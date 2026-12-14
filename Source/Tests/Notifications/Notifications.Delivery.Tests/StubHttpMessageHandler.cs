using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Notifications.Delivery.Tests
{
	/// <summary>
	/// HTTP-заглушка: запоминает запрос и отдаёт заранее заданный ответ
	/// </summary>
	internal sealed class StubHttpMessageHandler : HttpMessageHandler
	{
		private readonly Func<HttpRequestMessage, HttpResponseMessage> _responseFactory;

		public StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responseFactory)
		{
			_responseFactory = responseFactory ?? throw new ArgumentNullException(nameof(responseFactory));
		}

		public HttpRequestMessage LastRequest { get; private set; }

		public string LastRequestBody { get; private set; }

		protected override async Task<HttpResponseMessage> SendAsync(
			HttpRequestMessage request,
			CancellationToken cancellationToken)
		{
			LastRequest = request;
			LastRequestBody = request.Content == null
				? null
				: await request.Content.ReadAsStringAsync();

			return _responseFactory(request);
		}
	}
}
