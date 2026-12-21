using System;
using System.Collections.Generic;
using System.Linq;
using Vodovoz.Core.Domain.Edo.Bills;

namespace Edo.Documents.Services
{
	/// <summary>
	/// Сравнение данных счета ЭДО по содержанию печатной формы
	/// </summary>
	public class EdoBillDocumentComparer : IEdoBillDocumentComparer
	{
		private const int _moneyDigits = 2;
		private const int _countDigits = 3;
		private const int _vatRateDigits = 4;

		/// <inheritdoc/>
		public bool AreEqual(EdoBillDocument sent, EdoBillDocument current)
		{
			if(sent == null)
			{
				throw new ArgumentNullException(nameof(sent));
			}

			if(current == null)
			{
				throw new ArgumentNullException(nameof(current));
			}

			return AreHeadersEqual(sent, current)
				&& AreSellersEqual(sent.Seller, current.Seller)
				&& AreBuyersEqual(sent.Buyer, current.Buyer)
				&& AreItemsEqual(sent.Items, current.Items);
		}

		private static bool AreHeadersEqual(EdoBillDocument sent, EdoBillDocument current) =>
			sent.Type == current.Type
			&& AreStringsEqual(sent.Number, current.Number)
			&& sent.Date.Date == current.Date.Date
			&& RoundMoney(sent.Sum) == RoundMoney(current.Sum)
			&& RoundMoney(sent.VatSum) == RoundMoney(current.VatSum)
			&& AreStringsEqual(sent.Author, current.Author)
			&& AreStringsEqual(sent.ContactPhone, current.ContactPhone)
			&& AreStringsEqual(sent.DeliveryAddress, current.DeliveryAddress)
			&& sent.IsSpecial == current.IsSpecial
			&& sent.IsWithoutVat == current.IsWithoutVat
			&& sent.HideDeliveryPoint == current.HideDeliveryPoint
			&& AreStringsEqual(sent.Basis, current.Basis)
			&& AreStringsEqual(sent.CargoReceiver, current.CargoReceiver)
			&& AreStringsEqual(sent.GovContract, current.GovContract);

		private static bool AreSellersEqual(EdoBillDocumentSeller sent, EdoBillDocumentSeller current)
		{
			if(sent == null || current == null)
			{
				return sent == current;
			}

			return AreStringsEqual(sent.Name, current.Name)
				&& AreStringsEqual(sent.FullName, current.FullName)
				&& AreStringsEqual(sent.Inn, current.Inn)
				&& AreStringsEqual(sent.Kpp, current.Kpp)
				&& AreStringsEqual(sent.Address, current.Address)
				&& AreStringsEqual(sent.Phone, current.Phone)
				&& AreStringsEqual(sent.Email, current.Email)
				&& AreStringsEqual(sent.BankName, current.BankName)
				&& AreStringsEqual(sent.BankCity, current.BankCity)
				&& AreStringsEqual(sent.Bik, current.Bik)
				&& AreStringsEqual(sent.CurrentAccount, current.CurrentAccount)
				&& AreStringsEqual(sent.CorrespondentAccount, current.CorrespondentAccount)
				&& AreStringsEqual(sent.LeaderName, current.LeaderName)
				&& AreStringsEqual(sent.AccountantName, current.AccountantName)
				&& AreStringsEqual(sent.EdoAccount, current.EdoAccount);
		}

		private static bool AreBuyersEqual(EdoBillDocumentBuyer sent, EdoBillDocumentBuyer current)
		{
			if(sent == null || current == null)
			{
				return sent == current;
			}

			return AreStringsEqual(sent.Name, current.Name)
				&& AreStringsEqual(sent.Address, current.Address)
				&& AreStringsEqual(sent.Inn, current.Inn)
				&& AreStringsEqual(sent.Kpp, current.Kpp)
				&& AreStringsEqual(sent.Contact, current.Contact)
				&& AreStringsEqual(sent.EdoAccount, current.EdoAccount);
		}

