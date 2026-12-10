using Edo.Common;
using Edo.Common.Aggregation;
using Edo.Common.Services;
using Edo.Contracts.Messages.Events;
using Edo.Documents;
using Edo.Documents.Services;
using Edo.Problems;
using Edo.Problems.Custom;
using Edo.Problems.Exception;
using Edo.Problems.Validation.Sources;
using EdoNotifications.Application.Factories;
using EdoNotifications.Contracts;
using MassTransit;
using Microsoft.Extensions.Logging;
using Notifications.Infrastructure;
using NSubstitute;
using QS.DomainModel.UoW;
using Receipt.Dispatcher.Tests.Fixtures;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TrueMark.Codes.Pool;
using TrueMark.Contracts;
using TrueMark.Contracts.Responses;
using TrueMarkApi.Client;
using Vodovoz.Core.Data.Repositories;
using Vodovoz.Core.Domain.Cash;
using Vodovoz.Core.Domain.Clients;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.Edo.Upd;
using Vodovoz.Core.Domain.Goods;
using Vodovoz.Core.Domain.Organizations;
using Vodovoz.Core.Domain.Results;
using Vodovoz.Core.Domain.TrueMark;
using Vodovoz.Core.Domain.TrueMark.TrueMarkProductCodes;
using Xunit;

namespace Receipt.Dispatcher.Tests
{
	public class UpdKituDistributionRegressionTests
	{
		[Theory]
		[InlineData(4, 4)]
		[InlineData(4, 3)]
		[InlineData(100, 100)]
		[InlineData(100, 47)]
		public async Task DirectBottlesPreserveTransportOnlyForCompleteShipment(int total, int shipped)
		{
			var f = new Scenario(0, total, Enumerable.Range(1, shipped), true);
			await f.Builder.BuildForOwnNeedUpdDocumentAsync(f.Task, Array.Empty<int>(), default);
			Assert.All(f.Bottles, x => Assert.Equal(f.Transport.Id, x.ParentTransportCodeId));
			await f.Service.DetachIncompleteTransportCodesAsync(f.Task, Array.Empty<int>(), default);
			Assert.Equal(shipped, f.Codes.Sum(x => x.Quantity));
			Assert.Equal(shipped, f.Codes.Count(x => x.IndividualCode != null));
			Assert.All(f.Bottles, x => Assert.Equal(shipped == total ? (int?)f.Transport.Id : null, x.ParentTransportCodeId));
		}

		[Theory]
		[InlineData(0, 4, 4)]
		[InlineData(0, 4, 3)]
		[InlineData(1, 2, 4)]
		[InlineData(1, 2, 3)]
		[InlineData(2, 1, 5)]
		public async Task CompleteRootTransportCodeIdsMatchTransportsKeptByDetach(int groupsCount, int bottlesCount, int shipped)
		{
			var f = new Scenario(groupsCount, bottlesCount, Enumerable.Range(1, shipped), true);
			await f.Builder.BuildForOwnNeedUpdDocumentAsync(f.Task, Array.Empty<int>(), default);

			var completeRootTransportCodeIds = f.Service.GetCompleteRootTransportCodeIds(f.Task);
			await f.Service.DetachIncompleteTransportCodesAsync(f.Task, Array.Empty<int>(), default);

			var transportKept = f.Groups.Any(x => x.ParentTransportCodeId == f.Transport.Id)
				|| f.Bottles.Any(x => x.ParentTransportCodeId == f.Transport.Id);
			Assert.Equal(transportKept ? new[] { f.Transport.Id } : new int[0], completeRootTransportCodeIds);
			Assert.Equal(shipped == groupsCount * 2 + bottlesCount, transportKept);
		}

		[Theory]
		[InlineData(100, true)]
		[InlineData(48, true)]
		[InlineData(47, true)]
		[InlineData(47, false)]
		public async Task HundredBottlesInFiftyGroups(int shipped, bool hasCheckCode)
		{
			var f = new Scenario(50, 0, Enumerable.Range(1, shipped), hasCheckCode);
			f.UseReplacement(f.Bottles[47]);
			await f.BuildAndDetach();
			Assert.Equal(shipped, f.Codes.Sum(x => x.Quantity));
			Assert.Equal(shipped / 2, f.Codes.Count(x => x.GroupCode != null));
			Assert.Equal(shipped % 2, f.Codes.Count(x => x.IndividualCode != null));
			Assert.All(f.Groups, g => Assert.Equal(shipped == 100 ? (int?)f.Transport.Id : null, g.ParentTransportCodeId));
			Assert.All(f.Bottles, w => Assert.Null(w.ParentTransportCodeId));
			foreach(var group in f.Groups)
			{
				var members = f.Bottles.Skip((group.Id - 1) * 2).Take(2);
				Assert.All(members, w => Assert.Equal(shipped == 47 && group.Id == 24 ? null : (int?)group.Id, w.ParentGroupCodeId));
			}
			if(shipped == 47)
			{
				var unit = Assert.Single(f.Codes.Where(x => x.IndividualCode != null));
				Assert.Same(f.Bottles[hasCheckCode ? 46 : 47], unit.IndividualCode);
				Assert.Null(unit.IndividualCode.ParentGroupCodeId);
				Assert.Null(unit.IndividualCode.ParentTransportCodeId);
				Assert.Equal(1, unit.Quantity);
			}
		}

		[Fact]
		public async Task HundredTaskCodesForFortySevenBottlesAreRejectedBeforeDistribution()
		{
			var f = new Scenario(50, 0, Enumerable.Range(1, 100), true);
			((OrderItemEntityFixture)f.Task.FormalEdoRequest.Order.OrderItems.Single()).SetActualCount(47);
			var services = Substitute.For<IServiceProvider>();
			var factory = new EdoNotificationMessageFactory();
			services.GetService(typeof(IEdoNotificationMessageFactory)).Returns(factory);
			var validator = new ExcessCodesEdoValidator();
			Assert.True(validator.IsApplicable(f.Task));
			var result = await validator.ValidateAsync(f.Task, services, default);
			Assert.False(result.IsValid);
			Assert.NotNull(result.Notification);
			Assert.Null(f.Task.Upd);
			Assert.All(f.Groups, g => Assert.Equal(f.Transport.Id, g.ParentTransportCodeId));
		}

		[Theory]
		[InlineData(4)]
		[InlineData(2)]
		public async Task CompleteGroupsRemainGrouped(int shipped)
		{
			var f = new Scenario(2, 0, Enumerable.Range(1, shipped), true);
			await f.BuildAndDetach();
			Assert.Equal(shipped / 2, f.Codes.Count(x => x.GroupCode != null));
			Assert.Equal(shipped, f.Codes.Sum(x => x.Quantity));
			Assert.All(f.Groups, x => Assert.Equal(shipped == 4 ? (int?)f.Transport.Id : null, x.ParentTransportCodeId));
			Assert.All(f.Groups, g => Assert.All(g.InnerIdentificationCodes, w => Assert.Equal(g.Id, w.ParentGroupCodeId)));
		}

		[Theory]
		[InlineData(true, false)]
		[InlineData(false, false)]
		[InlineData(false, true)]
		public async Task PartialGroupWithCompleteSibling(bool hasCheckCode, bool replacementFromOtherGroup)
		{
			var f = new Scenario(3, 0, new[] { 1, 3, 4 }, hasCheckCode);
			var replacement = f.Bottles[replacementFromOtherGroup ? 4 : 1];
			f.UseReplacement(replacement);
			await f.BuildAndDetach();
			Assert.Equal(3, f.Codes.Sum(x => x.Quantity));
			Assert.Same(f.Groups[1], Assert.Single(f.Codes.Where(x => x.GroupCode != null)).GroupCode);
			var unit = Assert.Single(f.Codes.Where(x => x.IndividualCode != null)).IndividualCode;
			Assert.Same(hasCheckCode ? f.Bottles[0] : replacement, unit);
			Assert.Null(unit.ParentGroupCodeId);
			Assert.Null(unit.ParentTransportCodeId);
			Assert.All(f.Groups[1].InnerIdentificationCodes, w => Assert.Equal(f.Groups[1].Id, w.ParentGroupCodeId));
			Assert.All(f.Groups, g => Assert.Null(g.ParentTransportCodeId));
			Assert.All(f.Groups[(hasCheckCode || !replacementFromOtherGroup) ? 0 : 2].InnerIdentificationCodes,
				w => Assert.Null(w.ParentGroupCodeId));
		}

