using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Diadoc.Api;
using Edo.Contracts.Messages.Dto;
using D = Diadoc.Api.DataXml.ON_NSCHFDOPPR_UserContract_970_05_03_01;

namespace DiadocApi.Services
{
	/// <summary>
	/// Формирует UserDataXml для УПД в формате приказа 970
	/// </summary>
	public static class DiadocUpdDataXmlMapper
	{
		public const string TypeNamedId = "UniversalTransferDocument";
		public const string Function = "СЧФ";
		public const string Version = "utd970_05_03_01";

		/// <summary>
		/// Формирует модель UserDataXml для УПД
		/// </summary>
		public static D.UniversalTransferDocument ToUserData(
			UniversalTransferDocumentInfo info,
			string senderBoxId,
			byte[] certificateRawData,
			string signerPosition = null,
			string powerOfAttorneyIssuerInn = null,
			string powerOfAttorneyRegistrationNumber = null,
			string powerOfAttorneyRepresentativeInn = null)
		{
			if(info == null)
			{
				throw new ArgumentNullException(nameof(info));
			}

			var products = info.Products?.ToList() ?? new System.Collections.Generic.List<ProductInfo>();

			var document = new D.UniversalTransferDocument
			{
				Function = D.UniversalTransferDocumentFunction.СЧФ,
				DocumentDate = info.Date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture),
				DocumentNumber = info.StringNumber,
				DocumentName = "Универсальный передаточный документ",
				Currency = "643",
				GovernmentContractInfo = info.GovContract,
				Sellers = ToOrganizations(info.Seller?.Organization),
				Buyers = ToOrganizations(info.Customer?.Organization),
				Shippers = ToShippers(info.Shipper?.Organization),
				Consignees = ToOrganizations(info.Consignee?.Organization),
				PaymentDocuments = info.Payments?
					.Select(payment => new D.PaymentDocumentInfoUtd970
					{
						Date = payment.PaymentDate,
						Number = payment.PaymentNum
					})
					.ToArray(),
				AdditionalInfoId = info.AdditionalInformation != null && info.AdditionalInformation.Any()
					? new D.AdditionalInfoId
					{
						AdditionalInfo = info.AdditionalInformation
							.Select(additional => new D.AdditionalInfo
							{
								Id = additional.Id,
								Value = additional.Value
							})
							.ToArray()
					}
					: null,
				DocumentShipments = info.BasisShipment == null
					? null
					: new[]
					{
						new D.DocumentRequisitesType
						{
							DocumentName = info.BasisShipment.Document,
							DocumentNumber = info.BasisShipment.Number,
							DocumentDate = info.BasisShipment.Date
						}
					},
				TransferInfo = new D.TransferInfo
				{
					OperationInfo = "Передача товаров",
					TransferDate = info.Date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)
				},
				Table = new D.InvoiceTable
				{
					Item = products.Select(ToTableItem).ToArray(),
					Total = products.Sum(product => product.Count * product.Price),
					TotalSpecified = true,
					TotalWithVatExcluded = products.Sum(product => product.Count * product.Price - (product.ValueAddedTax ?? 0m)),
					TotalWithVatExcludedSpecified = true,
					Vat = products.Sum(product => product.ValueAddedTax ?? 0m),
					VatSpecified = true
				},
				Signers = ToSigners(
					senderBoxId,
					certificateRawData,
					signerPosition,
					powerOfAttorneyIssuerInn,
					powerOfAttorneyRegistrationNumber,
					powerOfAttorneyRepresentativeInn)
			};

