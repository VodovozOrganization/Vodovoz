using System;
using System.Net;

namespace DiadocApi.Client
{
	/// <summary>
	/// Ошибка при обращении к DiadocApi
	/// </summary>
	public class DiadocApiClientException : Exception
	{
		public DiadocApiClientException(HttpStatusCode statusCode, string responseBody, string message = null)
			: base(message ?? $"Ошибка DiadocApi ({(int)statusCode}): {responseBody}")
		{
			StatusCode = statusCode;
			ResponseBody = responseBody;
		}

		public HttpStatusCode StatusCode { get; }

		public string ResponseBody { get; }
	}
}