		[Theory]
		[InlineData(4)]
		[InlineData(3)]
		public async Task MixedTransportPreservesFullGroupsAndCompleteTransport(int shipped)
		{
			var f = new Scenario(1, 2, Enumerable.Range(1, shipped), true);
			await f.BuildAndDetach();
			Assert.Single(f.Codes.Where(x => x.GroupCode != null));
			Assert.Equal(shipped - 2, f.Codes.Count(x => x.IndividualCode != null));
			Assert.Equal(shipped, f.Codes.Sum(x => x.Quantity));
			Assert.Equal(shipped == 4 ? (int?)f.Transport.Id : null, f.Groups[0].ParentTransportCodeId);
			Assert.All(f.Bottles.Skip(2), w => Assert.Equal(shipped == 4 ? (int?)f.Transport.Id : null, w.ParentTransportCodeId));
			Assert.All(f.Groups[0].InnerIdentificationCodes, w => Assert.Equal(f.Groups[0].Id, w.ParentGroupCodeId));
		}

		[Fact]
		public async Task Order105From108Uses52GroupsAndOneReplacement()
		{
			var f = new Scenario(54, 0, Enumerable.Range(4, 105), false);
			f.UseReplacement(f.Bottles[0]);
			await f.BuildAndDetach();
			Assert.Equal(105, f.Codes.Sum(x => x.Quantity));
			Assert.Equal(52, f.Codes.Count(x => x.GroupCode != null));
			Assert.All(f.Codes.Where(x => x.GroupCode != null), c =>
			{
				Assert.Equal(2, c.Quantity);
				Assert.Equal(2, f.Bottles.Count(w => w.ParentGroupCodeId == c.GroupCode.Id));
			});
			var unit = Assert.Single(f.Codes.Where(x => x.IndividualCode != null)).IndividualCode;
			Assert.Same(f.Bottles[0], unit);
			Assert.Null(unit.ParentGroupCodeId);
			Assert.Null(unit.ParentTransportCodeId);
			Assert.All(f.Groups, g => Assert.Null(g.ParentTransportCodeId));
		}

		[Fact]
		public async Task GroupInActiveDocumentOfAnotherTask_BottlesReplacedFromPool_LinksKept()
		{
			var f = new Scenario(2, 0, Enumerable.Range(1, 4), true);
			var poolCodes = new[] { f.NewPoolCode(true), f.NewPoolCode(true) };
			f.UseReplacements(poolCodes);
			f.UseGroupsInActiveDocuments(77, f.Groups[0]);
			await f.BuildAndDetach();
			Assert.Equal(4, f.Codes.Sum(x => x.Quantity));
			Assert.Same(f.Groups[1], Assert.Single(f.Codes.Where(x => x.GroupCode != null)).GroupCode);
			Assert.Equal(
				poolCodes.Select(x => x.Id).OrderBy(x => x),
				f.Codes.Where(x => x.IndividualCode != null).Select(x => x.IndividualCode.Id).OrderBy(x => x));
			Assert.All(f.Groups[0].InnerIdentificationCodes, w => Assert.Equal(f.Groups[0].Id, w.ParentGroupCodeId));
			Assert.False(f.IsDeleted(f.Groups[0]));
			Assert.All(f.Groups, g => Assert.Null(g.ParentTransportCodeId));
		}

		[Fact]
		public async Task RebuildOfOwnTaskExcludesOnlyDocumentsOfOtherTasks()
		{
			var f = new Scenario(2, 0, Enumerable.Range(1, 4), true);
			f.Task.Id = 10;
			await f.BuildAndDetach();
			await f.Repository.Received(1).GetGroupCodesInActiveEdoDocumentsAsync(
				Arg.Is<IEnumerable<int>>(x => x.OrderBy(id => id).SequenceEqual(new[] { 1, 2 })),
				10,
				Arg.Any<CancellationToken>());
			Assert.Equal(2, f.Codes.Count(x => x.GroupCode != null));
		}

		[Fact]
		public async Task R10_1_GroupWithTaskBottleOfOtherOrder_GoesAsBottles_BottleReplacedFromPool_LinksRemoved()
		{
			var f = new Scenario(2, 0, Enumerable.Range(1, 4), true);
			var busyBottle = f.Bottles[0];
			var poolCode = f.NewPoolCode(true);
			f.UseInOtherOrder(busyBottle);
			f.UseReplacements(poolCode);

			await f.BuildAndDetach();

			Assert.Equal(4, f.Codes.Sum(x => x.Quantity));
			Assert.Same(f.Groups[1], Assert.Single(f.Codes.Where(x => x.GroupCode != null)).GroupCode);
			Assert.Equal(
				new[] { f.Bottles[1].Id, poolCode.Id }.OrderBy(x => x),
				f.Codes.Where(x => x.IndividualCode != null).Select(x => x.IndividualCode.Id).OrderBy(x => x));
			var busyProductCode = f.Task.Items.Single(x => x.ProductCode.SourceCode == busyBottle).ProductCode;
			Assert.Same(poolCode, busyProductCode.ResultCode);
			Assert.Equal(ProductCodeProblem.Duplicate, busyProductCode.Problem);
			Assert.Equal(SourceProductCodeStatus.Changed, busyProductCode.SourceCodeStatus);
			Assert.All(f.Groups[0].InnerIdentificationCodes, w => Assert.Null(w.ParentGroupCodeId));
			Assert.All(f.Groups[1].InnerIdentificationCodes, w => Assert.Equal(f.Groups[1].Id, w.ParentGroupCodeId));
			Assert.All(f.Groups, g => Assert.Null(g.ParentTransportCodeId));
		}

		[Fact]
		public async Task R10_5_PalletWithBottleOfOtherOrderOutsideTask_GroupsWhole_PalletLinksRemovedBeforeSending()
		{
			var f = new Scenario(2, 1, Enumerable.Range(1, 4), true);
			var busyBottle = f.Bottles[4];
			f.UseInOtherOrder(busyBottle);

			await f.Builder.BuildForOwnNeedUpdDocumentAsync(f.Task, Array.Empty<int>(), default);

			Assert.Equal(2, f.Codes.Count(x => x.GroupCode != null));
			Assert.All(f.Groups, g => Assert.Null(g.ParentTransportCodeId));
			Assert.Null(busyBottle.ParentTransportCodeId);
			Assert.All(f.Groups, g => Assert.All(g.InnerIdentificationCodes, w => Assert.Equal(g.Id, w.ParentGroupCodeId)));
		}

		[Fact]
		public async Task R10_14_PalletOfBottlesWithBottleOfOtherOrder_TaskBottlesLoseLinkWithPallet()
		{
			var f = new Scenario(0, 4, Enumerable.Range(1, 3), true);
			f.UseInOtherOrder(f.Bottles[3]);

			await f.Builder.BuildForOwnNeedUpdDocumentAsync(f.Task, Array.Empty<int>(), default);

			Assert.Equal(3, f.Codes.Count(x => x.IndividualCode != null));
			Assert.All(f.Bottles, x => Assert.Null(x.ParentTransportCodeId));
		}

