using Edo.Admin;
using Edo.Documents.Services;
using Edo.Common;
using Edo.Common.Services;
using Edo.Problems;
using EdoNotifications.Contracts;
using Notifications.Infrastructure;
using Edo.Problems.Custom;
using Edo.Problems.Exception;
using Edo.Problems.Validation;
using Edo.Receipt.Dispatcher;
using MassTransit;
using Microsoft.Extensions.Logging;
using NSubstitute;
using QS.DomainModel.UoW;
using QS.Extensions.Observable.Collections.List;
using Receipt.Dispatcher.Tests.Fixtures;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using TrueMark.Codes.Pool;
using TrueMark.Contracts;
using TrueMark.Contracts.Responses;
using TrueMarkApi.Client;
using Vodovoz.Core.Data.Repositories;
using Vodovoz.Core.Data.Repositories.Goods;
using Vodovoz.Core.Domain.Cash;
using Vodovoz.Core.Domain.Clients;
using Vodovoz.Core.Domain.Documents;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.Goods;
using Vodovoz.Core.Domain.Edo.Upd;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Core.Domain.Organizations;
using Vodovoz.Core.Domain.Repositories;
using Vodovoz.Core.Domain.TrueMark;
using Vodovoz.Core.Domain.TrueMark.TrueMarkProductCodes;
using Vodovoz.Settings.Edo;
using Vodovoz.Settings.Organizations;
using Xunit;

namespace Receipt.Dispatcher.Tests
{
	public class CreateMarkedFiscalDocumentsTests
	{
		private readonly ITrueMarkCodesPoolCodeProvider _codesPoolProvider = Substitute.For<ITrueMarkCodesPoolCodeProvider>();
		private readonly GenericRepositoryFixture<TrueMarkGroupCode> _groupCodeRepository;
		private readonly ITrueMarkCodeRepository _trueMarkCodeRepository = Substitute.For<ITrueMarkCodeRepository>();
		private readonly ITrueMarkCodeHierarchyService _trueMarkCodeHierarchyService = Substitute.For<ITrueMarkCodeHierarchyService>();
		private readonly ForOwnNeedsReceiptEdoTaskHandler _forOwnNeedsReceiptEdoTaskHandler;
		private ReceiptTrueMarkCodesPool _trueMarkCodesPool;
		private ResaleReceiptEdoTaskHandler _resaleReceiptEdoTaskHandler;
		private IUnitOfWork _unitOfWork;

		public CreateMarkedFiscalDocumentsTests()
		{
			_groupCodeRepository = new GenericRepositoryFixture<TrueMarkGroupCode>();
			_forOwnNeedsReceiptEdoTaskHandler = CreateForOwnNeedsReceiptEdoTaskHandlerFixture(_groupCodeRepository);
		}

		[Fact]
		public async Task CreateMarkedFiscalDocuments_Should_Create_Equal_Count_Of_FiscalInventPositions_As_OrderItems_Count_And_Have_Correct_Price_For_TrueMarkAccountableItems()
		{
			// Arrange

			var receiptEdoTask = CreateTestReceiptEdoTaskForTest(
				// Nomenclatures
				new (IEnumerable<int> gtinIds, IEnumerable<int> groupGtinIds, bool isAccountableInTrueMark)[]
				{
					(new [] { 1, 2 }, new [] { 1, 2 }, true),
					(new [] { 3, 4 }, new [] { 3, 4 }, true),
					(Array.Empty<int>(), Array.Empty<int>(), false)
				},
				// OrderItems
				new (int nomenclatureId, decimal count, decimal price, decimal discount)[]
				{
					(1, 7m, 20m, 5m),
					(1, 7m, 20m, 5m),
					(3, 1m, 20m, 5m)
				},
				// Identification Codes
				new (bool isInValid, int gtinId)[]
				{
					(false, 1),
					(false, 1),
					(false, 1),
					(false, 1),
					(false, 1),
					(false, 1),
					(false, 2),
					(false, 2),
					(false, 2),
					(false, 2),
					(false, 2),
					(false, 2),
				},
				// Group Codes
				new (int? parentGroupCodeId, int groupGtinId, bool isInValid, IEnumerable<int> childIdentificationCodeIds)[]
				{
					(null, 1, false, new []{1, 2, 3, 4, 5, 6}),
					(null, 2, false, new []{7, 8, 9, 10, 11, 12})
				},
				// CarLoad Document Items for IdentificationCodes
				new[]
				{
					1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12
				});

			var mainFiscalDocument = new EdoFiscalDocument { Index = 0 };
			receiptEdoTask.FiscalDocuments.Add(mainFiscalDocument);

			// Act

			await _forOwnNeedsReceiptEdoTaskHandler.UpdateMarkedFiscalDocuments(receiptEdoTask, mainFiscalDocument, Array.Empty<int>(), default);

			// Assert

			Assert.Equal(receiptEdoTask.FiscalDocuments.Sum(x => x.InventPositions.Sum(x => x.Quantity)),
				receiptEdoTask.FormalEdoRequest.Order.OrderItems.Where(x => x.Nomenclature.IsAccountableInTrueMark).Sum(x => x.Count));

			Assert.Equal(
				receiptEdoTask.FiscalDocuments.Sum(x => x.InventPositions.Sum(x => x.Price * x.Quantity - x.DiscountSum)),
				receiptEdoTask.FormalEdoRequest.Order.OrderItems
					.Where(x =>
						x.Nomenclature.IsAccountableInTrueMark
						&& x.Count > 0)
					.Sum(x => x.Sum));
		}

		// Групповые коды должны распределиться на несколько строк заказа с одной номенклатурой, но разными по стоимости и количеству
		// суммарное количество кодов, входящих в состав групповых равно сумме количества строк заказа
		// количество строк заказа меньше количества групп кодов
		// итоговая стоимость в чеке должна быть как в исходном заказе
		[Fact]
		public async Task CreateMarkedFiscalDocuments_ShoudDistributeGroupCodes_WhenSameItemsOfOneNomenclatureButDifferentPricesExists_AndGroupCodesCountMoreThanOrderItemsCount()
		{
			// Arrange

			var receiptEdoTask = CreateTestReceiptEdoTaskForTest(
				// Nomenclatures
				new (IEnumerable<int> gtinIds, IEnumerable<int> groupGtinIds, bool isAccountableInTrueMark)[]
				{
					(new [] { 1, 2 }, new [] { 1, 2 }, true),
					(Array.Empty<int>(), Array.Empty<int>(), false)
				},
				// OrderItems
				new (int nomenclatureId, decimal count, decimal price, decimal discount)[]
				{
					(1, 4m, 100m, 10m),
					(1, 4m, 140m, 15m),
					(1, 2m, 125m, 5m)
				},
				// Identification Codes
				new (bool isInValid, int gtinId)[]
				{
					(false, 1),
					(false, 1),
					(false, 1),
					(false, 1),
					(false, 1),
					(false, 1),
					(false, 1),
					(false, 1),
					(false, 1),
					(false, 1),
				},
				// Group Codes
				new (int? parentGroupCodeId, int groupGtinId, bool isInValid, IEnumerable<int> childIdentificationCodeIds)[]
				{
					(null, 1, false, new []{ 1, 2, 3 }),
					(null, 1, false, new []{ 4, 5, 6 }),
					(null, 1, false, new []{ 7, 8, 9 })
				},
				// Edo Task Item Identification Codes
				new[]
				{
					1, 2, 3, 4, 5, 6, 7, 8, 9, 10
				});

			var mainFiscalDocument = new EdoFiscalDocument { Index = 0 };
			receiptEdoTask.FiscalDocuments.Add(mainFiscalDocument);

			// Act

			await _forOwnNeedsReceiptEdoTaskHandler.UpdateMarkedFiscalDocuments(receiptEdoTask, mainFiscalDocument, Array.Empty<int>(), default);

			// Assert
			//Ожидаем 4 строки чека: 3 с групповыми кодами, 1 с индивидуальным
			Assert.Equal(4, receiptEdoTask.FiscalDocuments.SelectMany(x => x.InventPositions).Count());

			Assert.Equal(receiptEdoTask.FiscalDocuments.Sum(x => x.InventPositions.Sum(x => x.Quantity)),
				receiptEdoTask.FormalEdoRequest.Order.OrderItems.Where(x => x.Nomenclature.IsAccountableInTrueMark).Sum(x => x.Count));

			Assert.Equal(
				receiptEdoTask.FiscalDocuments.Sum(x => x.InventPositions.Sum(x => x.Price * x.Quantity - x.DiscountSum)),
				receiptEdoTask.FormalEdoRequest.Order.OrderItems
					.Where(x =>
						x.Nomenclature.IsAccountableInTrueMark
						&& x.Count > 0)
					.Sum(x => x.Sum));
		}

		// Проверка, что если не получается распределить группы - все возьмется из пула
		[Fact]
		public async Task CreateMarkedFiscalDocuments_Should_Create_Equal_Count_Of_FiscalInventPositions_As_OrderItems_Count_And_Have_Correct_Price_For_TrueMarkAccountableItems_And_Use_Scanned_Codes_Of_Group_Without_Enough_Goods()
		{
			// Arrange

			var receiptEdoTask = CreateTestReceiptEdoTaskForTest(
				// Nomenclatures
				new (IEnumerable<int> gtinIds, IEnumerable<int> groupGtinIds, bool isAccountableInTrueMark)[]
				{
					(new [] { 1, 2 }, new [] { 1, 2 }, true),
					(new [] { 3, 4 }, new [] { 3, 4 }, true),
					(Array.Empty<int>(), Array.Empty<int>(), false)
				},
				// OrderItems
				new[]
				{
					(1, 5m, 2m, 1m),
					(1, 5m, 2m, 1m),
					(3, 1m, 2m, 1m)
				},
				// Identification Codes
				new (bool isInValid, int gtinId)[]
				{
					(false, 1),
					(false, 1),
					(false, 1),
					(false, 1),
					(false, 1),
					(false, 1),
					(false, 2),
					(false, 2),
					(false, 2),
					(false, 2),
					(false, 2),
					(false, 2),
				},
				// Group Codes
				new (int? parentGroupCodeId, int groupGtinId, bool isInValid, IEnumerable<int> childIdentificationCodeIds)[]
				{
					(null, 1, false, new []{ 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12 }),
				},
				// CarLoad Document Items for IdentificationCodes
				new[]
				{
					1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12
				});

			var mainFiscalDocument = new EdoFiscalDocument { Index = 0 };
			receiptEdoTask.FiscalDocuments.Add(mainFiscalDocument);

			// Act

			await _forOwnNeedsReceiptEdoTaskHandler.UpdateMarkedFiscalDocuments(receiptEdoTask, mainFiscalDocument, Array.Empty<int>(), default);

			// Assert

			Assert.Equal(receiptEdoTask.FiscalDocuments.Sum(x => x.InventPositions.Sum(x => x.Quantity)),
				receiptEdoTask.FormalEdoRequest.Order.OrderItems.Where(x => x.Nomenclature.IsAccountableInTrueMark).Sum(x => x.Count));

			Assert.Equal(
				receiptEdoTask.FiscalDocuments.Sum(x => x.InventPositions.Sum(x => x.Price * x.Quantity - x.DiscountSum)),
				receiptEdoTask.FormalEdoRequest.Order.OrderItems
					.Where(x =>
						x.Nomenclature.IsAccountableInTrueMark
						&& x.Count > 0)
					.Sum(x => x.Sum));

			// товаров на упаковку не хватает: её коды идут поштучно, лишние удаляются из задачи
			var scannedPositions = receiptEdoTask.FiscalDocuments
				.SelectMany(x => x.InventPositions)
				.Where(x => x.EdoTaskItem.ProductCode.SourceCode != null)
				.ToList();
			Assert.Equal(10, scannedPositions.Count);
			Assert.All(scannedPositions, x => Assert.Same(x.EdoTaskItem.ProductCode.SourceCode, x.EdoTaskItem.ProductCode.ResultCode));
			Assert.Equal(10, receiptEdoTask.Items.Count(x => x.ProductCode.SourceCode != null));
		}

