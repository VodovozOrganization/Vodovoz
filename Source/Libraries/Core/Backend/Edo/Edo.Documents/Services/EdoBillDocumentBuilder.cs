using QS.Banks.Domain;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Vodovoz.Core.Domain.Clients;
using Vodovoz.Core.Domain.Contacts;
using Vodovoz.Core.Domain.Controllers;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.Edo.Bills;
using Vodovoz.Core.Domain.Employees;
using Vodovoz.Core.Domain.Goods;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Core.Domain.Orders.Documents;
using Vodovoz.Core.Domain.Orders.OrdersWithoutShipment;
using Vodovoz.Core.Domain.Organizations;

namespace Edo.Documents.Services
{
	/// <summary>
	/// Построитель данных счета ЭДО по правилам печатных форм счетов и реквизитов отправки неформализованных документов
	/// </summary>
	public class EdoBillDocumentBuilder : IEdoBillDocumentBuilder
	{
		private const int _moneyDigits = 2;
		private const int _maxCountDigits = 3;
		private const string _phonePrefix = "+7 ";
		private const string _phonesSeparator = "; ";
		private const string _contractDateFormat = "dd.MM.yy";
		private const string _fileDateFormat = "dd.MM.yyyy";
		private const string _billWithoutShipmentNumberPrefix = "Ф-";

		private static readonly DateTime _documentOrganizationNumberStartDate = new DateTime(2026, 1, 1);

		private readonly ICounterpartyEdoAccountEntityController _counterpartyEdoAccountController;

		/// <summary>
		/// Создает построитель данных счета ЭДО
		/// </summary>
		/// <param name="counterpartyEdoAccountController">Контроллер кабинетов ЭДО клиента</param>
		public EdoBillDocumentBuilder(ICounterpartyEdoAccountEntityController counterpartyEdoAccountController)
		{
			_counterpartyEdoAccountController = counterpartyEdoAccountController
				?? throw new ArgumentNullException(nameof(counterpartyEdoAccountController));
		}

		/// <inheritdoc/>
		public EdoBillDocument Build(OrderEntity order, OrderDocumentEntity billDocument)
		{
			if(order == null)
			{
				throw new ArgumentNullException(nameof(order));
			}

			if(billDocument == null)
			{
				throw new ArgumentNullException(nameof(billDocument));
			}

			EdoBillDocumentType type;

			switch(billDocument)
			{
				case BillDocumentEntity _:
					type = EdoBillDocumentType.Bill;
					break;
				case SpecialBillDocumentEntity _:
					type = EdoBillDocumentType.SpecialBill;
					break;
				default:
					throw new ArgumentException("Документ заказа не является счетом или особым счетом", nameof(billDocument));
			}

			var client = order.Client;
			var organization = order.Contract?.Organization;
			var isSpecial = type == EdoBillDocumentType.SpecialBill;
			var useSpecialFields = client.UseSpecialDocFields && isSpecial;
			var isWithoutVat = order.IsCashlessPaymentTypeAndOrganizationWithoutVAT;
			var hideDeliveryPoint = client.HideDeliveryPointForBill;
			var basis = BuildOrderBillBasis(client);

			var billData = new EdoBillDocument
			{
				Type = type,
				SourceDocumentId = billDocument.Id,
				Number = GetOrderBillNumber(order, billDocument),
				Date = order.BillDate.Date,
				Author = JoinEmployeeNameStrict(order.Author),
				ContactPhone = order.ContactPhone == null ? null : $"+7{order.ContactPhone.Number}",
				DeliveryAddress = hideDeliveryPoint ? null : order.DeliveryPoint?.ShortAddress,
				IsSpecial = isSpecial,
				IsWithoutVat = isWithoutVat,
				HideDeliveryPoint = hideDeliveryPoint,
				Basis = useSpecialFields && !string.IsNullOrWhiteSpace(basis) ? basis : null,
				CargoReceiver = useSpecialFields && !string.IsNullOrWhiteSpace(client.CargoReceiver) ? client.CargoReceiver : null,
				GovContract = useSpecialFields && !string.IsNullOrWhiteSpace(client.GovContract) ? client.GovContract : null,
				Seller = BuildSeller(organization, client, order.BillDate),
				Buyer = BuildBuyer(
					client,
					organization,
					useSpecialFields,
					FormatPhones(client.Phones, false)
						?? FormatPhones(order.DeliveryPoint?.Phones ?? Enumerable.Empty<PhoneEntity>(), false))
			};

			var totalSum = 0m;
			var vatSum = 0m;

			foreach(var orderItem in order.OrderItems.OrderBy(x => x.Id))
			{
				var count = orderItem.ActualCount ?? orderItem.Count;
				var total = orderItem.Price * count - orderItem.DiscountMoney;
				var includeNds = orderItem.IncludeNDS ?? 0;

				AddItem(billData, new EdoBillDocumentItem
				{
					Name = orderItem.Nomenclature?.OfficialName,
					NomenclatureId = orderItem.Nomenclature?.Id,
					UnitName = orderItem.Nomenclature?.Unit?.Name,
					Count = RoundCount(count, orderItem.Nomenclature),
					Price = RoundMoney(orderItem.Price),
					VatRate = isWithoutVat ? null : orderItem.ValueAddedTax,
					VatSum = RoundMoney(includeNds),
					DiscountPercent = RoundMoney(orderItem.Discount),
					DiscountSum = RoundMoney(orderItem.DiscountMoney),
					Sum = RoundMoney(total)
				});

				totalSum += total;
				vatSum += count > 0 ? includeNds : 0;
			}

			billData.Sum = RoundMoney(totalSum);
			billData.VatSum = isWithoutVat ? 0 : RoundMoney(vatSum);

			return billData;
		}