		[Fact]
		public async Task R10_8_BottleUsedInOwnOrder_GroupGoesWhole()
		{
			var f = new Scenario(2, 0, Enumerable.Range(1, 4), true);
			f.UseInOtherOrder(f.Bottles[0], f.Task.FormalEdoRequest.Order.Id);

			await f.BuildAndDetach();

			Assert.Equal(2, f.Codes.Count(x => x.GroupCode != null));
			Assert.All(f.Task.Items, x => Assert.Equal(ProductCodeProblem.None, x.ProductCode.Problem));
		}

		[Fact]
		public async Task R10_16_BusyGroupBottlesWithoutCheckCode_ReplacedFromPool()
		{
			var f = new Scenario(2, 0, Enumerable.Range(1, 4), false);
			var poolCodes = new[] { f.NewPoolCode(true), f.NewPoolCode(true) };
			f.UseInOtherOrder(f.Bottles[1]);
			f.UseReplacements(poolCodes);

			await f.BuildAndDetach();

			Assert.Same(f.Groups[1], Assert.Single(f.Codes.Where(x => x.GroupCode != null)).GroupCode);
			Assert.Equal(
				poolCodes.Select(x => x.Id).OrderBy(x => x),
				f.Codes.Where(x => x.IndividualCode != null).Select(x => x.IndividualCode.Id).OrderBy(x => x));
			Assert.All(f.Groups[0].InnerIdentificationCodes, w => Assert.Null(w.ParentGroupCodeId));
		}

		[Fact]
		public async Task R10_16_BottleReplacedFromPoolEarlier_NotReplacedAgain()
		{
			var f = new Scenario(1, 0, Enumerable.Range(1, 2), true);
			var busyBottle = f.Bottles[0];
			var poolCode = f.NewPoolCode(true);
			var replacedProductCode = f.Task.Items.Single(x => x.ProductCode.SourceCode == busyBottle).ProductCode;
			replacedProductCode.ResultCode = poolCode;
			replacedProductCode.SourceCodeStatus = SourceProductCodeStatus.Changed;
			f.UseInOtherOrder(busyBottle);

			await f.BuildAndDetach();

			Assert.Empty(f.Codes.Where(x => x.GroupCode != null));
			Assert.Contains(f.Codes, x => x.IndividualCode == poolCode);
			Assert.Same(poolCode, replacedProductCode.ResultCode);
			Assert.Equal(ProductCodeProblem.None, replacedProductCode.Problem);
		}

		[Fact]
		public async Task R10_16_GroupLinksRemovedEarlier_BottlesWithoutCheckCodeGoWithOwnCodes()
		{
			var f = new Scenario(1, 0, Enumerable.Range(1, 2), false);
			foreach(var bottle in f.Groups[0].InnerIdentificationCodes.ToArray())
			{
				f.Groups[0].RemoveCode(bottle);
				bottle.ParentGroupCodeId = null;
			}

			await f.BuildAndDetach();

			Assert.Equal(
				new[] { f.Bottles[0], f.Bottles[1] },
				f.Codes.Where(x => x.IndividualCode != null).Select(x => x.IndividualCode));
		}

		[Fact]
		public async Task R1_4b_ExcludedGroup_NotWhole_BottlesReplacedFromPool_LinksKept()
		{
			var f = new Scenario(2, 0, Enumerable.Range(1, 4), true);
			var poolCodes = new[] { f.NewPoolCode(true), f.NewPoolCode(true) };
			f.UseReplacements(poolCodes);

			await f.Builder.BuildForOwnNeedUpdDocumentAsync(f.Task, new[] { f.Groups[0].Id }, default);

			Assert.Same(f.Groups[1], Assert.Single(f.Codes.Where(x => x.GroupCode != null)).GroupCode);
			Assert.Equal(
				poolCodes.Select(x => x.Id).OrderBy(x => x),
				f.Codes.Where(x => x.IndividualCode != null).Select(x => x.IndividualCode.Id).OrderBy(x => x));
			Assert.Equal(f.Groups[0].Id, f.Bottles[0].ParentGroupCodeId);
			Assert.Equal(f.Groups[0].Id, f.Bottles[1].ParentGroupCodeId);
		}

		[Fact]
		public async Task R1_4b_GroupWithoutAnswer_FullOrderQuantity_LinksKept()
		{
			var f = new Scenario(2, 0, Enumerable.Range(1, 4), true);
			var poolCodes = new[] { f.NewPoolCode(true), f.NewPoolCode(true) };
			f.UseReplacements(poolCodes);
			f.UseTrueMarkAnswers(
				(f.Groups[1], ProductInstanceStatusEnum.Introduced),
				(f.Transport, ProductInstanceStatusEnum.Introduced));

			await f.HandleNewAsync();

			Assert.False(f.IsDeleted(f.Groups[0]));
			Assert.All(f.Groups[0].InnerIdentificationCodes, w => Assert.Equal(f.Groups[0].Id, w.ParentGroupCodeId));
			Assert.Equal(new[] { f.Bottles[0], f.Bottles[1] }, f.Groups[0].InnerIdentificationCodes);
			Assert.Same(f.Groups[1], Assert.Single(f.Codes.Where(x => x.GroupCode != null)).GroupCode);
			Assert.Equal(
				poolCodes.Select(x => x.Id).OrderBy(x => x),
				f.Codes.Where(x => x.IndividualCode != null).Select(x => x.IndividualCode.Id).OrderBy(x => x));
			Assert.Equal(DocumentEdoTaskStage.Sending, f.Task.Stage);
		}

		[Fact]
		public async Task R1_4d_CompletePalletToDetach_LinksRemovedBeforeSending_GroupsWhole()
		{
			var f = new Scenario(2, 0, Enumerable.Range(1, 4), true);
			await f.Builder.BuildForOwnNeedUpdDocumentAsync(f.Task, Array.Empty<int>(), default);
			Assert.Equal(new[] { f.Transport.Id }, f.Service.GetCompleteRootTransportCodeIds(f.Task));

			await f.Service.DetachIncompleteTransportCodesAsync(f.Task, new[] { f.Transport.Id }, default);

			Assert.Equal(2, f.Codes.Count(x => x.GroupCode != null));
			Assert.All(f.Groups, g => Assert.Null(g.ParentTransportCodeId));
			Assert.All(f.Groups, g => Assert.All(g.InnerIdentificationCodes, w => Assert.Equal(g.Id, w.ParentGroupCodeId)));
		}

		[Fact]
		public async Task R1_4a_UnfitGroupDeleted_BottlesWithoutCheckCodeGoWithOwnCodes()
		{
			var f = new Scenario(1, 0, Enumerable.Range(1, 2), false);

			var applyResult = await f.ReconcileAndApplyAsync(
				(f.Groups[0], ProductInstanceStatusEnum.Disaggregated),
				(f.Transport, ProductInstanceStatusEnum.Introduced));
			await f.Builder.BuildForOwnNeedUpdDocumentAsync(f.Task, applyResult.ExcludedGroupCodeIds, default);

			Assert.True(f.IsDeleted(f.Groups[0]));
			Assert.Empty(f.Codes.Where(x => x.GroupCode != null));
			Assert.Equal(
				new[] { f.Bottles[0], f.Bottles[1] },
				f.Codes.Where(x => x.IndividualCode != null).Select(x => x.IndividualCode));
		}

		[Fact]
		public async Task R1_1_UnfitPalletDeleted_GroupsWholeWithoutPallet()
		{
			var f = new Scenario(2, 0, Enumerable.Range(1, 4), true);

			var applyResult = await f.ReconcileAndApplyAsync(
				(f.Groups[0], ProductInstanceStatusEnum.Introduced),
				(f.Groups[1], ProductInstanceStatusEnum.Introduced),
				(f.Transport, ProductInstanceStatusEnum.Disaggregated));
			await f.Builder.BuildForOwnNeedUpdDocumentAsync(f.Task, applyResult.ExcludedGroupCodeIds, default);
			await f.Service.DetachIncompleteTransportCodesAsync(f.Task, applyResult.RootTransportCodeIdsToDetach, default);

			Assert.True(f.IsDeleted(f.Transport));
			Assert.Equal(2, f.Codes.Count(x => x.GroupCode != null));
			Assert.All(f.Groups, g => Assert.Null(g.ParentTransportCodeId));
			Assert.Empty(f.Service.GetCompleteRootTransportCodeIds(f.Task));
		}

