using QS.DomainModel.UoW;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Vodovoz.Core.Data.Repositories;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.Edo.Upd;
using Vodovoz.Core.Domain.TrueMark;
using NHibernate.Linq;
using NHibernate.Transform;
using Vodovoz.Core.Domain.TrueMark.TrueMarkProductCodes;

namespace Vodovoz.Core.Data.NHibernate.Repositories
{
	internal sealed class TrueMarkCodeRepository : ITrueMarkCodeRepository
	{
		private const int _groupCodeIdsBatchSize = 1000;

		private readonly IUnitOfWork _uow;

		private Dictionary<int, TrueMarkGroupCode> _groupCodes = new Dictionary<int, TrueMarkGroupCode>();
		private Dictionary<int, TrueMarkTransportCode> _transportCodes = new Dictionary<int, TrueMarkTransportCode>();

		public TrueMarkCodeRepository(IUnitOfWork uow)
		{
			_uow = uow ?? throw new System.ArgumentNullException(nameof(uow));
		}

		public async Task PreloadCodes(IEnumerable<TrueMarkIdentificationCode> codes, CancellationToken cancellationToken)
		{
			_groupCodes.Clear();
			_transportCodes.Clear();

			var transportCodeIds = new HashSet<int>(
				codes.Where(x => x.ParentTransportCodeId.HasValue)
					.Select(x => x.ParentTransportCodeId.Value)
			);

			var groupCodeIds = codes.Where(x => x.ParentGroupCodeId.HasValue)
				.Select(x => x.ParentGroupCodeId.Value)
				.Distinct()
				.ToArray();

			while(groupCodeIds.Any())
			{
				var groupCodes = await _uow.Session.QueryOver<TrueMarkGroupCode>()
					.WhereRestrictionOn(x => x.Id).IsIn(groupCodeIds)
					.ListAsync(cancellationToken);
				groupCodeIds = groupCodes.Where(x => x.ParentGroupCodeId.HasValue)
					.Select(x => x.ParentGroupCodeId.Value)
					.Distinct()
					.ToArray();

				foreach(var groupCode in groupCodes)
				{
					if(!_groupCodes.ContainsKey(groupCode.Id))
					{
						_groupCodes.Add(groupCode.Id, groupCode);
					}
				}

				foreach(var groupCode in groupCodes.Where(x => x.ParentTransportCodeId.HasValue))
				{
					if(!transportCodeIds.Contains(groupCode.ParentTransportCodeId.Value))
					{
						transportCodeIds.Add(groupCode.ParentTransportCodeId.Value);
					}
				}
			}

			var transportCodes = await _uow.Session.QueryOver<TrueMarkTransportCode>()
				.WhereRestrictionOn(x => x.Id).IsIn(transportCodeIds.ToArray())
				.ListAsync(cancellationToken);
			_transportCodes = transportCodes.ToDictionary(x => x.Id);
		}

		public async Task<TrueMarkTransportCode> FindParentTransportCode(
			TrueMarkIdentificationCode code, 
			CancellationToken cancellationToken
			)
		{
			if(code.ParentTransportCodeId.HasValue)
			{
				return await GetTransportCode(code.ParentTransportCodeId.Value, cancellationToken);
			}

			return await FindTransportCodeInGroupChain(code.ParentGroupCodeId, cancellationToken);
		}

		public async Task<TrueMarkTransportCode> FindParentTransportCode(
			TrueMarkGroupCode code,
			CancellationToken cancellationToken
			)
		{
			if(code.ParentTransportCodeId.HasValue)
			{
				return await GetTransportCode(code.ParentTransportCodeId.Value, cancellationToken);
			}

			return await FindTransportCodeInGroupChain(code.ParentGroupCodeId, cancellationToken);
		}

