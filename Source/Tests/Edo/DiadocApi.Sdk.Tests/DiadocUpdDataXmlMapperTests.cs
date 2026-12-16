using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Diadoc.Api;
using DiadocApi.Services;
using Edo.Contracts.Messages.Dto;
using NUnit.Framework;
using OrganizationInfo = Edo.Contracts.Messages.Dto.OrganizationInfo;
using D = Diadoc.Api.DataXml.ON_NSCHFDOPPR_UserContract_970_05_03_01;

namespace DiadocApi.Sdk.Tests
{
	[TestFixture]
	public class DiadocUpdDataXmlMapperTests
	{
		[Test]
		public void ToUserData_MapsDocumentAndCanBeSerialized()
		{
			var info = new UniversalTransferDocumentInfo
			{
				StringNumber = "УПД-1",
				Date = new DateTime(2026, 12, 16),
				GovContract = "ГК-1",
				Seller = new SellerInfo
				{
					Organization = new OrganizationInfo { Name = "Продавец", Inn = "7700000001", Kpp = "770001001" }
				},
				Customer = new CustomerInfo
				{
					Organization = new OrganizationInfo { Name = "Покупатель", Inn = "7700000002" }
				},
				Shipper = new ShipperInfo
				{
					Organization = new OrganizationInfo { Name = "Грузоотправитель", Inn = "7700000003" }
				},
				Consignee = new ConsigneeInfo
				{
					Organization = new OrganizationInfo
					{
						Name = "Грузополучатель",
						Inn = "7700000004",
						Address = new AddressInfo { Address = "г. Москва, ул. Тестовая, 1" }
					}
				},
				Payments = new List<PaymentInfo>
				{
					new PaymentInfo { PaymentNum = "П-1", PaymentDate = "01.12.2026" }
				},
				AdditionalInformation = new List<UpdAdditionalInfo>
				{
					new UpdAdditionalInfo { Id = "1", Value = "Доп. сведения" }
				},
				BasisShipment = new BasisShipmentInfo
				{
					Document = "Договор",
					Number = "Д-1",
					Date = "01.12.2026"
				},
				Products = new List<ProductInfo>
				{
					new ProductInfo
					{
						Name = "Товар",
						UnitName = "шт",
						OKEI = "796",
						Code = "ART-1",
						Count = 2,
						Price = 100,
						ValueAddedTax = 20
					}
				}
			};

			var document = DiadocUpdDataXmlMapper.ToUserData(info, "box-id", new byte[] { 1, 2, 3 });

			Assert.That(document.DocumentNumber, Is.EqualTo("УПД-1"));
			Assert.That(document.DocumentDate, Is.EqualTo("16.12.2026"));
			Assert.That(document.Currency, Is.EqualTo("643"));
			Assert.That(((D.ExtendedOrganizationDetailsUtd970)document.Sellers[0].Item).Inn, Is.EqualTo("7700000001"));
			Assert.That(((D.ExtendedOrganizationDetailsUtd970)document.Buyers[0].Item).Inn, Is.EqualTo("7700000002"));
			Assert.That(document.DocumentShipments[0].DocumentNumber, Is.EqualTo("Д-1"));
			Assert.That(document.Signers.BoxId, Is.EqualTo("box-id"));
			Assert.That(document.PaymentDocuments[0].Number, Is.EqualTo("П-1"));
			Assert.That(document.AdditionalInfoId.AdditionalInfo[0].Value, Is.EqualTo("Доп. сведения"));

			var item = document.Table.Item.Single();
			Assert.That(item.Product, Is.EqualTo("Товар"));
			Assert.That(item.Subtotal, Is.EqualTo(200));
			Assert.That(item.Vat, Is.EqualTo(20));

			var xml = Encoding.UTF8.GetString(document.SerializeToXml());
			Assert.That(xml, Does.Contain("UniversalTransferDocument"));
			Assert.That(xml, Does.Contain("УПД-1"));
		}
	}
}