		[Fact]
		public async Task R1_4a_UnfitPartialGroupDeletedBeforeBuild_BottleGoesWithOwnCode()
		{
			var f = new Scenario(1, 0, new[] { 1 }, false);
			f.UseReplacements(f.NewPoolCode(true));
			f.UseTrueMarkAnswers(
				(f.Groups[0], ProductInstanceStatusEnum.Disaggregated),
				(f.Transport, ProductInstanceStatusEnum.Introduced));

			await f.HandleNewAsync();

			Assert.True(f.IsDeleted(f.Groups[0]));
			Assert.Same(f.Bottles[0], Assert.Single(f.Codes).IndividualCode);
			Assert.Same(f.Bottles[0], f.Task.Items.Single().ProductCode.ResultCode);
			await f.Validator.Received(1).ValidateAsync(
				Arg.Any<OrderEdoTask>(), Arg.Any<EdoTaskItemTrueMarkStatusProvider>(), Arg.Any<CancellationToken>());
			await f.PoolCodeProvider.DidNotReceive().TakeValidCodesBatchAsync(
				Arg.Any<ITrueMarkCodesPool>(), Arg.Any<IDictionary<string, int>>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
			await f.Pool.DidNotReceive().PutCodeAsync(Arg.Any<int>(), Arg.Any<CancellationToken>());
		}

		[Fact]
		public async Task R2_R10_UnfitGroupWithBottleOfOtherOrder_DeletedBeforeBuild_BottleWithoutCheckCodeGoesWithOwnCode()
		{
			var f = new Scenario(2, 0, Enumerable.Range(1, 4), false);
			var busyBottle = f.Bottles[0];
			var poolCode = f.NewPoolCode(true);
			f.UseInOtherOrder(busyBottle);
			f.UseReplacements(poolCode);
			f.UseTrueMarkAnswers(
				(f.Groups[0], ProductInstanceStatusEnum.Disaggregated),
				(f.Groups[1], ProductInstanceStatusEnum.Introduced),
				(f.Transport, ProductInstanceStatusEnum.Introduced));

			await f.HandleNewAsync();

			var busyProductCode = f.Task.Items.Single(x => x.ProductCode.SourceCode == busyBottle).ProductCode;
			Assert.Same(poolCode, busyProductCode.ResultCode);
			Assert.Equal(ProductCodeProblem.Duplicate, busyProductCode.Problem);
			Assert.True(f.IsDeleted(f.Groups[0]));
			Assert.True(f.IsLogged(f.Groups[0].IdentificationCode, "удалён при подборе"));
			Assert.False(f.IsLoggedByBuilder(f.Groups[0].IdentificationCode));
			Assert.Same(f.Groups[1], Assert.Single(f.Codes.Where(x => x.GroupCode != null)).GroupCode);
			Assert.Equal(
				new[] { f.Bottles[1].Id, poolCode.Id }.OrderBy(x => x),
				f.Codes.Where(x => x.IndividualCode != null).Select(x => x.IndividualCode.Id).OrderBy(x => x));
			await f.Pool.DidNotReceive().PutCodeAsync(Arg.Any<int>(), Arg.Any<CancellationToken>());
		}

		[Fact]
		public async Task R10_17_GroupWithoutAnswerAndBottleOfOtherOrder_NotDeleted_LinksRemovedByR10()
		{
			var f = new Scenario(2, 0, Enumerable.Range(1, 4), true);
			var busyBottle = f.Bottles[0];
			var poolCode = f.NewPoolCode(true);
			f.UseInOtherOrder(busyBottle);
			f.UseReplacements(poolCode);
			f.UseTrueMarkAnswers(
				(f.Groups[1], ProductInstanceStatusEnum.Introduced),
				(f.Transport, ProductInstanceStatusEnum.Introduced));

			await f.HandleNewAsync();

			Assert.False(f.IsDeleted(f.Groups[0]));
			Assert.True(f.IsLogged(f.Groups[0].IdentificationCode, "не идёт целиком"));
			Assert.Null(f.Bottles[0].ParentGroupCodeId);
			Assert.Null(f.Bottles[1].ParentGroupCodeId);
			Assert.Same(f.Groups[1], Assert.Single(f.Codes.Where(x => x.GroupCode != null)).GroupCode);
			Assert.Equal(
				new[] { f.Bottles[1].Id, poolCode.Id }.OrderBy(x => x),
				f.Codes.Where(x => x.IndividualCode != null).Select(x => x.IndividualCode.Id).OrderBy(x => x));
			await f.Pool.DidNotReceive().PutCodeAsync(Arg.Any<int>(), Arg.Any<CancellationToken>());
		}

		[Fact]
		public async Task R5_8_RetiredBottlesReplacedFromPool_GroupReconciledBeforeBuildAndDeleted()
		{
			var f = new Scenario(1, 0, Enumerable.Range(1, 2), true);
			var poolCodes = new[] { f.NewPoolCode(true), f.NewPoolCode(true) };
			f.UseInvalidCodeReplacements(poolCodes);
			f.UseInvalidBottlesOnFirstValidation();
			f.UseTrueMarkAnswers(
				(f.Groups[0], ProductInstanceStatusEnum.Retired),
				(f.Transport, ProductInstanceStatusEnum.Introduced));

			await f.HandleNewAsync();

			Assert.True(f.IsDeleted(f.Groups[0]));
			Assert.Empty(f.Codes.Where(x => x.GroupCode != null));
			Assert.Equal(
				poolCodes.Select(x => x.Id).OrderBy(x => x),
				f.Codes.Where(x => x.IndividualCode != null).Select(x => x.IndividualCode.Id).OrderBy(x => x));
		}

		[Fact]
		public async Task Q75_GroupWithReplacedBottles_AfterUpdReset_NotWhole_ReplacementsKept()
		{
			var f = new Scenario(2, 0, Enumerable.Range(1, 4), true);
			var poolCodes = new[] { f.NewPoolCode(true), f.NewPoolCode(true) };
			var replacedProductCodes = new[] { f.ProductCodeOf(f.Bottles[0]), f.ProductCodeOf(f.Bottles[1]) };
			f.UseResultCode(f.Bottles[0], poolCodes[0]);
			f.UseResultCode(f.Bottles[1], poolCodes[1]);
			f.UseTrueMarkAnswers(
				(f.Groups[1], ProductInstanceStatusEnum.Introduced),
				(f.Transport, ProductInstanceStatusEnum.Introduced));

			await f.HandleNewAsync();

			Assert.Same(f.Groups[1], Assert.Single(f.Codes.Where(x => x.GroupCode != null)).GroupCode);
			Assert.Equal(
				poolCodes.Select(x => x.Id).OrderBy(x => x),
				f.Codes.Where(x => x.IndividualCode != null).Select(x => x.IndividualCode.Id).OrderBy(x => x));
			Assert.Equal(poolCodes, replacedProductCodes.Select(x => x.ResultCode));
			await f.TrueMarkApi.DidNotReceive().GetProductInstanceInfoAsync(
				Arg.Is<IEnumerable<string>>(x => x.Contains(TrueMarkAggregateCodeReconciliation.GetTrueMarkCode(f.Groups[0]))),
				Arg.Any<CancellationToken>());
			Assert.All(f.Groups[0].InnerIdentificationCodes, w => Assert.Equal(f.Groups[0].Id, w.ParentGroupCodeId));
		}

		[Fact]
		public async Task Q75_RepeatAttemptAfterInvalidPoolCode_GroupWithReplacementNotWhole()
		{
			var f = new Scenario(2, 0, Enumerable.Range(1, 4), true);
			var invalidPoolCode = f.NewPoolCode(true);
			var validPoolCode = f.NewPoolCode(true);
			var replacedProductCode = f.ProductCodeOf(f.Bottles[0]);
			f.UseResultCode(f.Bottles[0], invalidPoolCode);
			f.UseInvalidCodeReplacements(validPoolCode);
			f.UseInvalidResultCodeOnFirstValidation(invalidPoolCode);
			f.UseTrueMarkAnswers(
				(f.Groups[0], ProductInstanceStatusEnum.Introduced),
				(f.Groups[1], ProductInstanceStatusEnum.Introduced),
				(f.Transport, ProductInstanceStatusEnum.Introduced));

			await f.HandleNewAsync();

			Assert.Same(validPoolCode, replacedProductCode.ResultCode);
			Assert.Same(f.Groups[1], Assert.Single(f.Codes.Where(x => x.GroupCode != null)).GroupCode);
			Assert.Contains(f.Codes, x => x.IndividualCode == validPoolCode);
			Assert.DoesNotContain(f.Codes, x => x.IndividualCode == f.Bottles[0]);
		}

		[Fact]
		public async Task R10_GroupWithReplacedBottles_PoolCodesUsedInOtherOrder_NotWhole_ReplacedAgain()
		{
			var f = new Scenario(2, 0, Enumerable.Range(1, 4), true);
			var busyPoolCodes = new[] { f.NewPoolCode(true), f.NewPoolCode(true) };
			var freePoolCodes = new[] { f.NewPoolCode(true), f.NewPoolCode(true) };
			var replacedProductCodes = new[] { f.ProductCodeOf(f.Bottles[0]), f.ProductCodeOf(f.Bottles[1]) };
			f.UseResultCode(f.Bottles[0], busyPoolCodes[0]);
			f.UseResultCode(f.Bottles[1], busyPoolCodes[1]);
			f.UseInOtherOrder(busyPoolCodes[0]);
			f.UseInOtherOrder(busyPoolCodes[1]);
			f.UseReplacements(freePoolCodes);
			f.UseTrueMarkAnswers(
				(f.Groups[1], ProductInstanceStatusEnum.Introduced),
				(f.Transport, ProductInstanceStatusEnum.Introduced));

			await f.HandleNewAsync();

			Assert.Same(f.Groups[1], Assert.Single(f.Codes.Where(x => x.GroupCode != null)).GroupCode);
			Assert.Equal(
				freePoolCodes.Select(x => x.Id).OrderBy(x => x),
				f.Codes.Where(x => x.IndividualCode != null).Select(x => x.IndividualCode.Id).OrderBy(x => x));
			Assert.Equal(
				freePoolCodes.Select(x => x.Id).OrderBy(x => x),
				replacedProductCodes.Select(x => x.ResultCode.Id).OrderBy(x => x));
			await f.TrueMarkApi.DidNotReceive().GetProductInstanceInfoAsync(
				Arg.Is<IEnumerable<string>>(x => x.Contains(TrueMarkAggregateCodeReconciliation.GetTrueMarkCode(f.Groups[0]))),
				Arg.Any<CancellationToken>());
			Assert.Equal(f.Groups[0].Id, f.Bottles[0].ParentGroupCodeId);
			Assert.Equal(f.Groups[0].Id, f.Bottles[1].ParentGroupCodeId);
		}

		[Fact]
		public async Task R1_4b_GroupWithoutAnswer_BottleReplacedEarlier_LinksKept()
		{
			var f = new Scenario(2, 0, Enumerable.Range(1, 4), true);
			var replacement = f.NewPoolCode(true);
			var poolCode = f.NewPoolCode(true);
			f.UseResultCode(f.Bottles[0], replacement);
			f.UseReplacements(poolCode);
			f.UseTrueMarkAnswers(
				(f.Groups[1], ProductInstanceStatusEnum.Introduced),
				(f.Transport, ProductInstanceStatusEnum.Introduced));

			await f.HandleNewAsync();

			Assert.Same(f.Groups[1], Assert.Single(f.Codes.Where(x => x.GroupCode != null)).GroupCode);
			Assert.Equal(
				new[] { replacement.Id, poolCode.Id },
				f.Codes.Where(x => x.IndividualCode != null).Select(x => x.IndividualCode.Id).OrderBy(x => x));
			Assert.Equal(f.Groups[0].Id, f.Bottles[0].ParentGroupCodeId);
			Assert.Equal(f.Groups[0].Id, f.Bottles[1].ParentGroupCodeId);
			Assert.False(f.IsDeleted(f.Groups[0]));
			Assert.Equal(DocumentEdoTaskStage.Sending, f.Task.Stage);
		}

		[Fact]
		public async Task R5_2_GroupInActiveDocument_BottleReplacedEarlier_LinksKept()
		{
			var f = new Scenario(2, 0, Enumerable.Range(1, 4), true);
			var replacement = f.NewPoolCode(true);
			var poolCode = f.NewPoolCode(true);
			f.UseResultCode(f.Bottles[0], replacement);
			f.UseReplacements(poolCode);
			f.UseGroupsInActiveDocuments(77, f.Groups[0]);

			await f.BuildAndDetach();

			Assert.Same(f.Groups[1], Assert.Single(f.Codes.Where(x => x.GroupCode != null)).GroupCode);
			Assert.Equal(
				new[] { replacement.Id, poolCode.Id },
				f.Codes.Where(x => x.IndividualCode != null).Select(x => x.IndividualCode.Id).OrderBy(x => x));
			Assert.Equal(f.Groups[0].Id, f.Bottles[0].ParentGroupCodeId);
			Assert.Equal(f.Groups[0].Id, f.Bottles[1].ParentGroupCodeId);
			Assert.False(f.IsDeleted(f.Groups[0]));
			Assert.True(f.IsLoggedByBuilder(f.Groups[0].IdentificationCode));
			await f.Repository.Received(1).GetGroupCodesInActiveEdoDocumentsAsync(
				Arg.Is<IEnumerable<int>>(x => x.OrderBy(id => id).SequenceEqual(f.Groups.Select(g => g.Id))),
				Arg.Any<int>(),
				Arg.Any<CancellationToken>());
		}

		[Fact]
		public async Task GroupWithBottleReplacedEarlier_NotProtected_LinksRemoved()
		{
			var f = new Scenario(2, 0, Enumerable.Range(1, 4), true);
			var replacement = f.NewPoolCode(true);
			f.UseResultCode(f.Bottles[0], replacement);

			await f.BuildAndDetach();

			Assert.Same(f.Groups[1], Assert.Single(f.Codes.Where(x => x.GroupCode != null)).GroupCode);
			Assert.Equal(
				new[] { f.Bottles[1].Id, replacement.Id },
				f.Codes.Where(x => x.IndividualCode != null).Select(x => x.IndividualCode.Id).OrderBy(x => x));
			Assert.Null(f.Bottles[0].ParentGroupCodeId);
			Assert.Null(f.Bottles[1].ParentGroupCodeId);
		}

		[Fact]
		public async Task PartialGroupOfTask_InActiveDocument_LinksRemoved()
		{
			var f = new Scenario(2, 0, new[] { 1, 3, 4 }, true);
			f.UseGroupsInActiveDocuments(77, f.Groups[0]);

			await f.BuildAndDetach();

			Assert.Same(f.Groups[1], Assert.Single(f.Codes.Where(x => x.GroupCode != null)).GroupCode);
			Assert.Same(f.Bottles[0], Assert.Single(f.Codes.Where(x => x.IndividualCode != null)).IndividualCode);
			Assert.Null(f.Bottles[0].ParentGroupCodeId);
			Assert.Null(f.Bottles[1].ParentGroupCodeId);
		}

		[Fact]
		public async Task R10_17_GroupWithoutAnswer_BottleReplacedEarlier_BottleOfOtherOrder_LinksRemoved()
		{
			var f = new Scenario(2, 0, Enumerable.Range(1, 4), true);
			var replacement = f.NewPoolCode(true);
			var poolCode = f.NewPoolCode(true);
			f.UseResultCode(f.Bottles[0], replacement);
			f.UseInOtherOrder(f.Bottles[1]);
			f.UseReplacements(poolCode);
			f.UseTrueMarkAnswers(
				(f.Groups[1], ProductInstanceStatusEnum.Introduced),
				(f.Transport, ProductInstanceStatusEnum.Introduced));

			await f.HandleNewAsync();

			Assert.False(f.IsDeleted(f.Groups[0]));
			Assert.Same(f.Groups[1], Assert.Single(f.Codes.Where(x => x.GroupCode != null)).GroupCode);
			Assert.Equal(
				new[] { replacement.Id, poolCode.Id },
				f.Codes.Where(x => x.IndividualCode != null).Select(x => x.IndividualCode.Id).OrderBy(x => x));
			Assert.Null(f.Bottles[0].ParentGroupCodeId);
			Assert.Null(f.Bottles[1].ParentGroupCodeId);
		}

		[Fact]
		public async Task Q79_GroupsOnOtherOurOrganization_WholeInUpd_TransferCreated_AfterTransferSent()
		{
			var f = new Scenario(2, 0, Enumerable.Range(1, 4), true);
			f.UseTrueMarkAnswers(
				Scenario.OtherOurOrganizationInn,
				(f.Groups[0], ProductInstanceStatusEnum.Introduced),
				(f.Groups[1], ProductInstanceStatusEnum.Introduced),
				(f.Transport, ProductInstanceStatusEnum.Introduced));
			f.UseItemsOwner(Scenario.OtherOurOrganizationInn);
			f.UseValidation(readyToSell: false);

			await f.HandleNewAsync();

			var upd = f.Task.Upd;
			Assert.Equal(f.Groups, f.Codes.Where(x => x.GroupCode != null).Select(x => x.GroupCode));
			Assert.Empty(f.Codes.Where(x => x.IndividualCode != null));
			Assert.Equal(new[] { f.Transport.Id }, f.Service.GetCompleteRootTransportCodeIds(f.Task));
			f.AssertLinksKept();
			Assert.False(f.IsDeleted(f.Groups[0]) || f.IsDeleted(f.Groups[1]) || f.IsDeleted(f.Transport));
			await f.PoolCodeProvider.DidNotReceive().TakeValidCodesBatchAsync(
				Arg.Any<ITrueMarkCodesPool>(), Arg.Any<IDictionary<string, int>>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
			await f.Uow.Received(1).SaveAsync(Arg.Any<TransferEdoRequestIteration>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
			Assert.Equal(DocumentEdoTaskStage.Transfering, f.Task.Stage);

			f.UseTrueMarkAnswers(
				(f.Groups[0], ProductInstanceStatusEnum.Introduced),
				(f.Groups[1], ProductInstanceStatusEnum.Introduced),
				(f.Transport, ProductInstanceStatusEnum.Introduced));
			f.UseItemsOwner(Scenario.SellerInn);
			f.UseValidation(readyToSell: true);

			await f.HandleTransferedAsync();

			Assert.Same(upd, f.Task.Upd);
			await f.PublishEndpoint.DidNotReceive().Publish(Arg.Any<DocumentTaskCreatedEvent>(), Arg.Any<CancellationToken>());
			Assert.Equal(DocumentEdoTaskStage.Sending, f.Task.Stage);
			Assert.Equal(f.Groups, f.Codes.Where(x => x.GroupCode != null).Select(x => x.GroupCode));
			f.AssertLinksKept();
		}

		private class Scenario
		{
			public const string SellerInn = "0000000000";
			public const string OtherOurOrganizationInn = "1111111111";
			public readonly TrueMarkTransportCode Transport = new TrueMarkTransportCode { Id = 1000, RawCode = "transport" };
			public readonly List<TrueMarkGroupCode> Groups = new List<TrueMarkGroupCode>();
			public readonly List<TrueMarkIdentificationCode> Bottles = new List<TrueMarkIdentificationCode>();
			public readonly DocumentEdoTask Task;
			public readonly UpdDocumentBuilder Builder;
			public readonly UpdTransportCodeService Service;
			public readonly ITrueMarkCodeRepository Repository = Substitute.For<ITrueMarkCodeRepository>();
			public readonly ITrueMarkApiClient TrueMarkApi = Substitute.For<ITrueMarkApiClient>();
			public readonly TrueMarkCodeHierarchyService Hierarchy;
			public readonly ITrueMarkCodesValidator Validator = Substitute.For<ITrueMarkCodesValidator>();
			private readonly ILogger<TrueMarkCodeHierarchyService> _hierarchyLogger = Substitute.For<ILogger<TrueMarkCodeHierarchyService>>();
			private readonly ILogger<UpdDocumentBuilder> _builderLogger = Substitute.For<ILogger<UpdDocumentBuilder>>();
			private readonly IUnitOfWork _uow = Substitute.For<IUnitOfWork>();
			private readonly ITrueMarkApiClient _itemsTrueMarkApi = Substitute.For<ITrueMarkApiClient>();
			private readonly IEdoRepository _edoRepository = Substitute.For<IEdoRepository>();
			public readonly IPublishEndpoint PublishEndpoint = Substitute.For<IPublishEndpoint>();
			private readonly ITrueMarkCodesPool _pool = Substitute.For<ITrueMarkCodesPool>();
			private readonly ITrueMarkCodesPoolCodeProvider _provider = Substitute.For<ITrueMarkCodesPoolCodeProvider>();
			private readonly List<TrueMarkResultCodeUsageNode> _resultCodeUsages = new List<TrueMarkResultCodeUsageNode>();
			private int _nextPoolCodeId = 10000;
			public UpdProductCode[] Codes => Task.Upd.InventPositions.SelectMany(x => x.Codes).ToArray();
			public ITrueMarkCodesPool Pool => _pool;
			public ITrueMarkCodesPoolCodeProvider PoolCodeProvider => _provider;
			public IUnitOfWork Uow => _uow;

			public Scenario(int groupCount, int directCount, IEnumerable<int> selectedIds, bool hasCheckCode)
			{
				var ids = selectedIds.ToArray();
				var uow = _uow;
				var seller = new OrganizationEntity { Id = 1, INN = SellerInn };
				var nomenclature = new NomenclatureEntity { Id = 1, IsAccountableInTrueMark = true };
				nomenclature.Gtins.Add(new GtinEntity { Id = 1, GtinNumber = "unit-gtin", Nomenclature = nomenclature });
				nomenclature.GroupGtins.Add(new GroupGtinEntity { Id = 1, GtinNumber = "group-gtin", CodesCount = 2, Nomenclature = nomenclature });
				nomenclature.VatRateVersions.Add(new VatRateVersion { StartDate = new DateTime(2000, 1, 1), VatRate = new VatRate { VatRateValue = 0m } });
				var order = new OrderEntityFixture
				{
					Id = 1,
					Contract = new CounterpartyContractEntity { Organization = seller }
				};
				var item = new OrderItemEntityFixture { Id = 1, Order = order, Nomenclature = nomenclature };
				item.SetCount(ids.Length);
				item.SetPrice(100);
				order.OrderItems.Add(item);
				Task = new DocumentEdoTask { DocumentType = EdoDocumentType.UPD, FormalEdoRequest = new PrimaryEdoRequest { Order = order } };
				UpdDocumentBuilderFixture.PrepareForUpd(Task);
				var groupRepo = new GenericRepositoryFixture<TrueMarkGroupCode>();
				var transportRepo = new GenericRepositoryFixture<TrueMarkTransportCode>();
				transportRepo.Data.Add(Transport);
				for(var i = 0; i < groupCount; i++)
				{
					var group = new TrueMarkGroupCode { Id = i + 1, GTIN = "group-gtin", RawCode = "group-" + i, SerialNumber = "group-" + i };
					group.AddInnerIdentificationCode(NewBottle(hasCheckCode));
					group.AddInnerIdentificationCode(NewBottle(hasCheckCode));
					Transport.AddInnerGroupCode(group);
					Groups.Add(group);
					groupRepo.Data.Add(group);
				}
				for(var i = 0; i < directCount; i++) Transport.AddInnerIdentificationCode(NewBottle(hasCheckCode));
				foreach(var id in ids)
					Task.Items.Add(new EdoTaskItem { Id = id, CustomerEdoTask = Task, ProductCode = new AutoTrueMarkProductCode { Id = id, SourceCode = Bottles[id - 1] } });
				var edoRepository = _edoRepository;
				edoRepository.GetEdoOrganizationsAsync(Arg.Any<CancellationToken>())
					.Returns(new[] { seller, new OrganizationEntity { Id = 2, INN = OtherOurOrganizationInn } });
				_itemsTrueMarkApi.GetProductInstanceInfoAsync(Arg.Any<IEnumerable<string>>(), Arg.Any<CancellationToken>())
					.Returns(new ProductInstancesInfoResponse { InstanceStatuses = new List<ProductInstanceStatus>() });
				var common = new TrueMarkCodeHierarchyService(_hierarchyLogger,
					uow, groupRepo, transportRepo, new GenericRepositoryFixture<EdoUpdInventPositionCode>(),
					new GenericRepositoryFixture<UpdProductCode>(), new GenericRepositoryFixture<FiscalInventPosition>(),
					new GenericRepositoryFixture<TransferOrderTrueMarkCode>(), Repository,
					TrueMarkApi, edoRepository);
				Hierarchy = common;
				Service = new UpdTransportCodeService(Substitute.For<ILogger<UpdTransportCodeService>>(), uow, common);
				Repository.GetGroupCode(Arg.Any<int>(), Arg.Any<CancellationToken>())
					.Returns(call => System.Threading.Tasks.Task.FromResult(Groups.Single(x => x.Id == (int)call[0])));
				UseGroupsInActiveDocuments(0);
				Repository.GetResultCodeUsagesAsync(Arg.Any<IEnumerable<int>>(), Arg.Any<CancellationToken>())
					.Returns(call =>
					{
						var codeIds = new HashSet<int>((IEnumerable<int>)call[0]);
						return System.Threading.Tasks.Task.FromResult<IReadOnlyCollection<TrueMarkResultCodeUsageNode>>(
							_resultCodeUsages.Where(x => codeIds.Contains(x.IdentificationCodeId)).ToList());
					});
				Builder = UpdDocumentBuilderFixture.CreateBuilder(uow, _pool, Repository, _provider, Service, common, _builderLogger);
				Validator.ValidateAsync(Arg.Any<OrderEdoTask>(), Arg.Any<EdoTaskItemTrueMarkStatusProvider>(), Arg.Any<CancellationToken>())
					.Returns(new TrueMarkTaskValidationResult(Array.Empty<TrueMarkCodeValidationResult>()));
			}

			public void UseGroupsInActiveDocuments(int edoTaskId, params TrueMarkGroupCode[] groups)
			{
				Repository.GetGroupCodesInActiveEdoDocumentsAsync(Arg.Any<IEnumerable<int>>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
					.Returns(System.Threading.Tasks.Task.FromResult<IReadOnlyCollection<GroupCodeInEdoDocumentNode>>(groups
						.Select(x => new GroupCodeInEdoDocumentNode { GroupCodeId = x.Id, EdoTaskId = edoTaskId })
						.ToList()));
			}

			public void UseInOtherOrder(TrueMarkIdentificationCode code, int? orderId = 99) =>
				_resultCodeUsages.Add(new TrueMarkResultCodeUsageNode
				{
					IdentificationCodeId = code.Id,
					ProductCodeId = 5000 + code.Id,
					OrderId = orderId
				});

			public TrueMarkIdentificationCode NewPoolCode(bool hasCheckCode) =>
				new TrueMarkIdentificationCode
				{
					Id = _nextPoolCodeId++,
					Gtin = "unit-gtin",
					RawCode = "pool-" + _nextPoolCodeId,
					SerialNumber = "pool-" + _nextPoolCodeId,
					CheckCodeValue = hasCheckCode ? "check" : null
				};

			public void UseReplacements(params TrueMarkIdentificationCode[] replacements)
			{
				_provider.TakeValidCodesBatchAsync(_pool, Arg.Any<IDictionary<string, int>>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
					.Returns(Result.Success<IDictionary<string, IList<TrueMarkIdentificationCode>>>(
						new Dictionary<string, IList<TrueMarkIdentificationCode>> { ["unit-gtin"] = replacements.ToList() }));
			}

			/// <summary>
			/// Коды пула для замены невалидных кодов обработчиком по одному
			/// </summary>
			public void UseInvalidCodeReplacements(params TrueMarkIdentificationCode[] replacements) =>
				_provider.TakeValidCodeAsync(
						_pool,
						Arg.Any<GtinEntity>(),
						Arg.Any<string>(),
						Arg.Any<CancellationToken>(),
						Arg.Any<DateTime?>())
					.Returns(replacements.First(), replacements.Skip(1).ToArray());

			public void UseReplacement(TrueMarkIdentificationCode replacement)
			{
				_provider.TakeValidCodesBatchAsync(_pool, Arg.Any<IDictionary<string, int>>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
					.Returns(Result.Success<IDictionary<string, IList<TrueMarkIdentificationCode>>>(
						new Dictionary<string, IList<TrueMarkIdentificationCode>> { [replacement.Gtin] = new[] { replacement } }));
			}

			public TrueMarkProductCode ProductCodeOf(TrueMarkIdentificationCode sourceCode) =>
				Task.Items.Single(x => x.ProductCode.SourceCode == sourceCode).ProductCode;

			/// <summary>
			/// Итоговый код строки задачи назначен ранее заменой из пула
			/// </summary>
			public void UseResultCode(TrueMarkIdentificationCode sourceCode, TrueMarkIdentificationCode resultCode)
			{
				var productCode = ProductCodeOf(sourceCode);
				productCode.ResultCode = resultCode;
				productCode.SourceCodeStatus = SourceProductCodeStatus.Changed;
			}

			/// <summary>
			/// При первой проверке невалидна строка задачи с этим итоговым кодом, при следующих - все валидны
			/// </summary>
			public void UseInvalidResultCodeOnFirstValidation(TrueMarkIdentificationCode resultCode)
			{
				var validationsCount = 0;

				Validator.ValidateAsync(Arg.Any<OrderEdoTask>(), Arg.Any<EdoTaskItemTrueMarkStatusProvider>(), Arg.Any<CancellationToken>())
					.Returns(call => new TrueMarkTaskValidationResult(validationsCount++ == 0
						? Task.Items
							.Where(x => x.ProductCode.ResultCode == resultCode)
							.Select(x => new TrueMarkCodeValidationResult { EdoTaskItem = x, IsValid = false, ReadyToSell = false })
							.ToList()
						: new List<TrueMarkCodeValidationResult>()));
			}

			/// <summary>
			/// Сверка агрегатных кодов над кодами задачи с подменённым ответом ЧЗ и её применение. Состав в ответе совпадает
			/// с нашей базой, владелец - продавец
			/// </summary>
			public async Task<TrueMarkAggregateCodesReconciliationApplyResult> ReconcileAndApplyAsync(
				params (TrueMarkAnyCode Code, ProductInstanceStatusEnum Status)[] answers)
			{
				UseTrueMarkAnswers(answers);

				var aggregateCodes = Hierarchy.GetAggregateCodesContaining(_uow, Task.Items.Select(x => x.ProductCode.SourceCode));
				var reconciliations = await Hierarchy.ReconcileAggregateCodesAsync(
					aggregateCodes,
					new Dictionary<string, EdoTaskItemTrueMarkStatus>(),
					default);

				return await Hierarchy.ApplyAggregateCodesReconciliationAsync(
					_uow,
					reconciliations,
					Task.Id,
					Task.FormalEdoRequest.Order.Id,
					default);
			}

			/// <summary>
			/// Подменённый ответ ЧЗ по агрегатным кодам: состав совпадает с нашей базой на момент вызова, владелец - продавец.
			/// Кода нет среди ответов - по нему нет строки в ответе
			/// </summary>
			public void UseTrueMarkAnswers(params (TrueMarkAnyCode Code, ProductInstanceStatusEnum Status)[] answers) =>
				UseTrueMarkAnswers(SellerInn, answers);

			/// <summary>
			/// Подменённый ответ ЧЗ по агрегатным кодам с владельцем: состав совпадает с нашей базой на момент вызова
			/// </summary>
			public void UseTrueMarkAnswers(string ownerInn, params (TrueMarkAnyCode Code, ProductInstanceStatusEnum Status)[] answers)
			{
				TrueMarkApi.GetProductInstanceInfoAsync(Arg.Any<IEnumerable<string>>(), Arg.Any<CancellationToken>())
					.Returns(new ProductInstancesInfoResponse
					{
						InstanceStatuses = answers
							.Select(x => new ProductInstanceStatus
							{
								IdentificationCode = TrueMarkAggregateCodeReconciliation.GetTrueMarkCode(x.Code),
								Status = x.Status,
								Childs = x.Code.GetInnerCodes().Select(TrueMarkAggregateCodeReconciliation.GetTrueMarkCode).ToList(),
								OwnerInn = ownerInn
							})
							.ToList()
					});
			}

			/// <summary>
			/// Ответ ЧЗ по кодам задачи: все в обороте у владельца
			/// </summary>
			public void UseItemsOwner(string ownerInn) =>
				_itemsTrueMarkApi.GetProductInstanceInfoAsync(Arg.Any<IEnumerable<string>>(), Arg.Any<CancellationToken>())
					.Returns(call => new ProductInstancesInfoResponse
					{
						InstanceStatuses = ((IEnumerable<string>)call[0])
							.Select(x => new ProductInstanceStatus
							{
								IdentificationCode = x,
								Status = ProductInstanceStatusEnum.Introduced,
								OwnerInn = ownerInn
							})
							.ToList()
					});

			/// <summary>
			/// Проверка кодов задачи: все валидны, готовность к продаже задаётся
			/// </summary>
			public void UseValidation(bool readyToSell) =>
				Validator.ValidateAsync(Arg.Any<OrderEdoTask>(), Arg.Any<EdoTaskItemTrueMarkStatusProvider>(), Arg.Any<CancellationToken>())
					.Returns(new TrueMarkTaskValidationResult(new[]
					{
						new TrueMarkCodeValidationResult { IsValid = true, ReadyToSell = readyToSell }
					}));

			/// <summary>
			/// При первой проверке все бутылки задачи невалидны, при следующих - валидны
			/// </summary>
			public void UseInvalidBottlesOnFirstValidation()
			{
				var validationsCount = 0;

				Validator.ValidateAsync(Arg.Any<OrderEdoTask>(), Arg.Any<EdoTaskItemTrueMarkStatusProvider>(), Arg.Any<CancellationToken>())
					.Returns(call => new TrueMarkTaskValidationResult(validationsCount++ == 0
						? Task.Items
							.Select(x => new TrueMarkCodeValidationResult { EdoTaskItem = x, IsValid = false, ReadyToSell = false })
							.ToList()
						: new List<TrueMarkCodeValidationResult>()));
			}

			/// <summary>
			/// Первая обработка задачи обработчиком УПД на собственные нужды с настоящими сборщиком и сервисами кодов
			/// </summary>
			public async Task HandleNewAsync() =>
				await CreateHandler().HandleNewForOwnNeedsFormalDocument(Task, new EdoTaskItemTrueMarkStatusProvider(Task, _itemsTrueMarkApi), default);

			/// <summary>
			/// Обработка задачи после переноса обработчиком УПД на собственные нужды с настоящими сборщиком и сервисами кодов
			/// </summary>
			public async Task HandleTransferedAsync() =>
				await CreateHandler().HandleTransferedForOwnNeedsFormalDocument(
					Task,
					new EdoTaskItemTrueMarkStatusProvider(Task, _itemsTrueMarkApi),
					default);

			private ForOwnNeedDocumentEdoTaskHandler CreateHandler()
			{
				var uowFactory = Substitute.For<IUnitOfWorkFactory>();
				var registrar = new EdoProblemRegistrar(_uow, uowFactory,
					new EdoTaskCustomSourcesPersister(uowFactory, Array.Empty<EdoTaskProblemCustomSource>()),
					new EdoTaskExceptionSourcesPersister(uowFactory, Array.Empty<EdoTaskProblemExceptionSource>()),
					Substitute.For<INotificationPublisher<EdoNotificationMessage>>());

				return new ForOwnNeedDocumentEdoTaskHandler(
					_uow,
					Substitute.For<ILogger<ForOwnNeedDocumentEdoTaskHandler>>(),
					Validator,
					new TransferRequestCreator(_edoRepository),
					_pool,
					_provider,
					Builder,
					registrar,
					PublishEndpoint,
					Service,
					Hierarchy);
			}

			public void AssertLinksKept()
			{
				Assert.All(Groups, g => Assert.Equal(Transport.Id, g.ParentTransportCodeId));
				Assert.All(Groups, g => Assert.All(g.InnerIdentificationCodes, w => Assert.Equal(g.Id, w.ParentGroupCodeId)));
			}

			public bool IsDeleted(object entity) =>
				_uow.ReceivedCalls().Any(x => x.GetMethodInfo().Name == nameof(IUnitOfWork.DeleteAsync) && x.GetArguments()[0] == entity);

			/// <summary>
			/// Есть запись решения по агрегатному коду сервиса иерархии кодов
			/// </summary>
			public bool IsLogged(string aggregateCode, string decision) =>
				GetLoggedMessages(_hierarchyLogger).Any(x => x.Contains(aggregateCode) && x.Contains(decision));

			/// <summary>
			/// Есть запись сборщика документа по агрегатному коду
			/// </summary>
			public bool IsLoggedByBuilder(string aggregateCode) =>
				GetLoggedMessages(_builderLogger).Any(x => x.Contains(aggregateCode));

			private static IEnumerable<string> GetLoggedMessages(object logger) =>
				logger.ReceivedCalls()
					.Where(x => x.GetMethodInfo().Name == nameof(ILogger.Log))
					.Select(x => x.GetArguments()[2]?.ToString() ?? string.Empty);

			public async Task BuildAndDetach()
			{
				var validation = await new ExcessCodesEdoValidator().ValidateAsync(Task, null, default);
				Assert.True(validation.IsValid);
				await Builder.BuildForOwnNeedUpdDocumentAsync(Task, Array.Empty<int>(), default);
				await Service.DetachIncompleteTransportCodesAsync(Task, Array.Empty<int>(), default);
			}

			private TrueMarkIdentificationCode NewBottle(bool hasCheckCode)
			{
				var bottle = new TrueMarkIdentificationCode
				{
					Id = Bottles.Count + 1,
					Gtin = "unit-gtin",
					RawCode = "bottle-" + Bottles.Count,
					SerialNumber = "bottle-" + Bottles.Count,
					CheckCodeValue = hasCheckCode ? "check" : null
				};
				Bottles.Add(bottle);
				return bottle;
			}
		}
	}
}
