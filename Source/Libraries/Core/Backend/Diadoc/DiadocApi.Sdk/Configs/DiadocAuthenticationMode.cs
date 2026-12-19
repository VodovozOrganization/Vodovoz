namespace DiadocApi.Sdk.Configs
{
	/// <summary>
	/// Способ авторизации в API Диадока
	/// </summary>
	public enum DiadocAuthenticationMode
	{
		/// <summary>
		/// OpenID Connect: access-токен получается по refresh-токену и обновляется автоматически
		/// </summary>
		OpenIdConnect = 0,

		/// <summary>
		/// Готовый access-токен из настроек. Подходит для отладки и ручных проверок
		/// </summary>
		StaticAccessToken = 1
	}
}
