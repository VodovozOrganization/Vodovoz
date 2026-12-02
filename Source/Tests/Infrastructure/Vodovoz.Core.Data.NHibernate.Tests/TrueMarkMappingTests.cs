using TrueMark.Contracts;
using FluentNHibernate.Cfg;
using FluentNHibernate.Cfg.Db;
using System;
using System.Linq;
using Vodovoz.Core.Data.NHibernate.Clients;
using Vodovoz.Core.Data.NHibernate.Mapping.TrueMark;
using Vodovoz.Core.Domain.Clients;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.TrueMark;
using Vodovoz.Data.NHibernate.HibernateMapping.Counterparty;
using Xunit;

namespace Vodovoz.Core.Data.NHibernate.Tests
{
	public class TrueMarkMappingTests
	{
		[Fact]
		public void RegisteredTrueMarkProductGroups_MappingType_ShouldBeOneToManyCollection()
		{
			var configuration = Fluently.Configure()
				.Database(SQLiteConfiguration.Standard.InMemory())
				.Mappings(m =>
				{
					m.FluentMappings.Add<CounterpartyMap>();
					m.FluentMappings.Add<CounterpartyTrueMarkProductGroupMap>();
				})
				.BuildConfiguration();

			var classMapping = configuration.GetClassMapping(typeof(CounterpartyEntity));
			var property = classMapping.GetProperty(nameof(CounterpartyEntity.RegisteredTrueMarkProductGroups));

			Assert.NotNull(property);
			Assert.True(property.Value is global::NHibernate.Mapping.Collection collection && collection.IsOneToMany);

			var childMapping = configuration.GetClassMapping(typeof(CounterpartyTrueMarkProductGroup));
			var productTypeProp = childMapping.GetProperty(nameof(CounterpartyTrueMarkProductGroup.ProductGroup));
			Assert.NotNull(productTypeProp);
			Assert.Contains("GenericEnumMapper", productTypeProp.Type.GetType().Name);
		}

		[Fact]
		public void CheckCodeParts_MappedToSeparateColumns_InsteadOfCheckCode()
		{
			var configuration = Fluently.Configure()
				.Database(SQLiteConfiguration.Standard.InMemory())
				.Mappings(m =>
				{
					m.FluentMappings.Add<TrueMarkIdentificationCodeMap>();
					m.FluentMappings.Add<TrueMarkGroupCodeMap>();
					m.FluentMappings.Add<StagingTrueMarkCodeMap>();
				})
				.BuildConfiguration();

			AssertCheckCodeColumns(configuration, typeof(TrueMarkIdentificationCode));
			AssertCheckCodeColumns(configuration, typeof(TrueMarkGroupCode));
			AssertCheckCodeColumns(configuration, typeof(StagingTrueMarkCode));

			var identificationMapping = configuration.GetClassMapping(typeof(TrueMarkIdentificationCode));
			Assert.DoesNotContain(identificationMapping.PropertyClosureIterator.Select(p => p.Name), n => n == "CheckCode");
		}

		private static void AssertCheckCodeColumns(global::NHibernate.Cfg.Configuration configuration, Type entityType)
		{
			var mapping = configuration.GetClassMapping(entityType);

			Assert.Equal("check_code_key", mapping.GetProperty("CheckCodeKey").ColumnIterator.Single().Text);
			Assert.Equal("check_code_value", mapping.GetProperty("CheckCodeValue").ColumnIterator.Single().Text);
			Assert.Equal("crypto_tail_key", mapping.GetProperty("CryptoTailKey").ColumnIterator.Single().Text);
			Assert.Equal("crypto_tail_value", mapping.GetProperty("CryptoTailValue").ColumnIterator.Single().Text);
		}
		[Fact]
		public void ProductGroup_InTrueMarkCodes_MappingType_ShouldBeStringGenericEnumMapper()
		{
			var configuration = Fluently.Configure()
				.Database(SQLiteConfiguration.Standard.InMemory())
				.Mappings(m =>
				{
					m.FluentMappings.Add<TrueMarkIdentificationCodeMap>();
					m.FluentMappings.Add<StagingTrueMarkCodeMap>();
				})
				.BuildConfiguration();

			var codeMapping = configuration.GetClassMapping(typeof(TrueMarkIdentificationCode));
			var property = codeMapping.GetProperty(nameof(TrueMarkIdentificationCode.ProductGroup));

			Assert.NotNull(property);
			Assert.Contains("GenericEnumMapper", property.Type.GetType().Name);

			var stagingMapping = configuration.GetClassMapping(typeof(StagingTrueMarkCode));
			var stagingProperty = stagingMapping.GetProperty(nameof(StagingTrueMarkCode.ProductGroup));

			Assert.NotNull(stagingProperty);
			Assert.Contains("GenericEnumMapper", stagingProperty.Type.GetType().Name);
		}

		[Fact]
		public void ProductGroup_InTrueMarkApiDocuments_MappingType_ShouldBeStringGenericEnumMapper()
		{
			var configuration = Fluently.Configure()
				.Database(SQLiteConfiguration.Standard.InMemory())
				.Mappings(m =>
				{
					m.FluentMappings.Add<Vodovoz.Core.Data.NHibernate.Mapping.Orders.TrueMarkDocumentMap>();
				})
				.BuildConfiguration();

			var docMapping = configuration.GetClassMapping(typeof(Vodovoz.Core.Domain.Orders.TrueMarkDocument));
			var property = docMapping.GetProperty(nameof(Vodovoz.Core.Domain.Orders.TrueMarkDocument.ProductGroup));

			Assert.NotNull(property);
			Assert.Contains("GenericEnumMapper", property.Type.GetType().Name);
		}

