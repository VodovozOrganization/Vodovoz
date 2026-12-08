using MySqlConnector;
using NHibernate;
using QS.DomainModel.UoW;
using QS.Utilities.Debug;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace TrueMark.Codes.Pool
{
	/// <summary>
	/// Предоставляет возможность добавлять и забирать коды из пула кодов 
	/// </summary>
	public class TrueMarkCodesPool : ITrueMarkCodesPool
	{
		protected const string _poolTableName = "true_mark_codes_pool_new";
		protected readonly IUnitOfWork UoW;

		public TrueMarkCodesPool(IUnitOfWork uow)
		{
			UoW = uow ?? throw new ArgumentNullException(nameof(uow));
			SetSessionTimeout(UoW);
			UoW.OpenTransaction();
		}

		public virtual void PutCode(int codeId)
		{
			var query = GetPutCodeQuery(codeId);
			try
			{
				query.ExecuteUpdate();
			}
			catch(Exception ex) when(ex.FindExceptionTypeInInner<MySqlException>()?.Number == (int)MySqlErrorCode.DuplicateKeyEntry)
			{
				return;
			}
		}

		public virtual async Task PutCodeAsync(int codeId, CancellationToken cancellationToken)
		{
			var query = GetPutCodeQuery(codeId);
			try
			{
				await query.ExecuteUpdateAsync(cancellationToken);
			}
			catch(Exception ex)
			{
				var mySqlException = ex.FindExceptionTypeInInner<MySqlException>();

				if(mySqlException != null && mySqlException.Number == (int)MySqlErrorCode.DuplicateKeyEntry)
				{
					return;
				}
			}
		}

		private IQuery GetPutCodeQuery(int codeId)
		{
			var sql = $@"
				INSERT INTO {_poolTableName} (code_id, gtin, has_check_code)
				SELECT 
					:code_id, 
					tmic.gtin,
					CASE 
						WHEN tmic.check_code_value IS NOT NULL AND tmic.check_code_value != '' THEN 1 
						ELSE 0 
					END
				FROM true_mark_identification_code tmic
				WHERE tmic.id = :code_id";

			var query = UoW.Session.CreateSQLQuery(sql)
				.SetParameter("code_id", codeId);
			return query;
		}

		public virtual int TakeCode(string gtin)
		{
			var selectCodeQuery = GetSelectCodeQuery(gtin);
			var codeToTakeId = selectCodeQuery.UniqueResult<uint>();

			var findCodeQuery = GetTakeCodeQuery(codeToTakeId);
			var codeId = findCodeQuery.UniqueResult<uint>();
			if(codeId == 0)
			{
				throw new EdoCodePoolMissingCodeException($"В пуле не найден код для gtin {gtin}");
			}
			return (int)codeId;
		}

		public virtual async Task<int> TakeCode(string gtin, CancellationToken cancellationToken, DateTime? addingTimeNotAfter = null)
		{
			var selectCodeQuery = GetSelectCodeQuery(gtin, addingTimeNotAfter);
			var codeToTakeId = await selectCodeQuery.UniqueResultAsync<uint>(cancellationToken);

			var findCodeQuery = GetTakeCodeQuery(codeToTakeId);
			var codeId = await findCodeQuery.UniqueResultAsync<uint>(cancellationToken);
			if(codeId == 0)
			{
				var extraMessage = addingTimeNotAfter.HasValue ? $" с датой добавления до {addingTimeNotAfter.Value}" : string.Empty;
				throw new EdoCodePoolMissingCodeException($"В пуле не найден код для gtin {gtin}{extraMessage}");
			}
			return (int)codeId;
		}

		public virtual async Task<IList<int>> TakeCodes(string gtin, int count, CancellationToken cancellationToken, DateTime? addingTimeNotAfter = null)
		{
			if(count <= 0)
			{
				throw new ArgumentException("Количество кодов должно быть больше 0", nameof(count));
			}

			var selectCodesQuery = GetSelectCodesQuery(gtin, count, addingTimeNotAfter);
			var codeIdsToTake = await selectCodesQuery.ListAsync<uint>(cancellationToken);

			if(!codeIdsToTake.Any())
			{
				var extraMessage = addingTimeNotAfter.HasValue ? $" с датой добавления до {addingTimeNotAfter.Value}" : string.Empty;
				throw new EdoCodePoolMissingCodeException($"В пуле не найдены коды для gtin {gtin}{extraMessage}");
			}

			var deleteQuery = GetDeleteCodesQuery(codeIdsToTake);
			var deletedCodeIds = await deleteQuery.ListAsync<uint>(cancellationToken);

			return deletedCodeIds.Select(id => (int)id).ToList();
		}

		protected virtual IQuery GetSelectCodeQuery(string gtin, DateTime? addingTimeNotAfter = null)
		{
			var dateFilter = addingTimeNotAfter.HasValue ? " AND adding_time <= :adding_time" : string.Empty;
			var sql = $@"
				SELECT id FROM {_poolTableName}
				WHERE gtin = :gtin
					AND expiration_date > NOW(){dateFilter}
				ORDER BY has_check_code ASC
				LIMIT 1
				FOR UPDATE SKIP LOCKED";

			var query = UoW.Session.CreateSQLQuery(sql)
				.SetParameter("gtin", gtin);

			if(addingTimeNotAfter.HasValue)
			{
				query.SetParameter("adding_time", addingTimeNotAfter.Value);
			}

			return query;
		}

		private IQuery GetTakeCodeQuery(uint codeId)
		{
			var sql = $@"
				DELETE FROM {_poolTableName}
				WHERE id = :code_id
				RETURNING code_id";

			var query = UoW.Session.CreateSQLQuery(sql)
				.SetParameter("code_id", codeId);
			return query;
		}

		protected virtual IQuery GetSelectCodesQuery(string gtin, int count, DateTime? addingTimeNotAfter = null)
		{
			var dateFilter = addingTimeNotAfter.HasValue ? " AND adding_time <= :adding_time" : string.Empty;
			var sql = $@"
				SELECT id FROM {_poolTableName}
				WHERE gtin = :gtin
					AND expiration_date > NOW(){dateFilter}
				ORDER BY has_check_code ASC
				LIMIT :count
				FOR UPDATE SKIP LOCKED";

			var query = UoW.Session.CreateSQLQuery(sql)
				.SetParameter("gtin", gtin)
				.SetParameter("count", count);

			if(addingTimeNotAfter.HasValue)
			{
				query.SetParameter("adding_time", addingTimeNotAfter.Value);
			}

			return query;
		}

		private IQuery GetDeleteCodesQuery(IEnumerable<uint> codeIds)
		{
			var ids = string.Join(",", codeIds);
			var sql = $@"
				DELETE FROM {_poolTableName}
				WHERE id IN ({ids})
				RETURNING code_id";

			return UoW.Session.CreateSQLQuery(sql);
		}

		public virtual void RemoveCode(int codeId)
		{
			GetRemoveCodeQuery(codeId).ExecuteUpdate();
		}

		public virtual async Task RemoveCodeAsync(int codeId, CancellationToken cancellationToken)
		{
			await GetRemoveCodeQuery(codeId).ExecuteUpdateAsync(cancellationToken);
		}

		public virtual async Task RemoveCodeByGtinAndSerialAsync(string gtin, string serialNumber, CancellationToken cancellationToken)
		{
			if(string.IsNullOrWhiteSpace(gtin) || string.IsNullOrWhiteSpace(serialNumber))
			{
				return;
			}

			await GetRemoveCodeByGtinAndSerialQuery(gtin, serialNumber).ExecuteUpdateAsync(cancellationToken);
		}

		private IQuery GetRemoveCodeQuery(int codeId)
		{
			var sql = $@"
				DELETE FROM {_poolTableName}
				WHERE code_id = :code_id";

			return UoW.Session.CreateSQLQuery(sql)
				.SetParameter("code_id", codeId);
		}

		private IQuery GetRemoveCodeByGtinAndSerialQuery(string gtin, string serialNumber)
		{
			var sql = $@"
				DELETE FROM {_poolTableName}
				WHERE code_id IN (
					SELECT tmic.id
					FROM true_mark_identification_code tmic
					WHERE tmic.gtin = :gtin
						AND tmic.serial_number = :serial_number
						AND tmic.is_invalid = 0
				)";

			return UoW.Session.CreateSQLQuery(sql)
				.SetParameter("gtin", gtin)
				.SetParameter("serial_number", serialNumber);
		}

		private void SetSessionTimeout(IUnitOfWork uow)
		{
			uow.Session.CreateSQLQuery("SET SESSION wait_timeout = 30;").ExecuteUpdate();
		}
	}
}