		/// <inheritdoc/>
		public EdoBillDocument Build(OrderWithoutShipmentForDebtEntity bill)
		{
			if(bill == null)
			{
				throw new ArgumentNullException(nameof(bill));
			}

			var billData = CreateBillWithoutShipmentData(bill, EdoBillDocumentType.BillWithoutShipmentForDebt);
			billData.Author = JoinEmployeeNameSkippingEmpty(bill.Author);
			billData.Buyer = BuildBuyer(bill.Client, bill.Organization, false, FormatPhones(bill.Client.Phones, true));

			AddItem(billData, new EdoBillDocumentItem
			{
				Name = bill.DebtName,
				Count = 1,
				Price = RoundMoney(bill.DebtSum),
				VatRate = bill.ValueAddedTax,
				VatSum = RoundMoney(bill.IncludeNDS),
				Sum = RoundMoney(bill.DebtSum)
			});

			billData.Sum = RoundMoney(bill.DebtSum);
			billData.VatSum = RoundMoney(bill.IncludeNDS);

			return billData;
		}

		/// <inheritdoc/>
		public EdoBillDocument Build(OrderWithoutShipmentForAdvancePaymentEntity bill)
		{
			if(bill == null)
			{
				throw new ArgumentNullException(nameof(bill));
			}

			var billData = CreateBillWithoutShipmentData(bill, EdoBillDocumentType.BillWithoutShipmentForAdvancePayment);
			billData.Author = JoinEmployeeNameStrict(bill.Author);
			billData.Basis = BuildBillWithoutShipmentBasis(bill.Client);
			billData.Buyer = BuildBuyer(bill.Client, bill.Organization, false, FormatPhones(bill.Client.Phones, true));

			var totalSum = 0m;
			var vatSum = 0m;

			foreach(var billItem in bill.OrderWithoutDeliveryForAdvancePaymentItems.OrderBy(x => x.Id))
			{
				var total = billItem.Price * billItem.Count - billItem.DiscountMoney;
				var includeNds = billItem.IncludeNDS ?? 0;

				AddItem(billData, new EdoBillDocumentItem
				{
					Name = billItem.Nomenclature?.OfficialName,
					NomenclatureId = billItem.Nomenclature?.Id,
					UnitName = billItem.Nomenclature?.Unit?.Name,
					Count = RoundCount(billItem.Count, billItem.Nomenclature),
					Price = RoundMoney(billItem.Price),
					VatRate = billItem.ValueAddedTax,
					VatSum = RoundMoney(includeNds),
					DiscountPercent = RoundMoney(billItem.Discount),
					DiscountSum = RoundMoney(billItem.DiscountMoney),
					Sum = RoundMoney(total)
				});

				totalSum += total;
				vatSum += billItem.Count > 0 ? includeNds : 0;
			}

			billData.Sum = RoundMoney(totalSum);
			billData.VatSum = RoundMoney(vatSum);

			return billData;
		}