		/// <summary>
		/// Поднимается по цепочке групповых кодов вверх, пока не найдёт транспортный код.
		/// Защита от циклов — через множество посещённых идентификаторов.
		/// </summary>
		private async Task<TrueMarkTransportCode> FindTransportCodeInGroupChain(
			int? groupCodeId,
			CancellationToken cancellationToken)
		{
			var visitedGroupCodeIds = new HashSet<int>();

			while(groupCodeId.HasValue && visitedGroupCodeIds.Add(groupCodeId.Value))
			{
				var groupCode = await GetGroupCode(groupCodeId.Value, cancellationToken);

				if(groupCode is null)
				{
					break;
				}

				if(groupCode.ParentTransportCodeId.HasValue)
				{
					return await GetTransportCode(groupCode.ParentTransportCodeId.Value, cancellationToken);
				}

				groupCodeId = groupCode.ParentGroupCodeId;
			}

			return null;
		}

		public async Task<TrueMarkGroupCode> GetGroupCode(int id, CancellationToken cancellationToken)
		{
			if(!_groupCodes.TryGetValue(id, out var groupCode))
			{
				groupCode = await _uow.Session.GetAsync<TrueMarkGroupCode>(id, cancellationToken);
				_groupCodes.Add(id, groupCode);
			}

			return groupCode;
		}

		private async Task<TrueMarkTransportCode> GetTransportCode(int id, CancellationToken cancellationToken)
		{
			if(!_transportCodes.TryGetValue(id, out var transportCode))
			{
				transportCode = await _uow.Session.GetAsync<TrueMarkTransportCode>(id, cancellationToken);
				_transportCodes.Add(id, transportCode);
			}

			return transportCode;
		}

		/// <inheritdoc/>
		public async Task<IReadOnlyCollection<GroupCodeInEdoDocumentNode>> GetGroupCodesInActiveEdoDocumentsAsync(
			IEnumerable<int> groupCodeIds,
			int requestingTaskId,
			CancellationToken cancellationToken)
		{
			if(groupCodeIds is null)
			{
				throw new System.ArgumentNullException(nameof(groupCodeIds));
			}

			var ids = groupCodeIds.Distinct().ToArray();
			var usages = new List<GroupCodeInEdoDocumentNode>();

			for(var skip = 0; skip < ids.Length; skip += _groupCodeIdsBatchSize)
			{
				var batch = ids.Skip(skip).Take(_groupCodeIdsBatchSize).ToArray();

				usages.AddRange(await GetGroupCodeUsagesInReceiptsAsync(batch, requestingTaskId, cancellationToken));
				usages.AddRange(await GetGroupCodeUsagesInUpdsAsync(batch, requestingTaskId, cancellationToken));
				usages.AddRange(await GetGroupCodeUsagesInOldUpdsAsync(batch, requestingTaskId, cancellationToken));
			}

			return usages
				.GroupBy(x => x.GroupCodeId)
				.Select(x => x.OrderBy(usage => usage.EdoTaskId).First())
				.ToList();
		}

		private async Task<IList<GroupCodeInEdoDocumentNode>> GetGroupCodeUsagesInReceiptsAsync(
			int[] groupCodeIds,
			int requestingTaskId,
			CancellationToken cancellationToken)
		{
			EdoFiscalDocument documentAlias = null;
			ReceiptEdoTask taskAlias = null;
			FiscalInventPosition positionAlias = null;
			GroupCodeInEdoDocumentNode resultAlias = null;

			return await _uow.Session.QueryOver(() => documentAlias)
				.JoinAlias(() => documentAlias.ReceiptEdoTask, () => taskAlias)
				.JoinAlias(() => documentAlias.InventPositions, () => positionAlias)
				.WhereRestrictionOn(() => positionAlias.GroupCode.Id).IsIn(groupCodeIds)
				.And(() => taskAlias.Id != requestingTaskId)
				.And(() => taskAlias.Status != EdoTaskStatus.Cancelled)
				.And(() => taskAlias.Status != EdoTaskStatus.InCancellation)
				.SelectList(list => list
					.Select(() => positionAlias.GroupCode.Id).WithAlias(() => resultAlias.GroupCodeId)
					.Select(() => taskAlias.Id).WithAlias(() => resultAlias.EdoTaskId))
				.TransformUsing(Transformers.AliasToBean<GroupCodeInEdoDocumentNode>())
				.ListAsync<GroupCodeInEdoDocumentNode>(cancellationToken);
		}