		// Если чистую стоимость за единицу товара для группового кода нельзя получить без остатка (до копеек),
		// групповой код не должен использоваться: товары становятся отдельными строками чека,
		// а входящие в групповой код штучные коды возвращаются в пул
		[Fact]
		public async Task CreateMarkedFiscalDocuments_ShouldNotGroupAndReturnGroupCodeToPool_WhenNetSumPerItemHasRemainder()
		{
			// Arrange

			var receiptEdoTask = CreateTestReceiptEdoTaskForTest(
				// Nomenclatures
				new (IEnumerable<int> gtinIds, IEnumerable<int> groupGtinIds, bool isAccountableInTrueMark)[]
				{
					(new [] { 1, 2 }, new [] { 1, 2 }, true),
					(Array.Empty<int>(), Array.Empty<int>(), false)
				},
				// OrderItems: 11 шт по 30 руб без скидки + 1 шт по 30 руб со скидкой 29 руб.
				// Чистая сумма 11*30 + (30-29) = 331 руб не делится на 12 без остатка (331/12 = 27,58(3))
				new (int nomenclatureId, decimal count, decimal price, decimal discount)[]
				{
					(1, 11m, 30m, 0m),
					(1, 1m, 30m, 29m)
				},
				// Identification Codes: 1-12 входят в групповой код, 13-24 — штучные для индивидуальной обработки
				new (bool isInValid, int gtinId)[]
				{
					(false, 1), (false, 1), (false, 1), (false, 1), (false, 1), (false, 1),
					(false, 1), (false, 1), (false, 1), (false, 1), (false, 1), (false, 1),
					(false, 1), (false, 1), (false, 1), (false, 1), (false, 1), (false, 1),
					(false, 1), (false, 1), (false, 1), (false, 1), (false, 1), (false, 1),
				},
				// Group Codes
				new (int? parentGroupCodeId, int groupGtinId, bool isInValid, IEnumerable<int> childIdentificationCodeIds)[]
				{
					(null, 1, false, new []{ 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12 }),
				},
				// Edo Task Item Identification Codes
				new[]
				{
					1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12,
					13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24
				});

			var mainFiscalDocument = new EdoFiscalDocument { Index = 0 };
			receiptEdoTask.FiscalDocuments.Add(mainFiscalDocument);

			// Act

			var scannedItems = receiptEdoTask.Items.ToArray();
			await _forOwnNeedsReceiptEdoTaskHandler.UpdateMarkedFiscalDocuments(receiptEdoTask, mainFiscalDocument, Array.Empty<int>(), default);

			// Assert

			var inventPositions = receiptEdoTask.FiscalDocuments.SelectMany(x => x.InventPositions).ToList();

			// групповой код не должен использоваться ни в одной строке чека
			Assert.All(inventPositions, x => Assert.Null(x.GroupCode));

			// все 12 единиц товара стали отдельными строками чека с индивидуальными кодами
			Assert.Equal(12, inventPositions.Count);
			Assert.All(inventPositions, x => Assert.Equal(1m, x.Quantity));
			Assert.All(inventPositions, x => Assert.NotNull(x.EdoTaskItem));

			// итоговое количество и стоимость соответствуют исходному заказу
			Assert.Equal(
				receiptEdoTask.FormalEdoRequest.Order.OrderItems.Where(x => x.Nomenclature.IsAccountableInTrueMark).Sum(x => x.Count),
				inventPositions.Sum(x => x.Quantity));

			Assert.Equal(
				receiptEdoTask.FormalEdoRequest.Order.OrderItems
					.Where(x => x.Nomenclature.IsAccountableInTrueMark && x.Count > 0)
					.Sum(x => x.Sum),
				inventPositions.Sum(x => x.Price * x.Quantity - x.DiscountSum));

			// лишние отсканированные коды удалены из задачи и возвращены в пул
			Assert.Equal(12, receiptEdoTask.Items.Count);
			AssertOnlyUnusedItemsDeleted(receiptEdoTask, scannedItems);
			AssertDeletedScansReturnedToPool(receiptEdoTask, scannedItems);

			// дерево упаковки не разбирается: родители расформировываются у итоговых кодов чека
			await _trueMarkCodeHierarchyService.DidNotReceiveWithAnyArgs().DisaggregateRelatedCodesAsync(default, default, default);
		}

		// Проверка расформирования группы, один групповой код в одной строке заказа: количества в строке заказа
		// хватает ровно на один групповой код, но сумма скидки такова, что чистую стоимость за единицу
		// нельзя получить без остатка (до копеек). Групповой код не применяется — товары становятся
		// отдельными строками чека, а входящие в него штучные коды возвращаются в пул
		[Fact]
		public async Task CreateMarkedFiscalDocuments_ShouldNotApplyGroupCodeToSingleOrderItem_WhenDiscountMakesNetSumPerItemHaveRemainder()
		{
			// Arrange

			var receiptEdoTask = CreateTestReceiptEdoTaskForTest(
				// Nomenclatures
				new (IEnumerable<int> gtinIds, IEnumerable<int> groupGtinIds, bool isAccountableInTrueMark)[]
				{
					(new [] { 1, 2 }, new [] { 1, 2 }, true),
					(Array.Empty<int>(), Array.Empty<int>(), false)
				},
				// OrderItems: 3 шт по 10 руб со скидкой 1 руб на строку.
				// Скидка распределяется по единицам как [0,3; 0,3; 0,4].
				// Чистая сумма 3*10 - 1 = 29 руб не делится на 3 без остатка (29/3 = 9,66(6))
				new (int nomenclatureId, decimal count, decimal price, decimal discount)[]
				{
					(1, 3m, 10m, 1m)
				},
				// Identification Codes: 1-3 входят в групповой код, 4-6 — штучные для индивидуальной обработки
				new (bool isInValid, int gtinId)[]
				{
					(false, 1), (false, 1), (false, 1),
					(false, 1), (false, 1), (false, 1),
				},
				// Group Codes
				new (int? parentGroupCodeId, int groupGtinId, bool isInValid, IEnumerable<int> childIdentificationCodeIds)[]
				{
					(null, 1, false, new []{ 1, 2, 3 }),
				},
				// Edo Task Item Identification Codes
				new[]
				{
					1, 2, 3, 4, 5, 6
				});

			var mainFiscalDocument = new EdoFiscalDocument { Index = 0 };
			receiptEdoTask.FiscalDocuments.Add(mainFiscalDocument);

			// Act

			var scannedItems = receiptEdoTask.Items.ToArray();
			await _forOwnNeedsReceiptEdoTaskHandler.UpdateMarkedFiscalDocuments(receiptEdoTask, mainFiscalDocument, Array.Empty<int>(), default);

			// Assert

			var inventPositions = receiptEdoTask.FiscalDocuments.SelectMany(x => x.InventPositions).ToList();

			// групповой код не применён ни в одной строке чека
			Assert.All(inventPositions, x => Assert.Null(x.GroupCode));

			// все 3 единицы товара стали отдельными строками чека с индивидуальными кодами
			Assert.Equal(3, inventPositions.Count);
			Assert.All(inventPositions, x => Assert.Equal(1m, x.Quantity));
			Assert.All(inventPositions, x => Assert.NotNull(x.EdoTaskItem));

			// итоговое количество и стоимость соответствуют исходному заказу
			Assert.Equal(
				receiptEdoTask.FormalEdoRequest.Order.OrderItems.Where(x => x.Nomenclature.IsAccountableInTrueMark).Sum(x => x.Count),
				inventPositions.Sum(x => x.Quantity));

			Assert.Equal(
				receiptEdoTask.FormalEdoRequest.Order.OrderItems
					.Where(x => x.Nomenclature.IsAccountableInTrueMark && x.Count > 0)
					.Sum(x => x.Sum),
				inventPositions.Sum(x => x.Price * x.Quantity - x.DiscountSum));

			// лишние отсканированные коды удалены из задачи и возвращены в пул
			Assert.Equal(3, receiptEdoTask.Items.Count);
			AssertOnlyUnusedItemsDeleted(receiptEdoTask, scannedItems);
			AssertDeletedScansReturnedToPool(receiptEdoTask, scannedItems);
		}

		// Проверка расформирования группы, два групповых кода в одной строке заказа: количества хватает на два
		// групповых кода, но по сумме скидки без остатка можно применить только один. Один групповой
		// код применяется (объединённая строка чека на 3 единицы), второй отклоняется — его товары
		// становятся отдельными строками, а входящие в него штучные коды возвращаются в пул
		[Fact]
		public async Task CreateMarkedFiscalDocuments_ShouldApplyOnlyOneOfTwoGroupCodesToSingleOrderItem_WhenSecondGroupNetSumPerItemHasRemainder()
		{
			// Arrange

			var receiptEdoTask = CreateTestReceiptEdoTaskForTest(
				// Nomenclatures
				new (IEnumerable<int> gtinIds, IEnumerable<int> groupGtinIds, bool isAccountableInTrueMark)[]
				{
					(new [] { 1, 2 }, new [] { 1, 2 }, true),
					(Array.Empty<int>(), Array.Empty<int>(), false)
				},
				// OrderItems: 6 шт по 10 руб со скидкой 1 руб на строку.
				// Скидка распределяется по единицам как [0,2; 0,2; 0,2; 0,2; 0,2; 0,0].
				// Первый групповой код (первые 3 единицы): чистая сумма 30 - 0,6 = 29,4 делится на 3 (9,8) — применяется.
				// Второй групповой код (оставшиеся 3 единицы): чистая сумма 30 - 0,4 = 29,6 не делится на 3 — отклоняется.
				new (int nomenclatureId, decimal count, decimal price, decimal discount)[]
				{
					(1, 6m, 10m, 1m)
				},
				// Identification Codes: 1-3 и 4-6 входят в два групповых кода, 7-9 — штучные
				new (bool isInValid, int gtinId)[]
				{
					(false, 1), (false, 1), (false, 1),
					(false, 1), (false, 1), (false, 1),
					(false, 1), (false, 1), (false, 1),
				},
				// Group Codes
				new (int? parentGroupCodeId, int groupGtinId, bool isInValid, IEnumerable<int> childIdentificationCodeIds)[]
				{
					(null, 1, false, new []{ 1, 2, 3 }),
					(null, 1, false, new []{ 4, 5, 6 }),
				},
				// Edo Task Item Identification Codes
				new[]
				{
					1, 2, 3, 4, 5, 6, 7, 8, 9
				});

			var mainFiscalDocument = new EdoFiscalDocument { Index = 0 };
			receiptEdoTask.FiscalDocuments.Add(mainFiscalDocument);

			// Act

			var scannedItems = receiptEdoTask.Items.ToArray();
			await _forOwnNeedsReceiptEdoTaskHandler.UpdateMarkedFiscalDocuments(receiptEdoTask, mainFiscalDocument, Array.Empty<int>(), default);

			// Assert

			var inventPositions = receiptEdoTask.FiscalDocuments.SelectMany(x => x.InventPositions).ToList();

			// ровно один групповой код применён — одной объединённой строкой на 3 единицы
			var groupPositions = inventPositions.Where(x => x.GroupCode != null).ToList();
			Assert.Single(groupPositions);
			Assert.Equal(3m, groupPositions[0].Quantity);

			// оставшиеся 3 единицы (из отклонённого группового кода) стали отдельными строками чека
			var individualPositions = inventPositions.Where(x => x.GroupCode == null).ToList();
			Assert.Equal(3, individualPositions.Count);
			Assert.All(individualPositions, x => Assert.Equal(1m, x.Quantity));
			Assert.All(individualPositions, x => Assert.NotNull(x.EdoTaskItem));

			// итоговое количество и стоимость соответствуют исходному заказу
			Assert.Equal(
				receiptEdoTask.FormalEdoRequest.Order.OrderItems.Where(x => x.Nomenclature.IsAccountableInTrueMark).Sum(x => x.Count),
				inventPositions.Sum(x => x.Quantity));

			Assert.Equal(
				receiptEdoTask.FormalEdoRequest.Order.OrderItems
					.Where(x => x.Nomenclature.IsAccountableInTrueMark && x.Count > 0)
					.Sum(x => x.Sum),
				inventPositions.Sum(x => x.Price * x.Quantity - x.DiscountSum));

			// лишние отсканированные коды удалены из задачи и возвращены в пул
			Assert.Equal(6, receiptEdoTask.Items.Count);
			AssertOnlyUnusedItemsDeleted(receiptEdoTask, scannedItems);
			AssertDeletedScansReturnedToPool(receiptEdoTask, scannedItems);
		}

