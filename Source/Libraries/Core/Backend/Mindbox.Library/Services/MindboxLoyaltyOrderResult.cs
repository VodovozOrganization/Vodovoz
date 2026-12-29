using System;

namespace Mindbox.Library.Services
{
	public sealed class MindboxLoyaltyOrderResult
	{
		/// <summary>
		/// Результат вызова Mindbox
		/// </summary>
		public MindboxLoyaltyOrderOutcome Outcome { get; private set; }
		/// <summary>
		/// Признак успешного выполнения
		/// </summary>
		public bool IsSuccess => Outcome == MindboxLoyaltyOrderOutcome.Success;
		/// <summary>
		/// Идентификатор заказа в Mindbox
		/// </summary>
		public long? MindboxOrderId { get; private set; }
		/// <summary>
		/// Количество списанных баллов
		/// </summary>
		public int BonusesWrittenOff { get; private set; }
		/// <summary>
		/// Количество баллов, которое будет начислено
		/// </summary>
		public int? BonusesToEarn { get; private set; }
		/// <summary>
		/// HTTP-код ответа Mindbox
		/// </summary>
		public int HttpStatusCode { get; private set; }
		/// <summary>
		/// Статус ответа Mindbox
		/// </summary>
		public string Status { get; private set; }
		/// <summary>
		/// Статус обработки заказа в Mindbox
		/// </summary>
		public string ProcessingStatus { get; private set; }
		/// <summary>
		/// Идентификатор ошибки Mindbox
		/// </summary>
		public string ErrorId { get; private set; }
		/// <summary>
		/// Текст ошибки Mindbox
		/// </summary>
		public string ErrorMessage { get; private set; }
		/// <summary>
		/// Длительность запроса в миллисекундах
		/// </summary>
		public long DurationMs { get; private set; }

		public static MindboxLoyaltyOrderResult Success(
			long? mindboxOrderId,
			int bonusesWrittenOff,
			int? bonusesToEarn,
			int httpStatusCode,
			string status,
			string processingStatus,
			string errorId,
			long durationMs)
		{
			return new MindboxLoyaltyOrderResult
			{
				Outcome = MindboxLoyaltyOrderOutcome.Success,
				MindboxOrderId = mindboxOrderId,
				BonusesWrittenOff = bonusesWrittenOff,
				BonusesToEarn = bonusesToEarn,
				HttpStatusCode = httpStatusCode,
				Status = status,
				ProcessingStatus = processingStatus,
				ErrorId = errorId,
				DurationMs = durationMs
			};
		}

		public static MindboxLoyaltyOrderResult Failure(
			MindboxLoyaltyOrderOutcome outcome,
			string errorMessage,
			int httpStatusCode = 0,
			string status = null,
			string processingStatus = null,
			string errorId = null,
			long durationMs = 0,
			long? mindboxOrderId = null)
		{
			return new MindboxLoyaltyOrderResult
			{
				Outcome = outcome,
				MindboxOrderId = mindboxOrderId,
				ErrorMessage = errorMessage,
				HttpStatusCode = httpStatusCode,
				Status = status,
				ProcessingStatus = processingStatus,
				ErrorId = errorId,
				DurationMs = durationMs
			};
		}
	}
}