			return document;
		}

		private static D.ExtendedOrganizationInfoUtd970[] ToOrganizations(Edo.Contracts.Messages.Dto.OrganizationInfo organization)
		{
			if(organization == null)
			{
				return null;
			}

			return new[]
			{
				new D.ExtendedOrganizationInfoUtd970
				{
					Item = new D.ExtendedOrganizationDetailsUtd970
					{
						Inn = organization.Inn,
						Kpp = organization.Kpp,
						OrgName = organization.Name,
						OrgType = D.OrganizationType_DatabaseOrder.Item2,
						Address = organization.Address == null
							? null
							: new D.AddressUtd970
							{
								Item = new D.RussianAddressUtd970
								{
									OtherInfo = organization.Address.Address
								}
							}
					}
				}
			};
		}

		private static D.UniversalTransferDocumentShipper[] ToShippers(Edo.Contracts.Messages.Dto.OrganizationInfo organization)
		{
			if(organization == null)
			{
				return null;
			}

			return new[]
			{
				new D.UniversalTransferDocumentShipper
				{
					SameAsSeller = D.UniversalTransferDocumentShipperSameAsSeller.@false,
					Item = new D.ExtendedOrganizationDetailsUtd970
					{
						Inn = organization.Inn,
						Kpp = organization.Kpp,
						OrgName = organization.Name,
						OrgType = D.OrganizationType_DatabaseOrder.Item2
					}
				}
			};
		}

		private static D.InvoiceTableItem ToTableItem(ProductInfo product)
		{
			var subtotal = product.Count * product.Price;
			var vat = product.ValueAddedTax ?? 0m;

			return new D.InvoiceTableItem
			{
				Product = product.Name,
				Unit = product.OKEI,
				UnitName = product.UnitName,
				Quantity = product.Count,
				QuantitySpecified = true,
				Price = product.Price,
				PriceSpecified = true,
				SubtotalWithVatExcluded = subtotal - vat,
				SubtotalWithVatExcludedSpecified = true,
				Vat = vat,
				VatSpecified = true,
				Subtotal = subtotal,
				SubtotalSpecified = true,
				TaxRate = ToTaxRate(product.ValueAddedTax)
			};
		}

		private static D.TaxRateWithTwentyTwoPercent ToTaxRate(decimal? valueAddedTax)
		{
			if(!valueAddedTax.HasValue)
			{
				return D.TaxRateWithTwentyTwoPercent.NoVat;
			}

			switch(valueAddedTax.Value)
			{
				case 0m:
					return D.TaxRateWithTwentyTwoPercent.ZeroPercent;
				case 10m:
					return D.TaxRateWithTwentyTwoPercent.TenPercent;
				case 18m:
					return D.TaxRateWithTwentyTwoPercent.EighteenPercent;
				case 20m:
					return D.TaxRateWithTwentyTwoPercent.TwentyPercent;
				default:
					return D.TaxRateWithTwentyTwoPercent.NoVat;
			}
		}

		private static D.Signers ToSigners(
			string senderBoxId,
			byte[] certificateRawData,
			string signerPosition,
			string powerOfAttorneyIssuerInn,
			string powerOfAttorneyRegistrationNumber,
			string powerOfAttorneyRepresentativeInn)
		{
			var hasPowerOfAttorney = !string.IsNullOrWhiteSpace(powerOfAttorneyIssuerInn)
				&& !string.IsNullOrWhiteSpace(powerOfAttorneyRegistrationNumber)
				&& !string.IsNullOrWhiteSpace(powerOfAttorneyRepresentativeInn);

			var signer = new D.Signer
			{
				Certificate = new D.Certificate { CertificateBytes = certificateRawData },
				Position = string.IsNullOrWhiteSpace(signerPosition)
					? new D.SignerPosition
					{
						PositionSource = D.SignerPositionPositionSource.StorageByTitleTypeId
					}
					: new D.SignerPosition
					{
						PositionSource = D.SignerPositionPositionSource.Manual,
						Value = signerPosition
					},
				SignerPowersConfirmationMethod = hasPowerOfAttorney
					? D.SignerSignerPowersConfirmationMethod.Item3
					: D.SignerSignerPowersConfirmationMethod.Item6,
				SignerPowersConfirmationMethodSpecified = true
			};

			if(hasPowerOfAttorney)
			{
				signer.PowerOfAttorney = new D.PowerOfAttorney
				{
					Electronic = new D.Electronic
					{
						Item = new D.Storage
						{
							FullId = new D.StorageFullId
							{
								IssuerInn = powerOfAttorneyIssuerInn,
								RegistrationNumber = powerOfAttorneyRegistrationNumber,
								RepresentativeInn = powerOfAttorneyRepresentativeInn
							},
							UseDefault = D.StorageUseDefault.@false
						}
					}
				};
			}

			return new D.Signers
			{
				BoxId = senderBoxId,
				Signer = new[] { signer }
			};
		}
	}
}