		[Theory]
		[InlineData(false)]
		[InlineData(true)]
		public async Task OwnNeedsReceiptDistributionDeletesUnusedScans(bool grouped)
		{
			var task = CreateTaskWithUnusedScans(grouped);
			var scannedItems = task.Items.ToArray();
			var document = new EdoFiscalDocument { Index = 0 };
			task.FiscalDocuments.Add(document);

			await _forOwnNeedsReceiptEdoTaskHandler.UpdateMarkedFiscalDocuments(task, document, Array.Empty<int>(), default);

			Assert.Empty(task.Items);
			Assert.Empty(document.InventPositions);
			AssertOnlyUnusedItemsDeleted(task, scannedItems);
			// товар в заказе бесплатный: бутылки переданы клиенту, их коды в пул не возвращаются
			await _trueMarkCodesPool.DidNotReceive().PutCodeAsync(Arg.Any<int>(), Arg.Any<CancellationToken>());
		}

		// Код, ранее назначенный из пула, после трансфера остаётся прежним: новый код снова потребовал бы трансфера
		[Fact]
		public async Task OwnNeedsReceiptKeepsAssignedPoolCodeOfUnscannedItem()
		{
			var receiptEdoTask = CreateTestReceiptEdoTaskForTest(
				new (IEnumerable<int>, IEnumerable<int>, bool)[] { (new[] { 1, 2 }, new[] { 1, 2 }, true) },
				new[] { (1, 1m, 100m, 0m) },
				Array.Empty<(bool, int)>(),
				Array.Empty<(int?, int, bool, IEnumerable<int>)>(),
				Array.Empty<int>());
			var assignedCode = CreateTrueMarkIdentificationCode(50, CreateNewGtinCode(1), false);
			var autoItem = new EdoTaskItem
			{
				Id = 1,
				CustomerEdoTask = receiptEdoTask,
				ProductCode = new AutoTrueMarkProductCode
				{
					Id = 1,
					Problem = ProductCodeProblem.Unscanned,
					SourceCodeStatus = SourceProductCodeStatus.Changed,
					ResultCode = assignedCode
				}
			};
			receiptEdoTask.Items.Add(autoItem);
			UsePoolCodes();
			var mainFiscalDocument = new EdoFiscalDocument { Index = 0 };
			receiptEdoTask.FiscalDocuments.Add(mainFiscalDocument);

			await _forOwnNeedsReceiptEdoTaskHandler.UpdateMarkedFiscalDocuments(receiptEdoTask, mainFiscalDocument, Array.Empty<int>(), default);

			var position = Assert.Single(mainFiscalDocument.InventPositions);
			Assert.Same(autoItem, position.EdoTaskItem);
			Assert.Same(autoItem, Assert.Single(receiptEdoTask.Items));
			Assert.Same(assignedCode, autoItem.ProductCode.ResultCode);
			Assert.Empty(_codesPoolProvider.ReceivedCalls());
		}

		// Отсканированный код, GTIN которого нет в заказе, удаляется из задачи и возвращается в пул, подходящий код остаётся
		[Fact]
		public async Task OwnNeedsReceiptDeletesScannedCodeNotMatchingAnyOrderItem()
		{
			var receiptEdoTask = CreateTestReceiptEdoTaskForTest(
				new (IEnumerable<int>, IEnumerable<int>, bool)[] { (new[] { 1, 2 }, new[] { 1, 2 }, true) },
				new[] { (1, 1m, 100m, 0m) },
				new[] { (false, 3), (false, 1) },
				Array.Empty<(int?, int, bool, IEnumerable<int>)>(),
				new[] { 1, 2 });
			var scannedItems = receiptEdoTask.Items.ToArray();
			var matchingItem = scannedItems[1];
			UsePoolCodes();
			var mainFiscalDocument = new EdoFiscalDocument { Index = 0 };
			receiptEdoTask.FiscalDocuments.Add(mainFiscalDocument);

			await _forOwnNeedsReceiptEdoTaskHandler.UpdateMarkedFiscalDocuments(receiptEdoTask, mainFiscalDocument, Array.Empty<int>(), default);

			Assert.Same(matchingItem, Assert.Single(receiptEdoTask.Items));
			Assert.Same(matchingItem, Assert.Single(mainFiscalDocument.InventPositions).EdoTaskItem);
			Assert.Same(matchingItem.ProductCode.SourceCode, matchingItem.ProductCode.ResultCode);
			AssertOnlyUnusedItemsDeleted(receiptEdoTask, scannedItems);
			AssertDeletedScansReturnedToPool(receiptEdoTask, scannedItems);
			Assert.Empty(_codesPoolProvider.ReceivedCalls());
		}

		// Сканы бесплатных товаров удаляются из задачи без возврата в пул. Возвращаются скан сверх их количества и скан товара не из заказа
		[Theory]
		[InlineData(0, 0)]
		[InlineData(100, 200)]
		public async Task OwnNeedsReceiptDoesNotReturnFreeGoodsCodesToPool(int freeItemPrice, int freeItemDiscount)
		{
			var receiptEdoTask = CreateTestReceiptEdoTaskForTest(
				new (IEnumerable<int>, IEnumerable<int>, bool)[]
				{
					(new[] { 1, 2 }, new[] { 1, 2 }, true),
					(new[] { 3, 4 }, new[] { 3, 4 }, true)
				},
				new (int, decimal, decimal, decimal)[] { (1, 1m, 100m, 0m), (2, 2m, freeItemPrice, freeItemDiscount) },
				new[] { (false, 1), (false, 3), (false, 3), (false, 3), (false, 5) },
				Array.Empty<(int?, int, bool, IEnumerable<int>)>(),
				new[] { 1, 2, 3, 4, 5 });
			var scannedItems = receiptEdoTask.Items.ToArray();
			var mainFiscalDocument = new EdoFiscalDocument { Index = 0 };
			receiptEdoTask.FiscalDocuments.Add(mainFiscalDocument);

			await _forOwnNeedsReceiptEdoTaskHandler.UpdateMarkedFiscalDocuments(receiptEdoTask, mainFiscalDocument, Array.Empty<int>(), default);

			Assert.Same(scannedItems[0], Assert.Single(mainFiscalDocument.InventPositions).EdoTaskItem);
			Assert.Same(scannedItems[0], Assert.Single(receiptEdoTask.Items));
			AssertOnlyUnusedItemsDeleted(receiptEdoTask, scannedItems);
			await _trueMarkCodesPool.Received(2).PutCodeAsync(Arg.Any<int>(), Arg.Any<CancellationToken>());
			Assert.Equal(
				scannedItems.Skip(3),
				scannedItems.Where(x => x.ProductCode.SourceCodeStatus == SourceProductCodeStatus.SavedToPool));
		}

		// Удалённый из задачи код не возвращается в пул, если он непригоден, уже был в пуле или занят
		[Theory]
		[InlineData("defect")]
		[InlineData("invalid")]
		[InlineData("savedToPool")]
		[InlineData("changed")]
		[InlineData("usedInOtherProductCode")]
		[InlineData("usedInSameReceipt")]
		public async Task OwnNeedsReceiptDoesNotReturnUnavailableCodeToPool(string reason)
		{
			var receiptEdoTask = CreateTestReceiptEdoTaskForTest(
				new (IEnumerable<int>, IEnumerable<int>, bool)[] { (new[] { 1, 2 }, new[] { 1, 2 }, true) },
				new[] { (1, 1m, 100m, 0m) },
				new[] { (false, 1), (false, 3) },
				Array.Empty<(int?, int, bool, IEnumerable<int>)>(),
				new[] { 1, 2 });
			var scannedItems = receiptEdoTask.Items.ToArray();
			var matchingItem = scannedItems[0];
			var unusedProductCode = scannedItems[1].ProductCode;
			switch(reason)
			{
				case "defect":
					unusedProductCode.Problem = ProductCodeProblem.Defect;
					break;
				case "invalid":
					unusedProductCode.SourceCode.IsInvalid = true;
					break;
				case "savedToPool":
					unusedProductCode.SourceCodeStatus = SourceProductCodeStatus.SavedToPool;
					break;
				case "changed":
					unusedProductCode.SourceCodeStatus = SourceProductCodeStatus.Changed;
					unusedProductCode.ResultCode = CreateTrueMarkIdentificationCode(50, CreateNewGtinCode(3), false);
					break;
				case "usedInOtherProductCode":
					_trueMarkCodeRepository
						.GetResultCodeUsagesAsync(Arg.Any<IEnumerable<int>>(), Arg.Any<CancellationToken>())
						.Returns(new[] { new TrueMarkResultCodeUsageNode { Code = unusedProductCode.SourceCode, ProductCodeId = 500 } });
					break;
				case "usedInSameReceipt":
					scannedItems[1].ProductCode = new CarLoadDocumentItemTrueMarkProductCode
					{
						Id = 60,
						SourceCode = matchingItem.ProductCode.SourceCode
					};
					break;
				default:
					throw new ArgumentOutOfRangeException(nameof(reason));
			}
			var mainFiscalDocument = new EdoFiscalDocument { Index = 0 };
			receiptEdoTask.FiscalDocuments.Add(mainFiscalDocument);

			await _forOwnNeedsReceiptEdoTaskHandler.UpdateMarkedFiscalDocuments(receiptEdoTask, mainFiscalDocument, Array.Empty<int>(), default);

			Assert.Same(matchingItem, Assert.Single(receiptEdoTask.Items));
			AssertOnlyUnusedItemsDeleted(receiptEdoTask, scannedItems);
			await _trueMarkCodesPool.DidNotReceive().PutCodeAsync(Arg.Any<int>(), Arg.Any<CancellationToken>());
		}