		/// <inheritdoc/>
		public EdoBillDocument Build(OrderWithoutShipmentForPaymentEntity bill)
		{
			if(bill == null)
			{
				throw new ArgumentNullException(nameof(bill));
			}

			var orders = bill.OrderWithoutDeliveryForPaymentItems
				.OrderBy(x => x.Id)
				.Select(x => x.Order)
				.Where(x => x != null)
				.ToList();

			var deliveryPointPhones = orders
				.Select(x => x.DeliveryPoint)
				.Where(x => x != null)
				.SelectMany(x => x.Phones);

			var billData = CreateBillWithoutShipmentData(bill, EdoBillDocumentType.BillWithoutShipmentForPayment);
			billData.Author = JoinEmployeeNameStrict(bill.Author);
			billData.Basis = BuildBillWithoutShipmentBasis(bill.Client);
			billData.Buyer = BuildBuyer(
				bill.Client,
				bill.Organization,
				false,
				FormatPhones(bill.Client.Phones, true) ?? FormatPhones(deliveryPointPhones, true));

			var itemGroups = orders
				.SelectMany(x => x.OrderItems.OrderBy(item => item.Id))
				.GroupBy(x => new { NomenclatureId = x.Nomenclature?.Id, x.Price })
				.OrderBy(x => x.Key.NomenclatureId)
				.ThenBy(x => x.Key.Price);

			var totalSum = 0m;
			var vatSum = 0m;

			foreach(var itemGroup in itemGroups)
			{
				var firstItem = itemGroup.First();
				var count = itemGroup.Sum(x => x.ActualCount ?? x.Count);
				var total = itemGroup.Sum(x => x.Price * (x.ActualCount ?? x.Count) - x.DiscountMoney);
				var includeNds = itemGroup.Sum(x => x.IncludeNDS ?? 0);

				AddItem(billData, new EdoBillDocumentItem
				{
					Name = firstItem.Nomenclature?.OfficialName,
					NomenclatureId = itemGroup.Key.NomenclatureId,
					UnitName = firstItem.Nomenclature?.Unit?.Name,
					Count = RoundCount(count, firstItem.Nomenclature),
					Price = RoundMoney(itemGroup.Key.Price),
					VatRate = firstItem.ValueAddedTax,
					VatSum = RoundMoney(includeNds),
					DiscountPercent = RoundMoney(itemGroup.Sum(x => x.Discount)),
					DiscountSum = RoundMoney(itemGroup.Sum(x => x.DiscountMoney)),
					Sum = RoundMoney(total)
				});

				totalSum += total;
				vatSum += count > 0 ? includeNds : 0;
			}

			billData.Sum = RoundMoney(totalSum);
			billData.VatSum = RoundMoney(vatSum);

			return billData;
		}

		/// <inheritdoc/>
		public EdoInformalSendRequisites BuildSendRequisites(EdoBillDocument billDocument, CounterpartyEntity client)
		{
			if(billDocument == null)
			{
				throw new ArgumentNullException(nameof(billDocument));
			}

			if(client == null)
			{
				throw new ArgumentNullException(nameof(client));
			}

			return new EdoInformalSendRequisites
			{
				FileName = $"Счёт №{billDocument.Number} от {billDocument.Date.ToString(_fileDateFormat, CultureInfo.InvariantCulture)}.pdf",
				DocumentNumber = billDocument.Number,
				DocumentDate = billDocument.Date,
				DocumentSum = billDocument.Sum,
				Sender = new InformalEdoDocumentParticipant
				{
					Inn = billDocument.Seller?.Inn,
					Kpp = billDocument.Seller?.Kpp,
					FullName = billDocument.Seller?.FullName,
					EdoAccount = billDocument.Seller?.EdoAccount
				},
				Receiver = new InformalEdoDocumentParticipant
				{
					Inn = client.INN,
					Kpp = client.KPP,
					FullName = client.FullName,
					EdoAccount = billDocument.Buyer?.EdoAccount
				}
			};
		}

