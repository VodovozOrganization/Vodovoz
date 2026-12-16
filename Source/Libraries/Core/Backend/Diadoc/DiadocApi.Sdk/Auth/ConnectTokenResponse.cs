using System.Text.Json.Serialization;

namespace DiadocApi.Sdk.Auth
{
	/// <summary>
	/// Ответ OpenID Провайдера Контура на запрос токена
	/// </summary>
	internal class ConnectTokenResponse
	{
		[JsonPropertyName("access_token")]
		public string AccessToken { get; set; }

		[JsonPropertyName("refresh_token")]
		public string RefreshToken { get; set; }

		[JsonPropertyName("token_type")]
		public string TokenType { get; set; }

		[JsonPropertyName("expires_in")]
		public int ExpiresIn { get; set; }
	}
}
