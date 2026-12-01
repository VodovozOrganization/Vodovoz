using NHibernate.Criterion;
using QS.DomainModel.UoW;
using System;
using System.Collections.Generic;
using System.Linq;
using Vodovoz.Core.Data.Repositories;
using Vodovoz.Core.Domain.Documents;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.TrueMark;
using Vodovoz.Core.Domain.TrueMark.TrueMarkProductCodes;

namespace Vodovoz.Core.Data.NHibernate.Repositories
{
	/// <summary>
	/// Репозиторий исходных данных для истории кода маркировки
	/// </summary>
	internal sealed class TrueMarkCodeHistoryRepository : ITrueMarkCodeHistoryRepository
	{
		/// <inheritdoc/>
		public IList<TrueMarkWaterIdentificationCode> GetWaterCodesByGtinAndSerialNumber(
			IUnitOfWork uow,
			string gtin,
			string serialNumber)
		{
			if(string.IsNullOrWhiteSpace(serialNumber))
			{
				return new List<TrueMarkWaterIdentificationCode>();
			}

			var candidates = uow.Session.Query<TrueMarkWaterIdentificationCode>()
				.Where(x => x.SerialNumber == serialNumber)
				.ToList();

			var matchedCodes = FilterByGtin(candidates, gtin, x => x.Gtin);

			if(matchedCodes.Any())
			{
				return matchedCodes;
			}

			var rawCodeCandidates = uow.Session.Query<TrueMarkWaterIdentificationCode>()
				.Where(x => x.RawCode.Contains(serialNumber))
				.ToList();

			matchedCodes = FilterByGtin(rawCodeCandidates, gtin, x => x.Gtin);

			if(matchedCodes.Any())
			{
				return matchedCodes;
			}

			return candidates.Any()
				? candidates
				: rawCodeCandidates;
		}

		/// <inheritdoc/>
		public IList<TrueMarkWaterIdentificationCode> GetWaterCodesByRawCode(
			IUnitOfWork uow,
			string rawCode)
		{
			var variants = GetRawCodeVariants(rawCode);

			return uow.Session.Query<TrueMarkWaterIdentificationCode>()
				.Where(x => variants.Contains(x.RawCode))
				.ToList();
		}

		/// <inheritdoc/>
		public IList<TrueMarkWaterGroupCode> GetGroupCodesByGtinAndSerialNumber(
			IUnitOfWork uow,
			string gtin,
			string serialNumber)
		{
			if(string.IsNullOrWhiteSpace(serialNumber))
			{
				return new List<TrueMarkWaterGroupCode>();
			}

			var candidates = uow.Session.Query<TrueMarkWaterGroupCode>()
				.Where(x => x.SerialNumber == serialNumber)
				.ToList();

			var matchedGroups = FilterByGtin(candidates, gtin, x => x.GTIN);

			if(matchedGroups.Any())
			{
				return matchedGroups;
			}

			var rawCodeCandidates = uow.Session.Query<TrueMarkWaterGroupCode>()
				.Where(x => x.RawCode.Contains(serialNumber))
				.ToList();

			matchedGroups = FilterByGtin(rawCodeCandidates, gtin, x => x.GTIN);

			if(matchedGroups.Any())
			{
				return matchedGroups;
			}

			return candidates.Any()
				? candidates
				: rawCodeCandidates;
		}

		/// <inheritdoc/>
		public IList<TrueMarkWaterGroupCode> GetGroupCodesByRawCode(
			IUnitOfWork uow,
			string rawCode)
		{
			var variants = GetRawCodeVariants(rawCode);

			return uow.Session.Query<TrueMarkWaterGroupCode>()
				.Where(x => variants.Contains(x.RawCode))
				.ToList();
		}

		/// <inheritdoc/>
		public IList<TrueMarkTransportCode> GetTransportCodesByRawCode(
			IUnitOfWork uow,
			string rawCode)
		{
			var variants = GetRawCodeVariants(rawCode);

			return uow.Session.Query<TrueMarkTransportCode>()
				.Where(x => variants.Contains(x.RawCode))
				.ToList();
		}

		/// <inheritdoc/>
		public IList<TrueMarkWaterIdentificationCode> GetWaterCodesByParentGroup(
			IUnitOfWork uow,
			int groupCodeId)
		{
			return uow.Session.Query<TrueMarkWaterIdentificationCode>()
				.Where(x => x.ParentWaterGroupCodeId == groupCodeId)
				.ToList();
		}