		/// <inheritdoc/>
		public EdoInformalSendRequisites BuildEquipmentTransferSendRequisites(OrderEntity order, EquipmentTransferDocumentEntity document)
		{
			if(order == null)
			{
				throw new ArgumentNullException(nameof(order));
			}

			if(document == null)
			{
				throw new ArgumentNullException(nameof(document));
			}

			var organization = order.Contract?.Organization;
			var documentDate = document.DocumentDate ?? order.DeliveryDate ?? order.CreateDate ?? DateTime.Now;

			var depositSum = order.OrderItems
				.Where(x => x.Nomenclature != null && x.Nomenclature.Category == NomenclatureCategory.deposit)
				.Sum(x => Math.Round((x.ActualCount ?? x.Count) * x.Price, _moneyDigits));

			return new EdoInformalSendRequisites
			{
				FileName = $"Документ заказа №{order.Id} от {documentDate.ToString(_fileDateFormat, CultureInfo.InvariantCulture)}.pdf",
				DocumentNumber = order.Id.ToString(CultureInfo.InvariantCulture),
				DocumentDate = documentDate,
				DocumentSum = depositSum,
				Sender = new InformalEdoDocumentParticipant
				{
					Inn = organization?.INN,
					Kpp = organization?.KPP,
					FullName = organization?.FullName,
					EdoAccount = organization?.TaxcomEdoSettings?.EdoAccount
				},
				Receiver = new InformalEdoDocumentParticipant
				{
					Inn = order.Client?.INN,
					Kpp = order.Client?.KPP,
					FullName = order.Client?.FullName,
					EdoAccount = GetEdoAccount(order.Client, organization)
				}
			};
		}

		private EdoBillDocument CreateBillWithoutShipmentData(OrderWithoutShipmentEntityBase bill, EdoBillDocumentType type)
		{
			var billDate = bill.CreateDate ?? throw new InvalidOperationException("У счета без отгрузки не заполнена дата создания");

			return new EdoBillDocument
			{
				Type = type,
				SourceDocumentId = bill.Id,
				Number = $"{_billWithoutShipmentNumberPrefix}{bill.Id}",
				Date = billDate.Date,
				Seller = BuildSeller(bill.Organization, bill.Client, billDate)
			};
		}

		private EdoBillDocumentSeller BuildSeller(OrganizationEntity organization, CounterpartyEntity client, DateTime billDate)
		{
			if(organization == null)
			{
				throw new InvalidOperationException("Не указана организация счета");
			}

			var version = organization.OrganizationVersionOnDate(billDate);
			var account = GetSellerAccount(organization, client);
			var phone = organization.Phones
				.OrderBy(x => x.Id)
				.FirstOrDefault(x => !x.IsArchive);

			return new EdoBillDocumentSeller
			{
				Name = organization.Name,
				FullName = organization.FullName,
				Inn = organization.INN,
				Kpp = organization.KPP,
				Address = version?.JurAddress,
				Phone = phone?.Number == null ? null : _phonePrefix + phone.Number,
				Email = organization.Email,
				BankName = account?.InBank?.Name,
				BankCity = account?.InBank?.City,
				Bik = account?.InBank?.Bik,
				CurrentAccount = account?.Number,
				CorrespondentAccount = account?.BankCorAccount?.CorAccountNumber,
				LeaderName = FormatEmployeeInitials(version?.Leader),
				AccountantName = FormatEmployeeInitials(version?.Accountant),
				EdoAccount = organization.TaxcomEdoSettings?.EdoAccount
			};
		}

		private static Account GetSellerAccount(OrganizationEntity organization, CounterpartyEntity client) =>
			client.UseSpecialDocFields && client.OurOrganizationAccountForBills != null
				? client.OurOrganizationAccountForBills
				: organization.DefaultAccount;

		private EdoBillDocumentBuyer BuildBuyer(
			CounterpartyEntity client,
			OrganizationEntity organization,
			bool useSpecialFields,
			string contact)
		{
			if(client == null)
			{
				throw new InvalidOperationException("Не указан клиент счета");
			}

			return new EdoBillDocumentBuyer
			{
				Name = useSpecialFields && !string.IsNullOrWhiteSpace(client.SpecialCustomer)
					? client.SpecialCustomer
					: client.FullName,
				Inn = client.INN,
				Kpp = useSpecialFields && !string.IsNullOrWhiteSpace(client.PayerSpecialKPP)
					? client.PayerSpecialKPP
					: client.KPP,
				Address = useSpecialFields && !string.IsNullOrWhiteSpace(client.SpecialDeliveryAddress)
					? client.SpecialDeliveryAddress
					: client.JurAddress,
				Contact = contact,
				EdoAccount = GetEdoAccount(client, organization)
			};
		}