		[Fact]
		public void CounterpartyEntity_UpdateRegisteredTrueMarkProductGroups_DiffBehavior_AddsAndRemovesCorrectly()
		{
			var counterparty = new CounterpartyEntity();

			// 1. Initial set: Water
			counterparty.UpdateRegisteredTrueMarkProductGroups(new[] { TrueMarkProductGroup.water });
			Assert.Single(counterparty.RegisteredTrueMarkProductGroups);
			var waterItem = counterparty.RegisteredTrueMarkProductGroups[0];
			Assert.Equal(TrueMarkProductGroup.water, waterItem.ProductGroup);
			Assert.Same(counterparty, waterItem.Counterparty);

			// 2. Add PetFood: existing Water instance should be preserved (Assert.Same)
			counterparty.UpdateRegisteredTrueMarkProductGroups(new[] { TrueMarkProductGroup.water, TrueMarkProductGroup.petfood });
			Assert.Equal(2, counterparty.RegisteredTrueMarkProductGroups.Count);
			Assert.Same(waterItem, counterparty.RegisteredTrueMarkProductGroups.First(x => x.ProductGroup == TrueMarkProductGroup.water));
			var petFoodItem = counterparty.RegisteredTrueMarkProductGroups.First(x => x.ProductGroup == TrueMarkProductGroup.petfood);
			Assert.Same(counterparty, petFoodItem.Counterparty);

			// 3. Remove Water, keep PetFood: PetFood instance should be preserved (Assert.Same)
			counterparty.UpdateRegisteredTrueMarkProductGroups(new[] { TrueMarkProductGroup.petfood });
			Assert.Single(counterparty.RegisteredTrueMarkProductGroups);
			Assert.Same(petFoodItem, counterparty.RegisteredTrueMarkProductGroups[0]);

			// 4. Pass duplicates [Water, Water]: should result in single item
			counterparty.UpdateRegisteredTrueMarkProductGroups(new[] { TrueMarkProductGroup.water, TrueMarkProductGroup.water });
			Assert.Single(counterparty.RegisteredTrueMarkProductGroups);
			Assert.Equal(TrueMarkProductGroup.water, counterparty.RegisteredTrueMarkProductGroups[0].ProductGroup);

			// 5. Pass null or empty: should clear collection without exceptions
			counterparty.UpdateRegisteredTrueMarkProductGroups(null);
			Assert.Empty(counterparty.RegisteredTrueMarkProductGroups);

			// 6. Test AddRegisteredTrueMarkProductGroup / RemoveRegisteredTrueMarkProductGroup
			counterparty.AddRegisteredTrueMarkProductGroup(TrueMarkProductGroup.petfood);
			Assert.Single(counterparty.RegisteredTrueMarkProductGroups);
			counterparty.AddRegisteredTrueMarkProductGroup(TrueMarkProductGroup.petfood); // duplicate
			Assert.Single(counterparty.RegisteredTrueMarkProductGroups);
			counterparty.RemoveRegisteredTrueMarkProductGroup(TrueMarkProductGroup.petfood);
			Assert.Empty(counterparty.RegisteredTrueMarkProductGroups);
		}

		[Theory]
		[InlineData(RegistrationInChestnyZnakStatus.Unknown, "Water", TrueMarkProductGroup.water, false)]
		[InlineData(RegistrationInChestnyZnakStatus.InProcess, "Water", TrueMarkProductGroup.water, false)]
		[InlineData(RegistrationInChestnyZnakStatus.Blocked, "Water", TrueMarkProductGroup.water, false)]
		[InlineData(RegistrationInChestnyZnakStatus.Registered, "", TrueMarkProductGroup.water, false)]
		[InlineData(RegistrationInChestnyZnakStatus.Registered, "Water", TrueMarkProductGroup.water, true)]
		[InlineData(RegistrationInChestnyZnakStatus.Registered, "Water", TrueMarkProductGroup.petfood, false)]
		[InlineData(RegistrationInChestnyZnakStatus.Registered, "PetFood", TrueMarkProductGroup.petfood, true)]
		[InlineData(RegistrationInChestnyZnakStatus.Registered, "Water,PetFood", TrueMarkProductGroup.water, true)]
		[InlineData(RegistrationInChestnyZnakStatus.Registered, "Water,PetFood", TrueMarkProductGroup.petfood, true)]
		public void IsRegisteredInTrueMarkForProductGroup_ChecksCorrectly(
			RegistrationInChestnyZnakStatus status,
			string registeredGroupsCsv,
			TrueMarkProductGroup targetGroup,
			bool expected)
		{
			var counterparty = new CounterpartyEntity
			{
				RegistrationInChestnyZnakStatus = status
			};

			var groups = registeredGroupsCsv.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
				.Select(x => Enum.Parse<TrueMarkProductGroup>(x.Trim(), true));
			counterparty.UpdateRegisteredTrueMarkProductGroups(groups);

			var actual = counterparty.IsRegisteredInTrueMarkForProductGroup(targetGroup);

			Assert.Equal(expected, actual);
		}
	}
}