		// Для собственных нужд отсканированные коды не сохраняются: см. OwnNeedsReceiptDistributionDeletesUnusedScans
		[Theory]
		[InlineData(true, false)]
		[InlineData(true, true)]
		public async Task ReceiptDistributionPreservesUnusedScans(bool resale, bool grouped)
		{
			var task = CreateTaskWithUnusedScans(grouped);
			var scannedItems = task.Items.ToArray();
			var unusedPoolItem = new EdoTaskItem
			{
				ProductCode = new AutoTrueMarkProductCode { ResultCode = new TrueMarkIdentificationCode() }
			};
			if(!resale || !grouped)
			{
				task.Items.Add(unusedPoolItem);
			}
			var document = new EdoFiscalDocument { Index = 0 };
			task.FiscalDocuments.Add(document);

			if(resale)
			{
				var method = typeof(ResaleReceiptEdoTaskHandler).GetMethod("UpdateMarkedFiscalDocuments",
					System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
				Func<Task> distribute = () => (Task)method.Invoke(_resaleReceiptEdoTaskHandler,
					new object[] { task, document, CreateStatusProvider(task), CancellationToken.None });
				if(grouped)
				{
					await Assert.ThrowsAsync<Edo.Problems.Exception.EdoExceptions.ResaleMissingCodesException>(distribute);
				}
				else
				{
					await distribute();
				}
			}
			else
			{
				await _forOwnNeedsReceiptEdoTaskHandler.UpdateMarkedFiscalDocuments(task, document, Array.Empty<int>(), default);
			}

			Assert.Equal(scannedItems, task.Items.ToArray());
			Assert.All(scannedItems, item => Assert.NotNull(item.ProductCode.SourceCode));
			Assert.Empty(document.InventPositions);
			await _trueMarkCodesPool.DidNotReceive().PutCodeAsync(Arg.Any<int>(), Arg.Any<CancellationToken>());
			var deletions = _unitOfWork.ReceivedCalls().Where(call => call.GetMethodInfo().Name == "DeleteAsync").ToArray();
			if(resale && grouped)
			{
				Assert.Empty(deletions);
			}
			else
			{
				Assert.Single(deletions);
				Assert.Same(unusedPoolItem, deletions[0].GetArguments()[0]);
			}
		}

		[Theory]
		[InlineData(false, false)]
		[InlineData(false, true)]
		[InlineData(true, false)]
		[InlineData(true, true)]
		public async Task UpdDistributionPreservesUnusedScans(bool freeItem, bool grouped)
		{
			var receiptTask = CreateTaskWithUnusedScans(grouped);
			if(!freeItem)
			{
				receiptTask.FormalEdoRequest.Order.OrderItems.Clear();
			}
			var task = new DocumentEdoTask
			{
				DocumentType = EdoDocumentType.UPD,
				FormalEdoRequest = receiptTask.FormalEdoRequest
			};
			foreach(var item in receiptTask.Items)
			{
				task.Items.Add(item);
			}
			var scans = task.Items.ToArray();
			var pool = Substitute.For<ITrueMarkCodesPool>();
			var codeRepository = Substitute.For<ITrueMarkCodeRepository>();
			codeRepository.GetGroupCode(Arg.Any<int>(), Arg.Any<CancellationToken>())
				.Returns(call => Task.FromResult(_groupCodeRepository.Data.FirstOrDefault(x => x.Id == (int)call[0])));
			var builder = UpdDocumentBuilderFixture.CreateBuilder(_unitOfWork, pool, codeRepository,
				Substitute.For<ITrueMarkCodesPoolCodeProvider>(), Substitute.For<IUpdTransportCodeService>());
			UpdDocumentBuilderFixture.PrepareForUpd(task);

			await builder.BuildForOwnNeedUpdDocumentAsync(task, Array.Empty<int>(), default);

			Assert.Equal(scans, task.Items.ToArray());
			Assert.Empty(task.Upd.InventPositions);
			await pool.DidNotReceive().PutCodeAsync(Arg.Any<int>(), Arg.Any<CancellationToken>());
		}

		[Theory]
		[InlineData(false, true, false, false)]
		[InlineData(false, false, false, false)]
		[InlineData(false, false, true, false)]
		[InlineData(true, false, false, false)]
		[InlineData(false, false, false, true)]
		public async Task UpdPartialGroupUsesExistingItem(bool completeGroup, bool hasCheckCode, bool alreadyReplaced, bool poolEmpty)
		{
			var receipt = CreateTestReceiptEdoTaskForTest(
				new (IEnumerable<int>, IEnumerable<int>, bool)[] { (new[] { 1, 2 }, new[] { 1, 2 }, true) },
				new[] { (1, completeGroup ? 2m : 1m, 100m, 0m) },
				new[] { (false, 1), (false, 1) },
				new (int?, int, bool, IEnumerable<int>)[] { (null, 1, false, new[] { 1, 2 }) },
				completeGroup ? new[] { 1, 2 } : new[] { 1 });
			var task = new DocumentEdoTask { DocumentType = EdoDocumentType.UPD, FormalEdoRequest = receipt.FormalEdoRequest };
			task.FormalEdoRequest.Order.OrderItems.Single().Nomenclature.GroupGtins.Single().CodesCount = 2;
			foreach(var item in receipt.Items)
			{
				item.CustomerEdoTask = task;
				item.ProductCode.SourceCode.CheckCodeValue = hasCheckCode ? "check" : null;
				item.ProductCode.ResultCode = item.ProductCode.SourceCode;
				task.Items.Add(item);
			}
			var originalItems = task.Items.ToArray();
			var source = originalItems[0].ProductCode.SourceCode;
			var replacement = new TrueMarkIdentificationCode { Id = 99, RawCode = "replacement", Gtin = source.Gtin, CheckCodeValue = "check" };
			if(alreadyReplaced)
			{
				originalItems[0].ProductCode.ResultCode = replacement;
			}
			var pool = Substitute.For<ITrueMarkCodesPool>();
			var provider = Substitute.For<ITrueMarkCodesPoolCodeProvider>();
			provider.TakeValidCodesBatchAsync(pool, Arg.Any<IDictionary<string, int>>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
				.Returns(Vodovoz.Core.Domain.Results.Result.Success<IDictionary<string, IList<TrueMarkIdentificationCode>>>(
					new Dictionary<string, IList<TrueMarkIdentificationCode>> { [source.Gtin] = new[] { replacement } }));
			if(poolEmpty)
			{
				provider.TakeValidCodesBatchAsync(pool, Arg.Any<IDictionary<string, int>>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
					.Returns(Task.FromException<Vodovoz.Core.Domain.Results.Result<IDictionary<string, IList<TrueMarkIdentificationCode>>>>(
						new EdoCodePoolMissingCodeException()));
			}
			var repository = Substitute.For<ITrueMarkCodeRepository>();
			repository.GetGroupCode(Arg.Any<int>(), Arg.Any<CancellationToken>())
				.Returns(call => Task.FromResult(_groupCodeRepository.Data.Single(x => x.Id == (int)call[0])));
			var builder = UpdDocumentBuilderFixture.CreateBuilder(_unitOfWork, pool, repository, provider,
				Substitute.For<IUpdTransportCodeService>());
			UpdDocumentBuilderFixture.PrepareForUpd(task);

			if(poolEmpty)
			{
				await Assert.ThrowsAsync<EdoCodePoolMissingCodeException>(
					() => builder.BuildForOwnNeedUpdDocumentAsync(task, Array.Empty<int>(), default));
				Assert.Equal(originalItems, task.Items.ToArray());
				Assert.Same(source, originalItems[0].ProductCode.SourceCode);
				Assert.Null(task.Upd);
				return;
			}
			await builder.BuildForOwnNeedUpdDocumentAsync(task, Array.Empty<int>(), default);

			Assert.Equal(originalItems, task.Items.ToArray());
			Assert.Same(source, originalItems[0].ProductCode.SourceCode);
			var assigned = Assert.Single(Assert.Single(task.Upd.InventPositions).Codes);
			if(completeGroup)
			{
				Assert.NotNull(assigned.GroupCode);
				Assert.Equal(2, assigned.Quantity);
			}
			else
			{
				Assert.Null(assigned.GroupCode);
				Assert.Equal(1, assigned.Quantity);
				Assert.Same(hasCheckCode ? source : replacement, assigned.IndividualCode);
			}
			var calls = provider.ReceivedCalls().Where(x => x.GetMethodInfo().Name == nameof(provider.TakeValidCodesBatchAsync));
			if(!completeGroup && !hasCheckCode && !alreadyReplaced)
			{
				var request = (IDictionary<string, int>)Assert.Single(calls).GetArguments()[1];
				Assert.Equal(1, request[source.Gtin]);
				Assert.Same(replacement, originalItems[0].ProductCode.ResultCode);
			}
			else
			{
				Assert.Empty(calls);
			}
		}

		[Theory]
		[InlineData(false, "check", false)]
		[InlineData(true, "check", false)]
		[InlineData(false, null, false)]
		[InlineData(false, "", false)]
		[InlineData(true, null, false)]
		[InlineData(true, "", false)]
		[InlineData(false, "check", true)]
		[InlineData(true, "check", true)]
		[InlineData(false, null, true)]
		[InlineData(false, "", true)]
		[InlineData(true, null, true)]
		[InlineData(true, "", true)]
		public async Task ReceiptPartialGroupDoesNotSendDeletedCode(bool resale, string checkCode, bool resultIsSource)
		{
			var hasCheckCode = !string.IsNullOrEmpty(checkCode);
			var task = CreateTaskWithUnusedScans(true);
			var orderItem = (OrderItemEntityFixture)task.FormalEdoRequest.Order.OrderItems.Single();
			orderItem.SetCount(1);
			orderItem.SetPrice(100);
			task.Items.RemoveAt(0);
			var remainingItem = task.Items.Single();
			var source = remainingItem.ProductCode.SourceCode;
			source.CheckCodeValue = checkCode;
			remainingItem.ProductCode.ResultCode = resultIsSource ? source : null;
			var replacement = new TrueMarkIdentificationCode { Id = 99, RawCode = "replacement", Gtin = source.Gtin, CheckCodeValue = "check" };
			_codesPoolProvider.TakeValidCodeAsync(Arg.Any<ITrueMarkCodesPool>(), Arg.Any<GtinEntity>(),
				Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(replacement);
			var document = new EdoFiscalDocument { Index = 0 };
			task.FiscalDocuments.Add(document);
			Func<Task> distribute = () => _forOwnNeedsReceiptEdoTaskHandler.UpdateMarkedFiscalDocuments(task, document, Array.Empty<int>(), default);
			if(resale)
			{
				var method = typeof(ResaleReceiptEdoTaskHandler).GetMethod("UpdateMarkedFiscalDocuments",
					System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
				distribute = () => (Task)method.Invoke(_resaleReceiptEdoTaskHandler, new object[] { task, document, CreateStatusProvider(task), CancellationToken.None });
			}
			if(resale && !hasCheckCode)
			{
				await Assert.ThrowsAsync<Edo.Problems.Exception.EdoExceptions.ResaleMissingCodesException>(distribute);
				Assert.Empty(document.InventPositions);
			}
			else
			{
				await distribute();
				var position = Assert.Single(document.InventPositions);
				Assert.Null(position.GroupCode);
				Assert.Equal(1, position.Quantity);
				Assert.Same(remainingItem, position.EdoTaskItem);
				Assert.Same(hasCheckCode ? source : replacement, remainingItem.ProductCode.ResultCode);
			}
			Assert.Same(remainingItem, Assert.Single(task.Items));
			Assert.Same(source, remainingItem.ProductCode.SourceCode);
			if(resale || hasCheckCode)
			{
				Assert.Empty(_codesPoolProvider.ReceivedCalls());
			}
		}

		[Theory]
		[InlineData(true, null)]
		[InlineData(false, "check")]
		[InlineData(false, null)]
		[InlineData(false, "")]
		public async Task ResaleUpdUsesOnlyRemainingGroupMembers(bool completeGroup, string checkCode)
		{
			var receipt = CreateTaskWithUnusedScans(true);
			var orderItem = (OrderItemEntityFixture)receipt.FormalEdoRequest.Order.OrderItems.Single();
			orderItem.SetPrice(100);
			if(!completeGroup)
			{
				receipt.Items.RemoveAt(0);
				var source = receipt.Items.Single().ProductCode.SourceCode;
				source.CheckCodeValue = checkCode;
				receipt.Items.Add(new EdoTaskItem { ProductCode = new AutoTrueMarkProductCode
				{
					SourceCode = new TrueMarkIdentificationCode { Id = 99, Gtin = source.Gtin, CheckCodeValue = "check" }
				} });
			}
			var task = new DocumentEdoTask { DocumentType = EdoDocumentType.UPD, FormalEdoRequest = receipt.FormalEdoRequest };
			foreach(var item in receipt.Items)
			{
				item.ProductCode.ResultCode = item.ProductCode.SourceCode;
				task.Items.Add(item);
			}
			var items = task.Items.ToArray();
			var repository = Substitute.For<ITrueMarkCodeRepository>();
			repository.GetGroupCode(Arg.Any<int>(), Arg.Any<CancellationToken>())
				.Returns(call => Task.FromResult(_groupCodeRepository.Data.First(x => x.Id == (int)call[0])));
			UseGroupCodesInActiveDocuments(repository);
			var pool = Substitute.For<ITrueMarkCodesPool>();
			var handler = CreateForResaleDocumentEdoTaskHandler(repository, pool);
			var method = typeof(Edo.Documents.ForResaleDocumentEdoTaskHandler).GetMethod("CreateUpdDocument",
				System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
			var reconciliations = Array.Empty<Edo.Common.Aggregation.TrueMarkAggregateCodeReconciliation>();
			Func<Task> distribute = () => (Task)method.Invoke(handler, new object[] { task, reconciliations, CancellationToken.None });
			if(!completeGroup && string.IsNullOrEmpty(checkCode))
			{
				await Assert.ThrowsAsync<Edo.Problems.Exception.EdoExceptions.ResaleMissingCodesOnFillInventPositionsException>(distribute);
				Assert.Null(task.Upd);
			}
			else
			{
				await distribute();
				var codes = Assert.Single(task.Upd.InventPositions).Codes;
				Assert.Equal(2, codes.Sum(x => x.Quantity));
				if(completeGroup)
				{
					Assert.NotNull(Assert.Single(codes).GroupCode);
				}
				else
				{
					Assert.All(codes, x => Assert.Null(x.GroupCode));
					Assert.Equal(items.Select(x => x.ProductCode.SourceCode.Id).OrderBy(x => x),
						codes.Select(x => x.IndividualCode.Id).OrderBy(x => x));
				}
			}
			Assert.Equal(items, task.Items.ToArray());
			Assert.Empty(pool.ReceivedCalls());
		}

		[Fact]
		public async Task ReceiptGroupInActiveDocumentOfAnotherTaskGoesAsCodesFromPool()
		{
			var receiptEdoTask = CreateTestReceiptEdoTaskForTest(
				new (IEnumerable<int>, IEnumerable<int>, bool)[] { (new[] { 1, 2 }, new[] { 1, 2 }, true) },
				new[] { (1, 3m, 100m, 0m) },
				new[] { (false, 1), (false, 1), (false, 1) },
				new (int?, int, bool, IEnumerable<int>)[] { (null, 1, false, new[] { 1, 2 }) },
				new[] { 1, 2, 3 });
			var groupCode = _groupCodeRepository.Data.Single();
			var scannedItems = receiptEdoTask.Items.ToArray();
			var singleBottle = scannedItems[2].ProductCode.SourceCode;
			UseGroupCodesInActiveDocuments(_trueMarkCodeRepository, (groupCode.Id, 77));
			var poolCodes = UsePoolCodes();
			var mainFiscalDocument = new EdoFiscalDocument { Index = 0 };
			receiptEdoTask.FiscalDocuments.Add(mainFiscalDocument);

			await _forOwnNeedsReceiptEdoTaskHandler.UpdateMarkedFiscalDocuments(receiptEdoTask, mainFiscalDocument, Array.Empty<int>(), default);

			var positions = receiptEdoTask.FiscalDocuments.SelectMany(x => x.InventPositions).ToArray();
			Assert.All(positions, x => Assert.Null(x.GroupCode));
			Assert.Equal(3m, positions.Sum(x => x.Quantity));
			Assert.Equal(2, poolCodes.Count);
			Assert.Equal(poolCodes, scannedItems.Take(2).Select(x => x.ProductCode.ResultCode));
			Assert.Same(singleBottle, scannedItems[2].ProductCode.ResultCode);
			Assert.Equal(scannedItems, receiptEdoTask.Items.ToArray());
		}

		[Fact]
		public async Task ResaleUpdGroupInActiveDocumentOfAnotherTaskThrowsCodeDuplicatedWithoutLinkChanges()
		{
			var receipt = CreateTaskWithUnusedScans(true);
			((OrderItemEntityFixture)receipt.FormalEdoRequest.Order.OrderItems.Single()).SetPrice(100);
			var task = new DocumentEdoTask { DocumentType = EdoDocumentType.UPD, FormalEdoRequest = receipt.FormalEdoRequest };
			foreach(var item in receipt.Items)
			{
				task.Items.Add(item);
			}
			var groupCode = _groupCodeRepository.Data.Single();
			var bottles = task.Items.Select(x => x.ProductCode.SourceCode).ToArray();
			var repository = Substitute.For<ITrueMarkCodeRepository>();
			repository.GetGroupCode(Arg.Any<int>(), Arg.Any<CancellationToken>())
				.Returns(call => Task.FromResult(_groupCodeRepository.Data.First(x => x.Id == (int)call[0])));
			UseGroupCodesInActiveDocuments(repository, (groupCode.Id, 77));
			var pool = Substitute.For<ITrueMarkCodesPool>();
			var handler = CreateForResaleDocumentEdoTaskHandler(repository, pool);
			var method = typeof(Edo.Documents.ForResaleDocumentEdoTaskHandler).GetMethod("CreateUpdDocument",
				System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

			var reconciliations = Array.Empty<Edo.Common.Aggregation.TrueMarkAggregateCodeReconciliation>();
			var exception = await Assert.ThrowsAsync<CodeDuplicatedException>(
				() => (Task)method.Invoke(handler, new object[] { task, reconciliations, CancellationToken.None }));

			Assert.Equal($"Упаковка {groupCode.IdentificationCode} указана в документе задачи 77", exception.Message);
			Assert.Null(task.Upd);
			Assert.All(bottles, x => Assert.Equal(groupCode.Id, x.ParentGroupCodeId));
			Assert.Empty(pool.ReceivedCalls());
		}

		[Fact]
		public async Task OwnNeedsReceiptGroupWithBottleOfAnotherOrderGoesAsCodesFromPool()
		{
			var receiptEdoTask = CreateTestReceiptEdoTaskForTest(
				new (IEnumerable<int>, IEnumerable<int>, bool)[] { (new[] { 1, 2 }, new[] { 1, 2 }, true) },
				new[] { (1, 6m, 100m, 0m) },
				Enumerable.Repeat((false, 1), 6),
				new (int?, int, bool, IEnumerable<int>)[] { (null, 1, false, new[] { 1, 2, 3, 4, 5, 6 }) },
				new[] { 1, 2, 3, 4, 5, 6 });
			var groupCode = _groupCodeRepository.Data.Single();
			var scannedItems = receiptEdoTask.Items.ToArray();
			var bottles = scannedItems.Select(x => x.ProductCode.SourceCode).ToArray();
			foreach(var bottle in bottles)
			{
				bottle.CheckCodeValue = null;
			}
			UseCodeInOtherOrder(bottles[2], groupCode, _otherOrderId);
			var poolCodes = UsePoolCodes();
			var mainFiscalDocument = new EdoFiscalDocument { Index = 0, ReceiptEdoTask = receiptEdoTask };
			receiptEdoTask.FiscalDocuments.Add(mainFiscalDocument);

			await InvokePrivateAsync(_forOwnNeedsReceiptEdoTaskHandler, "PrepareFiscalDocuments", receiptEdoTask, Array.Empty<int>());

			var positions = receiptEdoTask.FiscalDocuments.SelectMany(x => x.InventPositions).ToArray();
			Assert.Equal(6, positions.Length);
			Assert.All(positions, x => Assert.Null(x.GroupCode));
			Assert.All(positions, x => Assert.Contains(poolCodes, code => ReferenceEquals(code, x.EdoTaskItem.ProductCode.ResultCode)));
			Assert.Equal(scannedItems, receiptEdoTask.Items.ToArray());
			Assert.Equal(ProductCodeProblem.Duplicate, scannedItems[2].ProductCode.Problem);
			await _trueMarkCodeHierarchyService.Received(1).UnlinkParentAggregateCodesAsync(
				_unitOfWork,
				Arg.Any<int>(),
				Arg.Is<IEnumerable<TrueMarkGroupCode>>(x => !x.Any()),
				Arg.Is<IEnumerable<TrueMarkIdentificationCode>>(x => x.Single() == bottles[2]),
				Arg.Any<CancellationToken>());
			// дерево разбирается только у кодов из пула, упаковка занятой бутылки - нет
			await _trueMarkCodeHierarchyService.Received(6).DisaggregateRelatedCodesAsync(
				_unitOfWork,
				Arg.Is<TrueMarkAnyCode>(x => x.IsTrueMarkIdentificationCode && poolCodes.Contains(x.TrueMarkIdentificationCode)),
				Arg.Any<CancellationToken>());
			await _trueMarkCodeHierarchyService.DidNotReceive().DisaggregateRelatedCodesAsync(
				Arg.Any<IUnitOfWork>(),
				Arg.Is<TrueMarkAnyCode>(x => x.IsTrueMarkGroupCode),
				Arg.Any<CancellationToken>());
		}

		[Fact]
		public async Task OwnNeedsReceiptBottleWithoutCheckCodeOutsideGroupIsReplacedFromPoolInSameTaskItem()
		{
			var receiptEdoTask = CreateTestReceiptEdoTaskForTest(
				new (IEnumerable<int>, IEnumerable<int>, bool)[] { (new[] { 1, 2 }, new[] { 1, 2 }, true) },
				new[] { (1, 1m, 100m, 0m) },
				new[] { (false, 1) },
				Array.Empty<(int?, int, bool, IEnumerable<int>)>(),
				new[] { 1 });
			var scannedItem = receiptEdoTask.Items.Single();
			scannedItem.ProductCode.SourceCode.CheckCodeValue = null;
			var poolCodes = UsePoolCodes();
			var mainFiscalDocument = new EdoFiscalDocument { Index = 0, ReceiptEdoTask = receiptEdoTask };
			receiptEdoTask.FiscalDocuments.Add(mainFiscalDocument);

			await _forOwnNeedsReceiptEdoTaskHandler.UpdateMarkedFiscalDocuments(receiptEdoTask, mainFiscalDocument, Array.Empty<int>(), default);

			var position = Assert.Single(mainFiscalDocument.InventPositions);
			Assert.Same(scannedItem, position.EdoTaskItem);
			Assert.Same(scannedItem, Assert.Single(receiptEdoTask.Items));
			Assert.Contains(poolCodes, code => ReferenceEquals(code, scannedItem.ProductCode.ResultCode));
			Assert.Equal(SourceProductCodeStatus.Changed, scannedItem.ProductCode.SourceCodeStatus);
		}

		[Fact]
		public async Task ResaleReceiptTaskCodeUsedInOtherOrderThrowsCodeDuplicatedWithoutLinkChanges()
		{
			var receiptEdoTask = CreateTestReceiptEdoTaskForTest(
				new (IEnumerable<int>, IEnumerable<int>, bool)[] { (new[] { 1, 2 }, new[] { 1, 2 }, true) },
				new[] { (1, 6m, 100m, 0m) },
				Enumerable.Repeat((false, 1), 6),
				new (int?, int, bool, IEnumerable<int>)[] { (null, 1, false, new[] { 1, 2, 3, 4, 5, 6 }) },
				new[] { 1, 2, 3, 4, 5, 6 });
			var groupCode = _groupCodeRepository.Data.Single();
			var bottles = receiptEdoTask.Items.Select(x => x.ProductCode.SourceCode).ToArray();
			UseCodeInOtherOrder(bottles[2], groupCode, _otherOrderId);
			var mainFiscalDocument = new EdoFiscalDocument { Index = 0, ReceiptEdoTask = receiptEdoTask };
			receiptEdoTask.FiscalDocuments.Add(mainFiscalDocument);

			var exception = await Assert.ThrowsAsync<CodeDuplicatedException>(
				() => InvokePrivateAsync(_resaleReceiptEdoTaskHandler, "PrepareFiscalDocuments", receiptEdoTask, CreateStatusProvider(receiptEdoTask)));

			Assert.Contains(bottles[2].IdentificationCode, exception.Message);
			Assert.Contains(_otherOrderId.ToString(), exception.Message);
			Assert.Empty(mainFiscalDocument.InventPositions);
			Assert.All(receiptEdoTask.Items, x => Assert.Null(x.ProductCode.ResultCode));
			Assert.All(bottles, x => Assert.Equal(groupCode.Id, x.ParentGroupCodeId));
			await _trueMarkCodeHierarchyService.DidNotReceiveWithAnyArgs().DisaggregateRelatedCodesAsync(default, default, default);
		}

		[Fact]
		public async Task ResaleReceiptGroupWithBottleOfAnotherOrderThrowsCodeDuplicatedWithoutCodeAndLinkChanges()
		{
			var receiptEdoTask = CreateTaskWithUnusedScans(true);
			((OrderItemEntityFixture)receiptEdoTask.FormalEdoRequest.Order.OrderItems.Single()).SetPrice(100);
			var groupCode = _groupCodeRepository.Data.Single();
			var items = receiptEdoTask.Items.ToArray();
			var bottles = items.Select(x => x.ProductCode.SourceCode).ToArray();
			// Итоговый код бутылки уже другой: проверяется он, а занятый исходный код остаётся в упаковке
			var resultCode = new TrueMarkIdentificationCode
			{
				Id = 50,
				Gtin = bottles[0].Gtin,
				SerialNumber = "result",
				RawCode = "result-raw",
				CheckCodeValue = "check"
			};
			items[0].ProductCode.ResultCode = resultCode;
			UseCodeInOtherOrder(bottles[0], groupCode, _otherOrderId);
			var mainFiscalDocument = new EdoFiscalDocument { Index = 0, ReceiptEdoTask = receiptEdoTask };
			receiptEdoTask.FiscalDocuments.Add(mainFiscalDocument);

			var exception = await Assert.ThrowsAsync<CodeDuplicatedException>(
				() => InvokePrivateAsync(_resaleReceiptEdoTaskHandler, "PrepareFiscalDocuments", receiptEdoTask, CreateStatusProvider(receiptEdoTask)));

			Assert.Equal(
				$"Упаковка {groupCode.IdentificationCode}: бутылка {bottles[0].IdentificationCode} использована в заказе {_otherOrderId}",
				exception.Message);
			Assert.DoesNotContain(mainFiscalDocument.InventPositions, x => x.EdoTaskItem != null || x.GroupCode != null);
			Assert.Equal(items, receiptEdoTask.Items);
			Assert.Same(resultCode, items[0].ProductCode.ResultCode);
			Assert.Null(items[1].ProductCode.ResultCode);
			Assert.All(bottles, x => Assert.Equal(groupCode.Id, x.ParentGroupCodeId));
			await _trueMarkCodeHierarchyService.DidNotReceiveWithAnyArgs().DisaggregateRelatedCodesAsync(default, default, default);
		}

		private const int _otherOrderId = 77;

		/// <summary>
		/// Бутылка использована в другом заказе: проверяемый код занят, упаковка над ней - тоже
		/// </summary>
		private void UseCodeInOtherOrder(TrueMarkIdentificationCode bottle, TrueMarkGroupCode groupCode, int orderId)
		{
			var usage = new TrueMarkResultCodeUsageNode { Code = bottle, OrderId = orderId, ProductCodeId = 500 };

			// Коды сравниваются по Id: Equals кода сравнивает RawCode, а в тестовых кодах он не заполнен
			_trueMarkCodeHierarchyService
				.GetCodesUsageInOtherOrdersAsync(
					Arg.Is<IEnumerable<TrueMarkIdentificationCode>>(codes => codes.Any(x => x.Id == bottle.Id)),
					Arg.Any<int>(),
					Arg.Any<CancellationToken>())
				.Returns(new Dictionary<int, TrueMarkResultCodeUsageNode> { { bottle.Id, usage } });

			_trueMarkCodeHierarchyService
				.GetAggregateCodesWithBottlesInOtherOrdersAsync(
					Arg.Any<IUnitOfWork>(),
					Arg.Is<IEnumerable<TrueMarkIdentificationCode>>(codes => codes.Any(x => x.ParentGroupCodeId == groupCode.Id)),
					Arg.Any<int>(),
					Arg.Any<CancellationToken>())
				.Returns(new[] { new TrueMarkAggregateCodeWithBottleInOtherOrder(groupCode, usage) });
		}

		/// <summary>
		/// Пул выдаёт новый код с криптохвостом по запрошенному GTIN
		/// </summary>
		private List<TrueMarkIdentificationCode> UsePoolCodes()
		{
			var poolCodes = new List<TrueMarkIdentificationCode>();

			_codesPoolProvider
				.TakeValidCodeAsync(Arg.Any<ITrueMarkCodesPool>(), Arg.Any<GtinEntity>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
				.Returns(call =>
				{
					var code = new TrueMarkIdentificationCode
					{
						Id = 100 + poolCodes.Count,
						Gtin = call.ArgAt<GtinEntity>(1).GtinNumber,
						SerialNumber = $"pool-{poolCodes.Count}",
						RawCode = $"pool-raw-{poolCodes.Count}",
						CheckCodeValue = "check"
					};
					poolCodes.Add(code);
					return Task.FromResult(code);
				});

			return poolCodes;
		}

		private static Task InvokePrivateAsync(object handler, string methodName, ReceiptEdoTask receiptEdoTask, object argument)
		{
			var method = handler.GetType().GetMethod(methodName,
				System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

			return (Task)method.Invoke(handler, new object[] { receiptEdoTask, argument, CancellationToken.None });
		}

		private static EdoTaskItemTrueMarkStatusProvider CreateStatusProvider(ReceiptEdoTask receiptEdoTask)
		{
			var trueMarkApi = Substitute.For<ITrueMarkApiClient>();
			trueMarkApi.GetProductInstanceInfoAsync(Arg.Any<IEnumerable<string>>(), Arg.Any<CancellationToken>())
				.Returns(new ProductInstancesInfoResponse { InstanceStatuses = new List<ProductInstanceStatus>() });

			return new EdoTaskItemTrueMarkStatusProvider(receiptEdoTask, trueMarkApi);
		}

		private Edo.Documents.ForResaleDocumentEdoTaskHandler CreateForResaleDocumentEdoTaskHandler(
			ITrueMarkCodeRepository repository,
			ITrueMarkCodesPool pool)
		{
			var factory = Substitute.For<IUnitOfWorkFactory>();
			var registrar = new EdoProblemRegistrar(_unitOfWork, factory,
				new EdoTaskCustomSourcesPersister(factory, Array.Empty<EdoTaskProblemCustomSource>()),
				new EdoTaskExceptionSourcesPersister(factory, Array.Empty<EdoTaskProblemExceptionSource>()),
				Substitute.For<INotificationPublisher<EdoNotificationMessage>>());
			// Коды без родителей: корень кода - сам код
			var transportHierarchyService = Substitute.For<ITrueMarkCodeHierarchyService>();
			transportHierarchyService.GetParentGroupCode(Arg.Any<IUnitOfWork>(), Arg.Any<TrueMarkAnyCode>())
				.Returns(call => call.ArgAt<TrueMarkAnyCode>(1));

			return new Edo.Documents.ForResaleDocumentEdoTaskHandler(
				Substitute.For<ILogger<Edo.Documents.ForResaleDocumentEdoTaskHandler>>(), _unitOfWork, repository,
				Substitute.For<ITrueMarkCodesValidator>(), new TransferRequestCreator(Substitute.For<IEdoRepository>()),
				pool, CreateUpdDocumentBuilderForResale(), registrar, Substitute.For<IPublishEndpoint>(),
				new UpdTransportCodeService(
					Substitute.For<ILogger<UpdTransportCodeService>>(),
					_unitOfWork,
					transportHierarchyService),
				Substitute.For<ITrueMarkCodeHierarchyService>());
		}

		private static void UseGroupCodesInActiveDocuments(
			ITrueMarkCodeRepository repository,
			params (int GroupCodeId, int EdoTaskId)[] usages)
		{
			repository.GetGroupCodesInActiveEdoDocumentsAsync(Arg.Any<IEnumerable<int>>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
				.Returns(Task.FromResult<IReadOnlyCollection<GroupCodeInEdoDocumentNode>>(usages
					.Select(x => new GroupCodeInEdoDocumentNode { GroupCodeId = x.GroupCodeId, EdoTaskId = x.EdoTaskId })
					.ToList()));
		}

		private static IUpdDocumentBuilder CreateUpdDocumentBuilderForResale()
		{
			var builder = Substitute.For<IUpdDocumentBuilder>();
			builder.GetUpdDocumentWithoutCodes(Arg.Any<DocumentEdoTask>()).Returns(_ => new EdoUpdDocument());
			builder.CreateInventPosition(Arg.Any<OrderEntity>(), Arg.Any<OrderItemEntity>())
				.Returns(call => new UpdInventPosition { AssignedOrderItem = call.ArgAt<OrderItemEntity>(1) });
			return builder;
		}

		/// <summary>
		/// Удалены ровно те исходные элементы, которых больше нет в задаче, а все указанные в чеке остались
		/// </summary>
		private void AssertOnlyUnusedItemsDeleted(ReceiptEdoTask receiptEdoTask, IEnumerable<EdoTaskItem> initialItems)
		{
			var expectedDeletedItems = initialItems.Where(x => !receiptEdoTask.Items.Contains(x)).OrderBy(x => x.Id).ToArray();
			var deletedItems = _unitOfWork.ReceivedCalls()
				.Where(call => call.GetMethodInfo().Name == "DeleteAsync")
				.Select(call => (EdoTaskItem)call.GetArguments()[0])
				.OrderBy(x => x.Id)
				.ToArray();

			Assert.NotEmpty(deletedItems);
			Assert.Equal(expectedDeletedItems, deletedItems);
			Assert.All(
				receiptEdoTask.FiscalDocuments.SelectMany(x => x.InventPositions).Where(x => x.EdoTaskItem != null),
				x => Assert.Contains(x.EdoTaskItem, receiptEdoTask.Items));
		}

		/// <summary>
		/// В пул возвращены ровно коды удалённых из задачи сканов
		/// </summary>
		private void AssertDeletedScansReturnedToPool(ReceiptEdoTask receiptEdoTask, IEnumerable<EdoTaskItem> scannedItems)
		{
			var deletedProductCodes = scannedItems.Where(x => !receiptEdoTask.Items.Contains(x)).Select(x => x.ProductCode).ToArray();
			var returnedCodeIds = _trueMarkCodesPool.ReceivedCalls()
				.Where(call => call.GetMethodInfo().Name == nameof(ITrueMarkCodesPool.PutCodeAsync))
				.Select(call => (int)call.GetArguments()[0])
				.OrderBy(x => x)
				.ToArray();

			Assert.Equal(deletedProductCodes.Select(x => x.SourceCode.Id).OrderBy(x => x).ToArray(), returnedCodeIds);
			Assert.All(deletedProductCodes, x => Assert.Equal(SourceProductCodeStatus.SavedToPool, x.SourceCodeStatus));
			Assert.All(deletedProductCodes, x => Assert.Null(x.ResultCode));
		}

		private ReceiptEdoTask CreateTaskWithUnusedScans(bool grouped)
		{
			return CreateTestReceiptEdoTaskForTest(
				new (IEnumerable<int>, IEnumerable<int>, bool)[] { (new[] { 1, 2 }, new[] { 1, 2 }, true) },
				new[] { (1, 2m, 0m, 0m) },
				new[] { (false, 1), (false, 1) },
				grouped
					? new (int?, int, bool, IEnumerable<int>)[] { (null, 1, false, new[] { 1, 2 }) }
					: Array.Empty<(int?, int, bool, IEnumerable<int>)>(),
				new[] { 1, 2 });
		}

		private ReceiptEdoTask CreateTestReceiptEdoTaskForTest(
			IEnumerable<(IEnumerable<int> gtinIds, IEnumerable<int> groupGtinIds, bool isAccountableInTrueMark)> nomenclaturesParameters,
			IEnumerable<(int nomenclatureId, decimal count, decimal price, decimal discount)> orderItemsParameters,
			IEnumerable<(bool isValid, int gtinId)> identificationCodesParameters,
			IEnumerable<(int? parentGroupCodeId, int groupGtinId, bool isInValid, IEnumerable<int> childIdentificationCodeIds)> groupCodesParameters,
			IEnumerable<int> edoTaskItemIdentificationCodesParameters)
		{
			var orderItemAutoIncrementId = 1;
			var nomenclatureAutoIncrementId = 1;
			var gtinAutoIncrementId = 1;
			var groupGtinAutoIncrementId = 1;
			var carLoadDocumentItemAutoIncrementId = 1;
			var edoTaskItemAutoIncrementId = 1;
			var carLoadDocumentItemTrueMarkProductCodeAutoIncrementId = 1;
			var identificationCodeAutoIncrementId = 1;
			var groupCodeAutoIncrementId = 1;

			var gtins = new List<GtinEntity>();

			var maxGtinId = nomenclaturesParameters.Max(x => x.gtinIds.Any() ? x.gtinIds.Max() : 0);

			for(var i = 1; i < maxGtinId; i++)
			{
				gtins.Add(CreateGtin(gtinAutoIncrementId++));
			}

			var groupGtins = new List<GroupGtinEntity>();

			var maxGroupGtinId = nomenclaturesParameters.Max(x => x.groupGtinIds.Any() ? x.groupGtinIds.Max() : 0);

			for(var i = 1; i < maxGroupGtinId; i++)
			{
				groupGtins.Add(CreateGroupGtin(groupGtinAutoIncrementId++));
			}

			var nomenclatures = new List<NomenclatureEntity>();

			foreach(var (gtinIds, groupGtinIds, isAccountableInTrueMark) in nomenclaturesParameters)
			{
				nomenclatures.Add(CreateNomenclature(
					nomenclatureAutoIncrementId++,
					isAccountableInTrueMark,
					gtins.Where(x => gtinIds.Contains(x.Id)),
					groupGtins.Where(x => groupGtinIds.Contains(x.Id))));
			}

			var orderItems = new List<OrderItemEntity>();

			foreach(var (nomenclatureId, count, price, discount) in orderItemsParameters)
			{
				orderItems.Add(CreateOrderItem(orderItemAutoIncrementId++, nomenclatures[nomenclatureId - 1], count, price, discount));
			}

			var order = CreateOrderForTest(orderItems);

			var receiptEdoTask = new ReceiptEdoTask
			{
				FormalEdoRequest = new PrimaryEdoRequest
				{
					Order = order
				},
			};

			var trueMarkIdentificationCodes = new List<TrueMarkIdentificationCode>();

			foreach((var isValid, var gtinId) in identificationCodesParameters)
			{
				trueMarkIdentificationCodes.Add(CreateTrueMarkIdentificationCode(identificationCodeAutoIncrementId++, CreateNewGtinCode(gtinId), isValid));
			}

			foreach(var identificationCodeId in edoTaskItemIdentificationCodesParameters)
			{
				receiptEdoTask.Items.Add(CreateEdoTaskItem(
					edoTaskItemAutoIncrementId++,
					carLoadDocumentItemTrueMarkProductCodeAutoIncrementId++,
					carLoadDocumentItemAutoIncrementId++,
					order.Id,
					trueMarkIdentificationCodes[identificationCodeId - 1]));
			}

			var trueMarkGroupCodes = new List<TrueMarkGroupCode>();

			var groupCodesCounter = 1;

			foreach((int? parentGroupCodeId, int groupGtinId, bool isInValid, IEnumerable<int> childIdentificationCodeIds) in groupCodesParameters.OrderBy(x => x.parentGroupCodeId))
			{
				var groupCode = new TrueMarkGroupCode
				{
					Id = groupCodeAutoIncrementId++,
					IsInvalid = isInValid,
					GTIN = CreateNewGroupGtinCode(groupGtinId),
					CheckCodeKey = "93",
					CheckCodeValue = $"Group#Test.CheckCode#{groupCodeAutoIncrementId}"
				};

				if(parentGroupCodeId != null)
				{
					trueMarkGroupCodes[parentGroupCodeId.Value - 1].AddInnerGroupCode(groupCode);
				}

				foreach(var childId in childIdentificationCodeIds)
				{
					var currentIdentificationCode = trueMarkIdentificationCodes[childId - 1];

					if(groupCode.GTIN == null)
					{
						groupCode.GTIN = currentIdentificationCode.Gtin;
					}

					groupCode.RawCode ??= $"{groupCode.GTIN}Raw{groupCodesCounter++}";

					groupCode.AddInnerIdentificationCode(currentIdentificationCode);
				}

				trueMarkGroupCodes.Add(groupCode);
				_groupCodeRepository.Data.Add(groupCode);
			}

			return receiptEdoTask;
		}

		private EdoTaskItem CreateEdoTaskItem(
			int edoTaskItemAutoIncrementId,
			int carLoadDocumentItemTrueMarkProductCodeAutoIncrementId,
			int carLoadDocumentItemAutoIncrementId,
			int orderId,
			TrueMarkIdentificationCode trueMarkIdentificationCode)
		{
			var sourceCode = trueMarkIdentificationCode;

			return new EdoTaskItem
			{
				Id = edoTaskItemAutoIncrementId,
				ProductCode = new CarLoadDocumentItemTrueMarkProductCode
				{
					Id = carLoadDocumentItemTrueMarkProductCodeAutoIncrementId,
					CarLoadDocumentItemId = carLoadDocumentItemAutoIncrementId,
					SourceCode = sourceCode
				}
			};
		}

		private GtinEntity CreateGtin(int id)
		{
			return new GtinEntity
			{
				Id = id,
				GtinNumber = CreateNewGtinCode(id)
			};
		}

		private GroupGtinEntity CreateGroupGtin(int id)
		{
			return new GroupGtinEntity
			{
				Id = id,
				GtinNumber = CreateNewGroupGtinCode(id)
			};
		}

		private TrueMarkIdentificationCode CreateTrueMarkIdentificationCode(int id, string gtin, bool isInvalid)
		{
			return new TrueMarkIdentificationCode
			{
				Id = id,
				Gtin = gtin,
				SerialNumber = CreateNewGtinSerial(id),
				CheckCodeValue = CreateNewGtinCheckCode(id),
				IsInvalid = isInvalid
			};
		}

		private string CreateNewGtinCode(int id) => $"Gtin#Test#{id}";
		private string CreateNewGroupGtinCode(int id) => $"GroupGtin#Test#{id}";
		private string CreateNewGtinSerial(int id) => $"Gtin#Test.Serial#{id}";
		private string CreateNewGtinCheckCode(int id) => $"Gtin#Test.CheckCode#{id}";

		private OrderEntity CreateOrderForTest(IEnumerable<OrderItemEntity> orderItems)
		{
			var order = new OrderEntityFixture
			{
				Id = 1,
				Contract = new CounterpartyContractEntity
				{
					Organization = new OrganizationEntity { INN = "0000000000" }
				}
			};

			foreach(var orderItem in orderItems)
			{
				orderItem.Order = order;

				order.OrderItems.Add(orderItem);
			}

			return order;
		}

		private NomenclatureEntity CreateNomenclature(int id, bool isAccountableInTrueMark, IEnumerable<GtinEntity> gtins, IEnumerable<GroupGtinEntity> groupGtins)
		{
			var nomenclature = new NomenclatureEntity
			{
				Id = id,
				IsAccountableInTrueMark = isAccountableInTrueMark,
				Gtins = new ObservableList<GtinEntity>(),
				GroupGtins = new ObservableList<GroupGtinEntity>()
			};

			foreach(var gtin in gtins)
			{
				gtin.Nomenclature = nomenclature;
				nomenclature.Gtins.Add(gtin);
			}

			foreach(var groupGtin in groupGtins)
			{
				groupGtin.Nomenclature = nomenclature;
				nomenclature.GroupGtins.Add(groupGtin);
			}

			nomenclature.VatRateVersions.Add(new VatRateVersion
			{
				StartDate = new DateTime(2000, 1, 1),
				EndDate = null,
				VatRate = new VatRate { VatRateValue = 0m }
			});

			return nomenclature;
		}

		private OrderItemEntity CreateOrderItem(int id, NomenclatureEntity nomenclature, decimal count, decimal price, decimal discount)
		{
			var orderItem = new OrderItemEntityFixture()
			{
				Id = id,
				Nomenclature = nomenclature
			};

			orderItem.SetCount(count);
			orderItem.SetPrice(price);
			orderItem.SetMoneyDiscount(discount);

			return orderItem;
		}

		private ForOwnNeedsReceiptEdoTaskHandler CreateForOwnNeedsReceiptEdoTaskHandlerFixture(
			IGenericRepository<TrueMarkGroupCode> groupCodeRepository,
			IGenericRepository<TrueMarkProductCode> productCodeRepository = null)
		{
			var logger = Substitute.For<ILogger<ForOwnNeedsReceiptEdoTaskHandler>>();
			var unitOfWork = Substitute.For<IUnitOfWork>();
			_unitOfWork = unitOfWork;
			var unitOfWorkFactory = Substitute.For<IUnitOfWorkFactory>();
			var edoRepository = Substitute.For<IEdoRepository>();
			var edoProblemRegistrar = CreateEdoProblemRegistrarFixture(unitOfWork, unitOfWorkFactory);
			var edoTaskValidator = CreateEdoTaskValidatorFixture(unitOfWorkFactory, edoProblemRegistrar);
			var edoTaskTrueMarkCodeCheckerFactory = Substitute.For<EdoTaskItemTrueMarkStatusProviderFactory>(Substitute.For<ITrueMarkApiClient>());
			var transferRequestCreator = CreateTransferRequestCreatorFixture(edoRepository);
			var edoReceiptSettings = Substitute.For<IEdoReceiptSettings>();
			edoReceiptSettings.MaxCodesInReceiptCount.Returns(1000);
			var localCodesValidator = CreateTrueMarkTaskCodesValidatorFixture(edoRepository, Substitute.For<INomenclatureRepository>(), Substitute.For<IEdoSettings>(), Substitute.For<ITrueMarkApiClient>());
			var trueMarkCodeRepository = _trueMarkCodeRepository;
			trueMarkCodeRepository
				.GetGroupCode(Arg.Any<int>(), Arg.Any<CancellationToken>())
				.Returns(callInfo => Task.FromResult(
					_groupCodeRepository.Data.FirstOrDefault(x => x.Id == (int)callInfo[0])));
			UseGroupCodesInActiveDocuments(trueMarkCodeRepository);
			var bus = Substitute.For<IBus>();
			var trueMarkCodeService = _trueMarkCodeHierarchyService;
			var edoCancellationService = new EdoCancellationService(
				Substitute.For<ILogger<EdoCancellationService>>(),
				unitOfWork,
				Substitute.For<IEdoCancellationValidator>(),
				edoProblemRegistrar,
				trueMarkCodeService,
				Substitute.For<TransactionalOutbox.MassTransit.IUnitOfWorkOutbox<IBus>>(),
				Substitute.For<IEdoRepository>(),
				Substitute.For<IEdoSettings>());
			_trueMarkCodesPool = Substitute.For<ReceiptTrueMarkCodesPool>(unitOfWork);
			var saveCodesService = new SaveCodesService(
				Substitute.For<ILogger<SaveCodesService>>(),
				_trueMarkCodesPool);

			_resaleReceiptEdoTaskHandler = new ResaleReceiptEdoTaskHandler(
				Substitute.For<ILogger<ResaleReceiptEdoTaskHandler>>(), unitOfWork, edoTaskValidator,
				edoTaskTrueMarkCodeCheckerFactory, transferRequestCreator,
				localCodesValidator, localCodesValidator, edoReceiptSettings,
				Substitute.For<IEdoOrderContactProvider>(), saveCodesService,
				Substitute.For<IOrganizationSettings>(), trueMarkCodeRepository, bus, edoCancellationService, trueMarkCodeService);

			return new ForOwnNeedsReceiptEdoTaskHandler(
				logger,
				unitOfWork,
				edoTaskValidator,
				edoProblemRegistrar,
				edoTaskTrueMarkCodeCheckerFactory,
				transferRequestCreator,
				edoRepository,
				edoReceiptSettings,
				localCodesValidator,
				_trueMarkCodesPool,
				_codesPoolProvider,
				trueMarkCodeRepository,
				productCodeRepository ?? Substitute.For<IGenericRepository<TrueMarkProductCode>>(),
				Substitute.For<IGenericRepository<GtinEntity>>(),
				Substitute.For<IEdoOrderContactProvider>(),
				saveCodesService,
				Substitute.For<IOrganizationSettings>(),
				bus,
				edoCancellationService,
				trueMarkCodeService);
		}

		private EdoTaskValidator CreateEdoTaskValidatorFixture(IUnitOfWorkFactory unitOfWorkFactory, EdoProblemRegistrar edoProblemRegistrar)
		{
			var logger = Substitute.For<ILogger<EdoTaskValidator>>();
			var edoTaskValidatorsProvider = CreateEdoTaskValidatorsProviderFixture(CreateEdoTaskValidatorsPersisterFixture(unitOfWorkFactory));
			var serviceProvider = Substitute.For<IServiceProvider>();

			return new EdoTaskValidator(logger, edoTaskValidatorsProvider, serviceProvider, edoProblemRegistrar);
		}

		private EdoProblemRegistrar CreateEdoProblemRegistrarFixture(IUnitOfWork unitOfWork, IUnitOfWorkFactory unitOfWorkFactory)
		{
			var customSourcesPersister = CreateEdoTaskCustomSourcesPersisterFixture(unitOfWorkFactory);

			var exceptionSourcesPersister = CreateEdoTaskExceptionSourcesPersisterFixture(unitOfWorkFactory);

			return new EdoProblemRegistrar(unitOfWork, unitOfWorkFactory, customSourcesPersister, exceptionSourcesPersister,
				Substitute.For<INotificationPublisher<EdoNotificationMessage>>());
		}

		private EdoTaskCustomSourcesPersister CreateEdoTaskCustomSourcesPersisterFixture(IUnitOfWorkFactory unitOfWorkFactory)
		{
			return new EdoTaskCustomSourcesPersister(unitOfWorkFactory, Enumerable.Empty<EdoTaskProblemCustomSource>());
		}

		private EdoTaskExceptionSourcesPersister CreateEdoTaskExceptionSourcesPersisterFixture(IUnitOfWorkFactory unitOfWorkFactory)
		{
			return new EdoTaskExceptionSourcesPersister(unitOfWorkFactory, Enumerable.Empty<EdoTaskProblemExceptionSource>());
		}

		private EdoTaskValidatorsProvider CreateEdoTaskValidatorsProviderFixture(EdoTaskValidatorsPersister edoTaskValidatorsPersister)
		{
			return new EdoTaskValidatorsProvider(edoTaskValidatorsPersister);
		}

		private EdoTaskValidatorsPersister CreateEdoTaskValidatorsPersisterFixture(IUnitOfWorkFactory unitOfWorkFactory)
		{
			return new EdoTaskValidatorsPersister(unitOfWorkFactory, Enumerable.Empty<IEdoTaskValidator>());
		}

		private TransferRequestCreator CreateTransferRequestCreatorFixture(IEdoRepository edoRepository)
		{
			return new TransferRequestCreator(edoRepository);
		}

		private TrueMarkTaskCodesValidator CreateTrueMarkTaskCodesValidatorFixture(IEdoRepository edoRepository, INomenclatureRepository nomenclatureRepository, IEdoSettings edoSettings, ITrueMarkApiClient trueMarkApiClient)
		{
			return new TrueMarkTaskCodesValidator(edoRepository, nomenclatureRepository, edoSettings, trueMarkApiClient);
		}

		private TrueMarkCodesPool CreateTrueMarkCodesPoolFixture(IUnitOfWork unitOfWork)
		{
			return new TrueMarkCodesPoolFixture(unitOfWork);
		}

		[Fact]
		public void CheckProductCodesForDuplicatesAndUpdateIfNeed_ShouldUpdateProductCode_WhenDuplicatesExist()
		{
			// Arrange
			var productCodes = new List<TrueMarkProductCode>
			{
				new RouteListItemTrueMarkProductCode { Id = 1, SourceCode = new TrueMarkIdentificationCode { Id = 11 }, ResultCode = new TrueMarkIdentificationCode{Id = 11 } },
				new RouteListItemTrueMarkProductCode { Id = 2, SourceCode = new TrueMarkIdentificationCode{ Id = 11 } },
				new RouteListItemTrueMarkProductCode { Id = 3, SourceCode = new TrueMarkIdentificationCode{ Id = 12 }, ResultCode = new TrueMarkIdentificationCode{Id = 11 } }
			};

			var mockGroupCodeRepository = Substitute.For<IGenericRepository<TrueMarkGroupCode>>();
			var mockProductCodeRepository = Substitute.For<IGenericRepository<TrueMarkProductCode>>();
			
			mockProductCodeRepository
				.Get(Arg.Any<IUnitOfWork>(), Arg.Any<Expression<Func<TrueMarkProductCode, bool>>>(), Arg.Any<int>())
				.Returns(new List<TrueMarkProductCode>()
				{
					new RouteListItemTrueMarkProductCode { Id = 11, SourceCode = new TrueMarkIdentificationCode { Id = 10 }, ResultCode = new TrueMarkIdentificationCode{ Id = 11 } },
					new RouteListItemTrueMarkProductCode { Id = 12, SourceCode = new TrueMarkIdentificationCode{ Id = 10 }, ResultCode = new TrueMarkIdentificationCode{ Id = 12 } },
					new RouteListItemTrueMarkProductCode { Id = 13, SourceCode = new TrueMarkIdentificationCode{ Id = 13 }, ResultCode = new TrueMarkIdentificationCode{ Id = 11 } }
				});


			var handler = CreateForOwnNeedsReceiptEdoTaskHandlerFixture(mockGroupCodeRepository, mockProductCodeRepository);

			// Act
			handler.CheckProductCodesForDuplicatesAndUpdateIfNeed(productCodes);

			// Assert
			Assert.Equal(SourceProductCodeStatus.Problem, productCodes[0].SourceCodeStatus);
			Assert.Equal(ProductCodeProblem.Duplicate, productCodes[0].Problem);
			Assert.Equal(2, productCodes[0].DuplicatesCount);
			Assert.Null(productCodes[0].ResultCode);

			Assert.Equal(SourceProductCodeStatus.Problem, productCodes[1].SourceCodeStatus);
			Assert.Equal(ProductCodeProblem.Duplicate, productCodes[1].Problem);
			Assert.Equal(2, productCodes[1].DuplicatesCount);
			Assert.Null(productCodes[1].ResultCode);

			Assert.Equal(SourceProductCodeStatus.Problem, productCodes[2].SourceCodeStatus);
			Assert.Equal(ProductCodeProblem.Duplicate, productCodes[2].Problem);
			Assert.Equal(1, productCodes[2].DuplicatesCount);
			Assert.Null(productCodes[2].ResultCode);
		}

		[Fact]
		public void CheckProductCodesForDuplicatesAndUpdateIfNeed_ShouldNotUpdateProductCode_WhenNoDuplicatesExist()
		{
			// Arrange
			var productCodes = new List<TrueMarkProductCode>
			{
				new RouteListItemTrueMarkProductCode { Id = 1, SourceCode = new TrueMarkIdentificationCode { Id = 10 }, ResultCode = new TrueMarkIdentificationCode{Id = 11} },
				new RouteListItemTrueMarkProductCode { Id = 2, SourceCode = new TrueMarkIdentificationCode { Id = 12 } },
				new RouteListItemTrueMarkProductCode { Id = 3, SourceCode = new TrueMarkIdentificationCode{ Id = 13 }, ResultCode = new TrueMarkIdentificationCode{Id = 13 } },
			};

			var mockGroupCodeRepository = Substitute.For<IGenericRepository<TrueMarkGroupCode>>();
			var mockProductCodeRepository = Substitute.For<IGenericRepository<TrueMarkProductCode>>();

			mockProductCodeRepository
				.Get(Arg.Any<IUnitOfWork>(), Arg.Any<Expression<Func<TrueMarkProductCode, bool>>>(), Arg.Any<int>())
				.Returns(new List<TrueMarkProductCode>()
				{
					new RouteListItemTrueMarkProductCode { Id = 1, SourceCode = new TrueMarkIdentificationCode { Id = 10 }, ResultCode = new TrueMarkIdentificationCode{Id = 11} },
					new RouteListItemTrueMarkProductCode { Id = 12, SourceCode = new TrueMarkIdentificationCode{ Id = 10 }, ResultCode = new TrueMarkIdentificationCode{ Id = 14 } },
					new RouteListItemTrueMarkProductCode { Id = 13, SourceCode = new TrueMarkIdentificationCode{ Id = 13 }, ResultCode = new TrueMarkIdentificationCode{ Id = 15 } }
				});

			var handler = CreateForOwnNeedsReceiptEdoTaskHandlerFixture(mockGroupCodeRepository, mockProductCodeRepository);

			// Act
			handler.CheckProductCodesForDuplicatesAndUpdateIfNeed(productCodes);

			// Assert
			Assert.Equal(SourceProductCodeStatus.New, productCodes[0].SourceCodeStatus);
			Assert.Equal(ProductCodeProblem.None, productCodes[0].Problem);
			Assert.Equal(0, productCodes[0].DuplicatesCount);
			Assert.NotNull(productCodes[0].ResultCode);

			Assert.Equal(SourceProductCodeStatus.New, productCodes[1].SourceCodeStatus);
			Assert.Equal(ProductCodeProblem.None, productCodes[1].Problem);
			Assert.Equal(0, productCodes[1].DuplicatesCount);
			Assert.Null(productCodes[1].ResultCode);

			Assert.Equal(SourceProductCodeStatus.New, productCodes[2].SourceCodeStatus);
			Assert.Equal(ProductCodeProblem.None, productCodes[2].Problem);
			Assert.Equal(0, productCodes[2].DuplicatesCount);
			Assert.NotNull(productCodes[2].ResultCode);
		}

		[Fact]
		public void GetProductCodesWithoutConsolidatedIdentificationCodes_ShouldReturnProductCodes_WhichNotContainsConsolidatedIdentificationCodes()
		{
			// Arrange
			var edoTaskItems = new List<EdoTaskItem>
			{
				new()
				{
					ProductCode = new RouteListItemTrueMarkProductCode
					{
						SourceCode = new TrueMarkIdentificationCode { ParentGroupCodeId = 1 },
						ResultCode = new TrueMarkIdentificationCode { ParentGroupCodeId = 2 }
					}
				},
				new()
				{
					ProductCode = new RouteListItemTrueMarkProductCode
					{
						SourceCode = new TrueMarkIdentificationCode { ParentGroupCodeId = null, ParentTransportCodeId = null },
						ResultCode = new TrueMarkIdentificationCode { ParentGroupCodeId = null, ParentTransportCodeId = null }
					}
				},
				new()
				{
					ProductCode = new RouteListItemTrueMarkProductCode
					{
						SourceCode = new TrueMarkIdentificationCode { ParentGroupCodeId = null, ParentTransportCodeId = null },
						ResultCode = new TrueMarkIdentificationCode { ParentGroupCodeId = 3 }
					}
				},
				new()
				{
					ProductCode = new RouteListItemTrueMarkProductCode
					{
						SourceCode = new TrueMarkIdentificationCode { ParentGroupCodeId = null, ParentTransportCodeId = null },
						ResultCode = null
					}
				},
				new()
				{
					ProductCode = new RouteListItemTrueMarkProductCode
					{
						SourceCode = new TrueMarkIdentificationCode { ParentTransportCodeId = 3 },
						ResultCode = null
					}
				},
				new()
				{
					ProductCode = new RouteListItemTrueMarkProductCode
					{
						SourceCode = new TrueMarkIdentificationCode { ParentGroupCodeId = null, ParentTransportCodeId = null },
						ResultCode = new TrueMarkIdentificationCode { ParentTransportCodeId = 3 }
					}
				},
			};

			// Act
			var result = _forOwnNeedsReceiptEdoTaskHandler.GetProductCodesWithoutConsolidatedIdentificationCodes(edoTaskItems);

			// Assert
			Assert.Equal(2, result.Count);
			Assert.Contains(result, x => x.Id == edoTaskItems[1].ProductCode.Id);
			Assert.Contains(result, x => x.Id == edoTaskItems[3].ProductCode.Id);
		}
	}
}