		private static bool AreItemsEqual(IEnumerable<EdoBillDocumentItem> sentItems, IEnumerable<EdoBillDocumentItem> currentItems)
		{
			var sentItemCounts = new Dictionary<ItemKey, int>();

			foreach(var item in sentItems ?? Enumerable.Empty<EdoBillDocumentItem>())
			{
				var key = CreateItemKey(item);
				sentItemCounts[key] = sentItemCounts.TryGetValue(key, out var count) ? count + 1 : 1;
			}

			foreach(var item in currentItems ?? Enumerable.Empty<EdoBillDocumentItem>())
			{
				var key = CreateItemKey(item);

				if(!sentItemCounts.TryGetValue(key, out var count) || count == 0)
				{
					return false;
				}

				sentItemCounts[key] = count - 1;
			}

			return sentItemCounts.Values.All(x => x == 0);
		}

		private static ItemKey CreateItemKey(EdoBillDocumentItem item) =>
			new ItemKey(
				NormalizeString(item.Name),
				item.NomenclatureId,
				NormalizeString(item.UnitName),
				Math.Round(item.Count, _countDigits, MidpointRounding.AwayFromZero),
				RoundMoney(item.Price),
				item.VatRate.HasValue ? Math.Round(item.VatRate.Value, _vatRateDigits, MidpointRounding.AwayFromZero) : (decimal?)null,
				RoundMoney(item.VatSum),
				RoundMoney(item.DiscountPercent),
				RoundMoney(item.DiscountSum),
				RoundMoney(item.Sum));

		private static bool AreStringsEqual(string sent, string current) =>
			string.Equals(NormalizeString(sent), NormalizeString(current), StringComparison.Ordinal);

		private static string NormalizeString(string value) => value ?? string.Empty;

		private static decimal RoundMoney(decimal value) =>
			Math.Round(value, _moneyDigits, MidpointRounding.AwayFromZero);

		private sealed class ItemKey : IEquatable<ItemKey>
		{
			private readonly string _name;
			private readonly int? _nomenclatureId;
			private readonly string _unitName;
			private readonly decimal _count;
			private readonly decimal _price;
			private readonly decimal? _vatRate;
			private readonly decimal _vatSum;
			private readonly decimal _discountPercent;
			private readonly decimal _discountSum;
			private readonly decimal _sum;

			public ItemKey(
				string name,
				int? nomenclatureId,
				string unitName,
				decimal count,
				decimal price,
				decimal? vatRate,
				decimal vatSum,
				decimal discountPercent,
				decimal discountSum,
				decimal sum)
			{
				_name = name;
				_nomenclatureId = nomenclatureId;
				_unitName = unitName;
				_count = count;
				_price = price;
				_vatRate = vatRate;
				_vatSum = vatSum;
				_discountPercent = discountPercent;
				_discountSum = discountSum;
				_sum = sum;
			}

			public bool Equals(ItemKey other) =>
				other != null
				&& string.Equals(_name, other._name, StringComparison.Ordinal)
				&& _nomenclatureId == other._nomenclatureId
				&& string.Equals(_unitName, other._unitName, StringComparison.Ordinal)
				&& _count == other._count
				&& _price == other._price
				&& _vatRate == other._vatRate
				&& _vatSum == other._vatSum
				&& _discountPercent == other._discountPercent
				&& _discountSum == other._discountSum
				&& _sum == other._sum;

			public override bool Equals(object obj) => Equals(obj as ItemKey);

			public override int GetHashCode()
			{
				unchecked
				{
					var hash = 17;
					hash = hash * 31 + StringComparer.Ordinal.GetHashCode(_name);
					hash = hash * 31 + _nomenclatureId.GetHashCode();
					hash = hash * 31 + StringComparer.Ordinal.GetHashCode(_unitName);
					hash = hash * 31 + _count.GetHashCode();
					hash = hash * 31 + _price.GetHashCode();
					hash = hash * 31 + _vatRate.GetHashCode();
					hash = hash * 31 + _sum.GetHashCode();
					return hash;
				}
			}
		}
	}
}
