using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using Microsoft.Extensions.Options;

namespace CustomerNotificationsWorker.Web
{
	/// <summary>
	/// Ограничение частоты запросов OTP и идемпотентность повторных запросов
	/// </summary>
	public interface IOtpSendGuard
	{
		/// <summary>
		/// Проверяет, не превышен ли лимит запросов для получателя, и учитывает текущий запрос
		/// </summary>
		bool IsRateLimitExceeded(string recipientKey);

		/// <summary>
		/// Есть ли сохранённый ответ по ключу идемпотентности
		/// </summary>
		bool TryGetIdempotentResponse(string requestId, out OtpSendResponse response);

		/// <summary>
		/// Сохраняет ответ по ключу идемпотентности
		/// </summary>
		void SaveIdempotentResponse(string requestId, OtpSendResponse response);
	}

	/// <summary>
	/// Хранилище в памяти процесса. Для нескольких экземпляров сервиса нужен общий стор (например, Garnet)
	/// </summary>
	public sealed class OtpSendGuard : IOtpSendGuard
	{
		private readonly object _sync = new object();
		private readonly ConcurrentDictionary<string, Queue<DateTime>> _requestTimes =
			new ConcurrentDictionary<string, Queue<DateTime>>();
		private readonly ConcurrentDictionary<string, CachedResponse> _responses =
			new ConcurrentDictionary<string, CachedResponse>();
		private readonly OtpApiOptions _options;

		public OtpSendGuard(IOptions<OtpApiOptions> options)
		{
			_options = (options ?? throw new ArgumentNullException(nameof(options))).Value;
		}

		/// <inheritdoc/>
		public bool IsRateLimitExceeded(string recipientKey)
		{
			if(string.IsNullOrWhiteSpace(recipientKey))
			{
				return false;
			}

			var now = DateTime.UtcNow;
			var window = TimeSpan.FromSeconds(Math.Max(1, _options.WindowSeconds));
			var maxRequests = Math.Max(1, _options.MaxRequestsPerWindow);

			lock(_sync)
			{
				var times = _requestTimes.GetOrAdd(recipientKey, _ => new Queue<DateTime>());

				while(times.Count > 0 && now - times.Peek() > window)
				{
					times.Dequeue();
				}

				if(times.Count >= maxRequests)
				{
					return true;
				}

				times.Enqueue(now);

				return false;
			}
		}

		/// <inheritdoc/>
		public bool TryGetIdempotentResponse(string requestId, out OtpSendResponse response)
		{
			response = null;

			if(string.IsNullOrWhiteSpace(requestId))
			{
				return false;
			}

			if(_responses.TryGetValue(requestId, out var cached))
			{
				if(cached.ExpiresAt > DateTime.UtcNow)
				{
					response = cached.Response;

					return true;
				}

				_responses.TryRemove(requestId, out _);
			}

			return false;
		}

		/// <inheritdoc/>
		public void SaveIdempotentResponse(string requestId, OtpSendResponse response)
		{
			if(string.IsNullOrWhiteSpace(requestId) || response is null)
			{
				return;
			}

			var ttl = TimeSpan.FromSeconds(Math.Max(1, _options.IdempotencyTtlSeconds));

			_responses[requestId] = new CachedResponse
			{
				Response = response,
				ExpiresAt = DateTime.UtcNow.Add(ttl)
			};
		}

		private sealed class CachedResponse
		{
			public OtpSendResponse Response { get; set; }

			public DateTime ExpiresAt { get; set; }
		}
	}
}
