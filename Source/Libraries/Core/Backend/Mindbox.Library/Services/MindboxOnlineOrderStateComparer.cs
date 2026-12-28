using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;

namespace Mindbox.Library.Services
{
	/// <summary>
	/// Сравнение снимка и текущего состояния онлайн-заказа
	/// </summary>
	public static class MindboxOnlineOrderStateComparer
	{
		/// <summary>
		/// Проверяет изменение состава, цены или стоимости доставки
		/// </summary>
		/// <param name="snapshot">Ранее отправленный снимок</param>
		/// <param name="current">Текущее состояние заказа</param>
		/// <returns>Признак изменения состава</returns>
		public static bool HasCompositionChanges(MindboxOnlineOrderState snapshot, MindboxOnlineOrderState current)
		{
			if(snapshot is null || current is null)
			{
				return true;
			}

			var snapshotLines = (snapshot.Lines ?? new List<MindboxOnlineOrderStateLine>())
				.Where(line => line != null)
				.ToList();
			var currentLines = (current.Lines ?? new List<MindboxOnlineOrderStateLine>())
				.Where(line => line != null)
				.ToList();

			if(snapshot.DeliveryCost != current.DeliveryCost
				|| snapshot.TotalPrice != current.TotalPrice
				|| snapshotLines.Count != currentLines.Count)
			{
				return true;
			}

			var snapshotLineSignatures = snapshotLines
				.Select(GetCompositionSignature)
				.OrderBy(signature => signature, StringComparer.Ordinal);

			var currentLineSignatures = currentLines
				.Select(GetCompositionSignature)
				.OrderBy(signature => signature, StringComparer.Ordinal);

			return !snapshotLineSignatures.SequenceEqual(currentLineSignatures, StringComparer.Ordinal);
		}

		/// <summary>
		/// Проверяет изменение статуса заказа
		/// </summary>
		/// <param name="snapshot">Ранее отправленный снимок</param>
		/// <param name="current">Текущее состояние заказа</param>
		/// <returns>Признак изменения статуса</returns>
		public static bool HasStatusChanges(MindboxOnlineOrderState snapshot, MindboxOnlineOrderState current)
		{
			if(snapshot is null || current is null)
			{
				return false;
			}

			if(snapshot.Status != current.Status)
			{
				return true;
			}

			var snapshotStatusSignatures = (snapshot.Lines ?? new List<MindboxOnlineOrderStateLine>())
				.Where(line => line != null)
				.Select(line => $"{line.LineId ?? string.Empty}\u001f{line.Status}")
				.OrderBy(signature => signature, StringComparer.Ordinal);

			var currentStatusSignatures = (current.Lines ?? new List<MindboxOnlineOrderStateLine>())
				.Where(line => line != null)
				.Select(line => $"{line.LineId ?? string.Empty}\u001f{line.Status}")
				.OrderBy(signature => signature, StringComparer.Ordinal);

			return !snapshotStatusSignatures.SequenceEqual(currentStatusSignatures, StringComparer.Ordinal);
		}

		/// <summary>
		/// Проверяет наличие любых изменений
		/// </summary>
		/// <param name="snapshot">Ранее отправленный снимок</param>
		/// <param name="current">Текущее состояние заказа</param>
		/// <returns>Признак наличия изменений</returns>
		public static bool HasChanges(MindboxOnlineOrderState snapshot, MindboxOnlineOrderState current)
		{
			return HasCompositionChanges(snapshot, current) || HasStatusChanges(snapshot, current);
		}

		/// <summary>
		/// Восстанавливает снимок состояния онлайн-заказа
		/// </summary>
		public static MindboxOnlineOrderState DeserializeSnapshot(string snapshot)
		{
			if(string.IsNullOrWhiteSpace(snapshot))
			{
				return null;
			}

			try
			{
				return JsonSerializer.Deserialize<MindboxOnlineOrderState>(snapshot);
			}
			catch(JsonException)
			{
				return null;
			}
		}

		/// <summary>
		/// Возвращает позиции текущего состояния, статус которых отличается от снимка
		/// </summary>
		/// <param name="snapshot">Ранее отправленный снимок</param>
		/// <param name="current">Текущее состояние заказа</param>
		/// <returns>Позиции с изменившимся статусом</returns>
		public static IReadOnlyCollection<MindboxOnlineOrderStateLine> GetLinesWithChangedStatus(
			MindboxOnlineOrderState snapshot,
			MindboxOnlineOrderState current)
		{
			var result = new List<MindboxOnlineOrderStateLine>();

			if(snapshot?.Lines is null || current?.Lines is null)
			{
				return result;
			}

			var snapshotLines = snapshot.Lines
				.Where(line => line != null)
				.GroupBy(line => line.LineId ?? string.Empty, StringComparer.Ordinal)
				.ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);

			foreach(var currentLine in current.Lines)
			{
				if(currentLine is null)
				{
					continue;
				}

				if(!snapshotLines.TryGetValue(currentLine.LineId ?? string.Empty, out var snapshotGroup)
					|| !snapshotGroup.Any(snapshotLine => snapshotLine.Status == currentLine.Status))
				{
					result.Add(currentLine);
				}
			}

			return result;
		}

		private static string GetCompositionSignature(MindboxOnlineOrderStateLine line)
		{
			return string.Concat(
				line.LineId ?? string.Empty,
				"\u001f",
				line.ProductId ?? string.Empty,
				"\u001f",
				NormalizeDecimal(line.Quantity),
				"\u001f",
				NormalizeDecimal(line.BasePricePerItem),
				"\u001f",
				line.BonusesWrittenOff.ToString(CultureInfo.InvariantCulture));
		}

		private static string NormalizeDecimal(decimal value)
		{
			var formatted = value.ToString(CultureInfo.InvariantCulture);

			if(formatted.IndexOf('.') < 0)
			{
				return formatted;
			}

			var trimmed = formatted.TrimEnd('0');

			return trimmed.EndsWith(".", StringComparison.Ordinal)
				? trimmed.Substring(0, trimmed.Length - 1)
				: trimmed;
		}
	}
}
