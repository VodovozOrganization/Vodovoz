using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;

namespace ModulKassa
{
	/// <summary>
	/// Формирует понятное сообщение об HTTP-ошибке от сервера МодульКассы.
	/// </summary>
	public static class CashboxHttpErrorFormatter
	{
		private const int _maxMessageLength = 500;

		public static async Task<string> FormatAsync(HttpResponseMessage response)
		{
			var baseMessage = $"HTTP Code: {(int)response.StatusCode} {response.StatusCode}";
			string body = null;

			if(response.Content != null)
			{
				try
				{
					body = (await response.Content.ReadAsStringAsync())?.Trim();
				}
				catch
				{
					return baseMessage;
				}
			}

			if(string.IsNullOrWhiteSpace(body) || body.StartsWith("<", StringComparison.Ordinal))
			{
				return baseMessage;
			}

			var details = (TryExtractErrorMessage(body) ?? body)
				.Replace("\r\n", " ")
				.Replace('\r', ' ')
				.Replace('\n', ' ')
				.Trim();

			if(string.IsNullOrWhiteSpace(details))
			{
				return baseMessage;
			}

			var message = $"{baseMessage}. {details}";
			return message.Length > _maxMessageLength
				? message.Substring(0, _maxMessageLength - 3) + "..."
				: message;
		}

		private static string TryExtractErrorMessage(string body)
		{
			if(!body.StartsWith("{", StringComparison.Ordinal))
			{
				return null;
			}

			try
			{
				var json = JObject.Parse(body);

				if(json["errors"] is JArray errors && errors.Count > 0)
				{
					var formatted = errors
						.OfType<JObject>()
						.Select(err =>
						{
							var msg = (string)(err["defaultMessage"] ?? err["message"]);
							if(string.IsNullOrWhiteSpace(msg))
							{
								return null;
							}

							var field = (string)err["field"];
							var rejected = err["rejectedValue"] is JValue rejectedValue
								? rejectedValue.ToString()
								: null;

							if(string.IsNullOrWhiteSpace(field))
							{
								return msg.Trim();
							}

							return string.IsNullOrWhiteSpace(rejected)
								? $"{field}: {msg.Trim()}"
								: $"{field} ('{rejected}'): {msg.Trim()}";
						})
						.Where(x => !string.IsNullOrWhiteSpace(x))
						.ToList();

					if(formatted.Count > 0)
					{
						return string.Join("; ", formatted);
					}
				}

				return (string)(json["message"] ?? json["error"]);
			}
			catch(Exception)
			{
				return null;
			}
		}
	}
}
