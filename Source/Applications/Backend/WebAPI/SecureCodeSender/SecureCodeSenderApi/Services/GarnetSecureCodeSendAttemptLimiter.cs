using System;
using System.Threading;
using System.Threading.Tasks;
using DateTimeHelpers;
using Microsoft.Extensions.Options;
using SecureCodeSenderApi.Configs;
using StackExchange.Redis;

namespace SecureCodeSenderApi.Services
{
	/// <summary>
	/// Ограничитель отправок кодов на Garnet: счётчик попыток на номер живёт до конца текущих суток
	/// </summary>
	public sealed class GarnetSecureCodeSendAttemptLimiter : ISecureCodeSendAttemptLimiter
	{
		private const string _keyPrefix = "secure_code_send_attempts:";

		private readonly IConnectionMultiplexer _connection;
		private readonly SenderOptions _senderOptions;

		public GarnetSecureCodeSendAttemptLimiter(
			IConnectionMultiplexer connection,
			IOptionsSnapshot<SenderOptions> senderOptions)
		{
			_connection = connection ?? throw new ArgumentNullException(nameof(connection));
			_senderOptions = (senderOptions ?? throw new ArgumentNullException(nameof(senderOptions))).Value;
		}

		/// <inheritdoc/>
		public async Task<bool> TryIncrementAsync(string phoneNumber, CancellationToken cancellationToken = default)
		{
			if(string.IsNullOrWhiteSpace(phoneNumber))
			{
				throw new ArgumentException("Номер телефона не заполнен", nameof(phoneNumber));
			}

			var database = _connection.GetDatabase();
			var key = _keyPrefix + phoneNumber;

			var attempts = await database.StringIncrementAsync(key);

			if(attempts == 1)
			{
				await database.KeyExpireAsync(key, DateTime.Today.LatestDayTime() - DateTime.Now);
			}

			return attempts <= _senderOptions.SendToTelegramAttemptsCountLimit;
		}
	}
}
