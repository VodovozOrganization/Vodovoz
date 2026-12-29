namespace DiadocApi.Sdk.Configs
{
	/// <summary>
	/// Настройки клиента API Диадока
	/// </summary>
	public class DiadocApiOptions
	{
		/// <summary>
		/// Секция конфигурации с настройками
		/// </summary>
		public const string Path = "DiadocApiOptions";

		/// <summary>
		/// Адрес API Диадока.
		/// Прод: https://diadoc-api.kontur.ru, тестовая площадка: https://diadoc-api-staging.kontur.ru
		/// </summary>
		public string BaseAddress { get; set; } = "https://diadoc-api.kontur.ru";

		/// <summary>
		/// Адрес OpenID Провайдера Контура
		/// </summary>
		public string IdentityServerBaseAddress { get; set; } = "https://identity.kontur.ru";

		/// <summary>
		/// Способ авторизации
		/// </summary>
		public DiadocAuthenticationMode AuthenticationMode { get; set; } = DiadocAuthenticationMode.OpenIdConnect;

		/// <summary>
		/// Client ID интеграции из Кабинета клиента
		/// </summary>
		public string ClientId { get; set; }

		/// <summary>
		/// Client Secret интеграции из Кабинета клиента
		/// </summary>
		public string ClientSecret { get; set; }

		/// <summary>
		/// Refresh-токен, выпущенный в Кабинете интегратора.
		/// Используется как начальное значение для <see cref="Auth.IDiadocRefreshTokenStore"/>
		/// TODO: для живого прогона на тестовой площадке нужен refresh-токен тестовой интеграции Диадока
		/// </summary>
		public string RefreshToken { get; set; }

		/// <summary>
		/// Готовый access-токен. Используется в режиме <see cref="DiadocAuthenticationMode.StaticAccessToken"/>
		/// </summary>
		public string AccessToken { get; set; }

		/// <summary>
		/// Таймаут запроса в секундах
		/// </summary>
		public int TimeoutSeconds { get; set; } = 100;

		/// <summary>
		/// За сколько секунд до истечения срока действия обновлять access-токен
		/// </summary>
		public int TokenRefreshMarginSeconds { get; set; } = 300;

		/// <summary>
		/// Интервал фонового обновления токена в часах (0 — отключено)
		/// </summary>
		public int TokenKeepAliveIntervalHours { get; set; } = 12;

		/// <summary>
		/// Ящик организации по умолчанию (GUID)
		/// </summary>
		public string DefaultBoxId { get; set; }

		/// <summary>
		/// Отпечаток сертификата для подписи документов
		/// </summary>
		public string SigningCertificateThumbprint { get; set; }

		/// <summary>
		/// Должность подписанта. Если не задана, должность заполняется Диадоком автоматически
		/// </summary>
		public string SignerPosition { get; set; }

		/// <summary>
		/// ИНН доверителя по машиночитаемой доверенности
		/// </summary>
		public string PowerOfAttorneyIssuerInn { get; set; }

		/// <summary>
		/// Регистрационный номер машиночитаемой доверенности
		/// </summary>
		public string PowerOfAttorneyRegistrationNumber { get; set; }

		/// <summary>
		/// ИНН доверенного лица по машиночитаемой доверенности
		/// </summary>
		public string PowerOfAttorneyRepresentativeInn { get; set; }
	}
}
