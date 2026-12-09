using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Core.Infrastructure;
using Vodovoz.Core.Data.Repositories;

namespace Edo.Receipt.Sender
{
	/// <summary>
	/// Формирует текст сводного уведомления о проблемных чеках в пределах заданных ограничений длины.
	/// </summary>
	internal static class ReceiptQueueSummaryMessageBuilder
	{
		private const int _maxDocumentsPerSection = 30;
		private const int _maxErrorLength = 200;
		private const int _maxSummaryLength = 15000;

		/// <summary>
		/// Собирает сводный текст по зависшим и ошибочным чекам с сохранением полных счётчиков в заголовке.
		/// </summary>
		public static string Build(
			IReadOnlyCollection<ProblematicFiscalDocumentNode> stalledDocuments,
			IReadOnlyCollection<ProblematicFiscalDocumentNode> failedDocuments,
			IReadOnlyDictionary<int, string> checkErrorsByDocId,
			Func<int, string> tryGetRetailPointName)
		{
			var totalCount = stalledDocuments.Count + failedDocuments.Count;
			var builder = new StringBuilder();
			builder.AppendLine(
				$"Обнаружены проблемные чеки (всего: {totalCount}, в очереди кассы: {stalledDocuments.Count}, с ошибкой: {failedDocuments.Count}):");

			// При наличии обеих секций делим лимит длины сообщения пополам, чтобы первая секция не вытеснила вторую
			var stalledMaxTotalLength = failedDocuments.Count > 0 ? _maxSummaryLength / 2 : _maxSummaryLength;

			AppendSection(
				builder,
				"В очереди кассы:",
				stalledDocuments,
				stalledMaxTotalLength,
				tryGetRetailPointName,
				document =>
				{
					checkErrorsByDocId.TryGetValue(document.DocumentId, out var checkError);
					var truncated = TruncateText(checkError, _maxErrorLength);
					return string.IsNullOrWhiteSpace(truncated)
						? string.Empty
						: $", ошибка проверки кассы: {truncated}";
				});

			AppendSection(
				builder,
				"С ошибкой фискализации / отправки:",
				failedDocuments,
				_maxSummaryLength,
				tryGetRetailPointName,
				document =>
				{
					var truncated = TruncateText(document.FailureMessage, _maxErrorLength);
					return string.IsNullOrWhiteSpace(truncated)
						? string.Empty
						: $", ошибка: {truncated}";
				});

			return builder.ToString().TrimEnd();
		}

		private static void AppendSection(
			StringBuilder builder,
			string title,
			IReadOnlyCollection<ProblematicFiscalDocumentNode> documents,
			int maxTotalLength,
			Func<int, string> tryGetRetailPointName,
			Func<ProblematicFiscalDocumentNode, string> suffixSelector)
		{
			if(documents.Count == 0)
			{
				return;
			}

			builder.AppendLine();
			builder.AppendLine(title);

			var shownCount = 0;
			foreach(var document in documents.Take(_maxDocumentsPerSection))
			{
				var line = FormatDocumentLine(shownCount + 1, document, tryGetRetailPointName, suffixSelector(document));
				var remainingAfterLine = documents.Count - (shownCount + 1);
				var tailLength = remainingAfterLine > 0
					? Environment.NewLine.Length + FormatHiddenTail(remainingAfterLine).Length
					: 0;

				if(builder.Length + line.Length + Environment.NewLine.Length + tailLength > maxTotalLength)
				{
					break;
				}

				builder.AppendLine(line);
				shownCount++;
			}

			var hiddenCount = documents.Count - shownCount;
			if(hiddenCount > 0)
			{
				builder.AppendLine(FormatHiddenTail(hiddenCount));
			}
		}

		private static string FormatHiddenTail(int hiddenCount) => $"... и ещё {hiddenCount} чеков";

		private static string FormatDocumentLine(
			int index,
			ProblematicFiscalDocumentNode document,
			Func<int, string> tryGetRetailPointName,
			string suffix)
		{
			var docNumber = string.IsNullOrWhiteSpace(document.DocumentNumber) ? "-" : document.DocumentNumber;
			var orderId = document.OrderId?.ToString(CultureInfo.InvariantCulture) ?? "не указан";
			var taskId = document.EdoTaskId.ToString(CultureInfo.InvariantCulture);
			var cashboxName = document.CashboxId.HasValue
				? (tryGetRetailPointName(document.CashboxId.Value) ?? $"Касса №{document.CashboxId.Value}")
				: "не указана";
			var statusDisplay = document.Status.GetEnumDisplayName();
			var since = document.StatusChangeTime ?? document.CreationTime;

			return $"{index}. Чек №{docNumber} (Id: {document.DocumentId}), заказ №{orderId}, задача ЭДО №{taskId}, касса: {cashboxName}, статус: {statusDisplay}, с {since:dd.MM.yyyy HH:mm:ss}{suffix}";
		}

		private static string TruncateText(string text, int maxLength)
		{
			if(string.IsNullOrWhiteSpace(text))
			{
				return string.Empty;
			}

			var singleLine = text.Replace("\r", " ").Replace("\n", " ").Trim();
			if(singleLine.Length <= maxLength)
			{
				return singleLine;
			}

			return singleLine.Substring(0, maxLength) + "...";
		}
	}
}