		/// <inheritdoc/>
		public IList<TrueMarkWaterIdentificationCode> GetWaterCodesByParentTransport(
			IUnitOfWork uow,
			int transportCodeId)
		{
			return uow.Session.Query<TrueMarkWaterIdentificationCode>()
				.Where(x => x.ParentTransportCodeId == transportCodeId)
				.ToList();
		}

		/// <inheritdoc/>
		public IList<TrueMarkWaterGroupCode> GetChildGroupCodesByParentGroup(
			IUnitOfWork uow,
			int groupCodeId)
		{
			return uow.Session.Query<TrueMarkWaterGroupCode>()
				.Where(x => x.ParentWaterGroupCodeId == groupCodeId)
				.ToList();
		}

		/// <inheritdoc/>
		public IList<TrueMarkWaterGroupCode> GetChildGroupCodesByParentTransport(
			IUnitOfWork uow,
			int transportCodeId)
		{
			return uow.Session.Query<TrueMarkWaterGroupCode>()
				.Where(x => x.ParentTransportCodeId == transportCodeId)
				.ToList();
		}

		/// <inheritdoc/>
		public IList<TrueMarkTransportCode> GetChildTransportCodes(
			IUnitOfWork uow,
			int transportCodeId)
		{
			return uow.Session.Query<TrueMarkTransportCode>()
				.Where(x => x.ParentTransportCodeId == transportCodeId)
				.ToList();
		}

		/// <inheritdoc/>
		public IList<EdoTaskItem> GetEdoTaskItemsByProductCodeIds(IUnitOfWork uow, int[] productCodeIds)
		{
			if(productCodeIds is null || productCodeIds.Length == 0)
			{
				return new List<EdoTaskItem>();
			}

			EdoTaskItem edoTaskItemAlias = null;
			TrueMarkProductCode productCodeAlias = null;

			return uow.Session.QueryOver(() => edoTaskItemAlias)
				.JoinAlias(() => edoTaskItemAlias.ProductCode, () => productCodeAlias)
				.Where(Restrictions.In(Projections.Property(() => productCodeAlias.Id), productCodeIds))
				.List();
		}

		/// <inheritdoc/>
		public IList<EdoTask> GetTasksByIds(IUnitOfWork uow, int[] taskIds)
		{
			if(taskIds is null || taskIds.Length == 0)
			{
				return new List<EdoTask>();
			}

			return uow.Session.Query<EdoTask>()
				.Where(x => taskIds.Contains(x.Id))
				.ToList();
		}

		/// <inheritdoc/>
		public IList<OrderEdoDocument> GetOutgoingDocumentsByTaskIds(IUnitOfWork uow, int[] taskIds)
		{
			if(taskIds is null || taskIds.Length == 0)
			{
				return new List<OrderEdoDocument>();
			}

			return uow.Session.Query<OrderEdoDocument>()
				.Where(x => taskIds.Contains(x.DocumentTaskId))
				.ToList();
		}

		/// <inheritdoc/>
		public IList<TaxcomDocflow> GetTaxcomDocflowsByDocumentIds(IUnitOfWork uow, int[] documentIds)
		{
			if(documentIds is null || documentIds.Length == 0)
			{
				return new List<TaxcomDocflow>();
			}

			return uow.Session.Query<TaxcomDocflow>()
				.Where(x => documentIds.Contains(x.EdoDocumentId))
				.ToList();
		}

		private static IList<string> GetRawCodeVariants(string rawCode)
		{
			var variants = new List<string> { rawCode };

			if(rawCode.StartsWith("00") && rawCode.Length == 28)
			{
				variants.Add(rawCode.Substring(2));
			}
			else if(rawCode.Length == 26)
			{
				variants.Add("00" + rawCode);
			}

			return variants;
		}

		private static IList<T> FilterByGtin<T>(
			IEnumerable<T> codes,
			string gtin,
			Func<T, string> getGtin)
		{
			var result = codes.ToList();

			if(string.IsNullOrWhiteSpace(gtin))
			{
				return result;
			}

			var normalizedGtin = NormalizeGtin(gtin);

			return result
				.Where(x => string.IsNullOrWhiteSpace(getGtin(x))
					|| NormalizeGtin(getGtin(x)) == normalizedGtin)
				.ToList();
		}

		private static string NormalizeGtin(string gtin)
		{
			return string.IsNullOrWhiteSpace(gtin)
				? gtin
				: gtin.TrimStart('0');
		}
	}
}