		private async Task<IList<GroupCodeInEdoDocumentNode>> GetGroupCodeUsagesInUpdsAsync(
			int[] groupCodeIds,
			int requestingTaskId,
			CancellationToken cancellationToken)
		{
			DocumentEdoTask taskAlias = null;
			EdoUpdDocument updAlias = null;
			UpdInventPosition positionAlias = null;
			UpdProductCode codeAlias = null;
			GroupCodeInEdoDocumentNode resultAlias = null;

			return await _uow.Session.QueryOver(() => taskAlias)
				.JoinAlias(() => taskAlias.Upd, () => updAlias)
				.JoinAlias(() => updAlias.InventPositions, () => positionAlias)
				.JoinAlias(() => positionAlias.Codes, () => codeAlias)
				.WhereRestrictionOn(() => codeAlias.GroupCode.Id).IsIn(groupCodeIds)
				.And(() => taskAlias.Id != requestingTaskId)
				.And(() => taskAlias.Status != EdoTaskStatus.Cancelled)
				.And(() => taskAlias.Status != EdoTaskStatus.InCancellation)
				.SelectList(list => list
					.Select(() => codeAlias.GroupCode.Id).WithAlias(() => resultAlias.GroupCodeId)
					.Select(() => taskAlias.Id).WithAlias(() => resultAlias.EdoTaskId))
				.TransformUsing(Transformers.AliasToBean<GroupCodeInEdoDocumentNode>())
				.ListAsync<GroupCodeInEdoDocumentNode>(cancellationToken);
		}

		private async Task<IList<GroupCodeInEdoDocumentNode>> GetGroupCodeUsagesInOldUpdsAsync(
			int[] groupCodeIds,
			int requestingTaskId,
			CancellationToken cancellationToken)
		{
			DocumentEdoTask taskAlias = null;
			EdoUpdInventPosition positionAlias = null;
			EdoUpdInventPositionCode codeAlias = null;
			GroupCodeInEdoDocumentNode resultAlias = null;

			return await _uow.Session.QueryOver(() => taskAlias)
				.JoinAlias(() => taskAlias.UpdInventPositions, () => positionAlias)
				.JoinAlias(() => positionAlias.Codes, () => codeAlias)
				.WhereRestrictionOn(() => codeAlias.GroupCode.Id).IsIn(groupCodeIds)
				.And(() => taskAlias.Id != requestingTaskId)
				.And(() => taskAlias.Status != EdoTaskStatus.Cancelled)
				.And(() => taskAlias.Status != EdoTaskStatus.InCancellation)
				.SelectList(list => list
					.Select(() => codeAlias.GroupCode.Id).WithAlias(() => resultAlias.GroupCodeId)
					.Select(() => taskAlias.Id).WithAlias(() => resultAlias.EdoTaskId))
				.TransformUsing(Transformers.AliasToBean<GroupCodeInEdoDocumentNode>())
				.ListAsync<GroupCodeInEdoDocumentNode>(cancellationToken);
		}

		public async Task<IEnumerable<TrueMarkIdentificationCode>> LoadIdentificationCodes(
			IUnitOfWork unitOfWork,
			int[] codeIds,
			CancellationToken cancellationToken)
		{
			var result = await unitOfWork.Session.QueryOver<TrueMarkIdentificationCode>()
					.WhereRestrictionOn(x => x.Id).IsIn(codeIds)
					.ListAsync(cancellationToken);

			return result;
		}

		public async Task<bool> IsIdentificationCodeUsedAsResultCodeAsync(int identificationCodeId, CancellationToken cancellationToken)
		{
			return await _uow.Session.Query<TrueMarkProductCode>()
				.AnyAsync(
					x => x.ResultCode != null
						&& x.ResultCode.Id == identificationCodeId
						&& (x.SourceCodeStatus == SourceProductCodeStatus.Accepted
							|| x.SourceCodeStatus == SourceProductCodeStatus.Changed),
					cancellationToken);
		}
	}
}