		private string GetEdoAccount(CounterpartyEntity client, OrganizationEntity organization)
		{
			if(client == null)
			{
				return null;
			}

			return _counterpartyEdoAccountController
				.GetDefaultCounterpartyEdoAccountByOrganizationId(client, organization?.Id)
				?.PersonalAccountIdInEdo;
		}

		private static string GetOrderBillNumber(OrderEntity order, OrderDocumentEntity billDocument) =>
			order.DeliveryDate >= _documentOrganizationNumberStartDate
				? billDocument.DocumentOrganizationCounter?.DocumentNumber ?? order.Id.ToString(CultureInfo.InvariantCulture)
				: order.Id.ToString(CultureInfo.InvariantCulture);

		private static string BuildOrderBillBasis(CounterpartyEntity client)
		{
			if(!string.IsNullOrWhiteSpace(client.SpecialContractNumber) && client.SpecialContractDate.HasValue)
			{
				return client.SpecialContractName == null
					? null
					: $"{client.SpecialContractName} №{client.SpecialContractNumber} от "
						+ client.SpecialContractDate.Value.ToString(_contractDateFormat, CultureInfo.InvariantCulture);
			}

			return client.SpecialContractName;
		}

		private static string BuildBillWithoutShipmentBasis(CounterpartyEntity client)
		{
			if(!client.UseSpecialDocFields)
			{
				return null;
			}

			var basis = string.Concat(
				string.IsNullOrWhiteSpace(client.SpecialContractName) ? string.Empty : client.SpecialContractName,
				string.IsNullOrWhiteSpace(client.SpecialContractNumber) ? string.Empty : $" №{client.SpecialContractNumber}",
				client.SpecialContractDate.HasValue
					? " от " + client.SpecialContractDate.Value.ToString(_contractDateFormat, CultureInfo.InvariantCulture)
					: string.Empty);

			return basis.Length == 0 ? null : basis;
		}

		private static string FormatPhones(IEnumerable<PhoneEntity> phones, bool distinct)
		{
			var values = phones
				.Where(x => !x.IsArchive && x.Number != null)
				.OrderBy(x => x.Id)
				.Select(x => _phonePrefix + x.Number + (x.Comment == null ? string.Empty : " " + x.Comment));

			if(distinct)
			{
				values = values.Distinct();
			}

			var result = string.Join(_phonesSeparator, values);

			return result.Length == 0 ? null : result;
		}

		private static string JoinEmployeeNameStrict(EmployeeEntity employee)
		{
			if(employee == null || employee.LastName == null || employee.Name == null || employee.Patronymic == null)
			{
				return null;
			}

			return $"{employee.LastName} {employee.Name} {employee.Patronymic}";
		}

		private static string JoinEmployeeNameSkippingEmpty(EmployeeEntity employee)
		{
			if(employee == null)
			{
				return null;
			}

			return string.Join(" ", new[] { employee.LastName, employee.Name, employee.Patronymic }.Where(x => x != null));
		}

		private static string FormatEmployeeInitials(EmployeeEntity employee)
		{
			if(employee == null)
			{
				return null;
			}

			return $"{employee.LastName} {FirstLetter(employee.Name)}.{FirstLetter(employee.Patronymic)}.";
		}

		private static string FirstLetter(string value) =>
			string.IsNullOrEmpty(value) ? string.Empty : value.Substring(0, 1);

		private static void AddItem(EdoBillDocument billData, EdoBillDocumentItem item)
		{
			item.BillDocument = billData;
			billData.Items.Add(item);
		}

		private static decimal RoundMoney(decimal value) =>
			Math.Round(value, _moneyDigits, MidpointRounding.AwayFromZero);

		private static decimal RoundCount(decimal value, NomenclatureEntity nomenclature)
		{
			var digits = Math.Min(Math.Max((int)(nomenclature?.Unit?.Digits ?? 0), 0), _maxCountDigits);

			return Math.Round(value, digits, MidpointRounding.AwayFromZero);
		}
	}
}
