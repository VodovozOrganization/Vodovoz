using OneOf;
using System;
using System.Collections.Generic;
using System.Linq;
using Vodovoz.Core.Domain.Edo;

namespace Vodovoz.Core.Domain.TrueMark
{
	/// <summary>
	/// Любой из кодов честного знака:
	/// <list type="bullet">
	/// <item>
	///		<term>КИ</term>
	///		<description>Код идентификации <see cref="TrueMarkIdentificationCode"/></description>
	///	</item>
	/// <item>
	///		<term>КИГУ</term>
	///		<description>Код идентификации групповой упаковки <see cref="TrueMarkGroupCode"/></description>
	///	</item>
	/// <item>
	///		<term>КИТУ</term>
	///		<description>Код идентификации транспортной упаковки <see cref="TrueMarkTransportCode"/></description>
	///	</item>
	/// </list>
	/// </summary>
	public class TrueMarkAnyCode : OneOfBase<TrueMarkTransportCode, TrueMarkGroupCode, TrueMarkIdentificationCode>
	{
		protected TrueMarkAnyCode(OneOf<TrueMarkTransportCode, TrueMarkGroupCode, TrueMarkIdentificationCode> oneOf) : base(oneOf)
		{
		}

		public static implicit operator TrueMarkAnyCode(TrueMarkTransportCode value) => new TrueMarkAnyCode(value);

		public static implicit operator TrueMarkAnyCode(TrueMarkGroupCode value) => new TrueMarkAnyCode(value);

		public static implicit operator TrueMarkAnyCode(TrueMarkIdentificationCode value) => new TrueMarkAnyCode(value);

		public bool IsTrueMarkTransportCode => IsT0;

		public bool IsTrueMarkGroupCode => IsT1;

		public bool IsTrueMarkIdentificationCode => IsT2;

		public TrueMarkTransportCode TrueMarkTransportCode => AsT0;

		public TrueMarkGroupCode TrueMarkGroupCode => AsT1;

		public TrueMarkIdentificationCode TrueMarkIdentificationCode => AsT2;

		public void AddInnerTrueMarkAnyCodes(IEnumerable<TrueMarkAnyCode> innerCodes)
		{
			foreach(var code in innerCodes)
			{
				AddInnerTrueMarkAnyCode(code);
			}
		}

		public void AddInnerTrueMarkAnyCode(TrueMarkAnyCode innerCode)
		{
			Match(
				transportCode =>
				{
					innerCode.Match(
						innerTransportCode =>
						{
							transportCode.AddInnerTransportCode(innerTransportCode);
							return true;
						},
						innerGroupCode =>
						{
							transportCode.AddInnerGroupCode(innerGroupCode);
							return true;
						},
						innerIdentificationCode =>
						{
							transportCode.AddInnerIdentificationCode(innerIdentificationCode);
							return true;
						});

					return true;
				},
				groupCode =>
				{
					innerCode.Match(
						innerTransportCode =>
						{
							throw new InvalidOperationException("Нельзя добавить транспортный код внуть группового кода");
						},
						innerGroupCode =>
						{
							groupCode.AddInnerGroupCode(innerGroupCode);
							return true;
						},
						innerIdentificationCode =>
						{
							groupCode.AddInnerIdentificationCode(innerIdentificationCode);
							return true;
						});

					return true;
				},
				identificationCode =>
				{
					throw new InvalidOperationException("Нельзя добавить коды внуть кода экземпляра");
				});
		}

		/// <summary>
		/// Код и все вложенные в него коды на всех уровнях, начиная с самого кода
		/// </summary>
		public IEnumerable<TrueMarkAnyCode> GetAllCodes() =>
			Match(
				transportCode => transportCode.GetAllCodes(),
				groupCode => groupCode.GetAllCodes(),
				identificationCode => new TrueMarkAnyCode[] { identificationCode });

		/// <summary>
		/// Прямые вложенные коды: у транспортного кода - транспортные, групповые и экземплярные, у группового - групповые
		/// и экземплярные, у экземплярного - нет
		/// </summary>
		public IReadOnlyList<TrueMarkAnyCode> GetInnerCodes() =>
			Match(
				transportCode => transportCode.InnerTransportCodes.Select(x => (TrueMarkAnyCode)x)
					.Concat(transportCode.InnerGroupCodes.Select(x => (TrueMarkAnyCode)x))
					.Concat(transportCode.InnerIdentificationCodes.Select(x => (TrueMarkAnyCode)x))
					.ToList(),
				groupCode => groupCode.InnerGroupCodes.Select(x => (TrueMarkAnyCode)x)
					.Concat(groupCode.InnerIdentificationCodes.Select(x => (TrueMarkAnyCode)x))
					.ToList(),
				identificationCode => (IReadOnlyList<TrueMarkAnyCode>)Array.Empty<TrueMarkAnyCode>());

		/// <summary>
		/// Экземплярные коды на всех уровнях: сам код, если он экземплярный, иначе вложенные
		/// </summary>
		public IEnumerable<TrueMarkIdentificationCode> GetAllIdentificationCodes() =>
			GetAllCodes()
				.Where(x => x.IsTrueMarkIdentificationCode)
				.Select(x => x.TrueMarkIdentificationCode);

		/// <summary>
		/// Агрегатные коды (сам код и вложенные в него групповые и транспортные коды), в составе которых на любом уровне
		/// есть хотя бы один из указанных экземплярных кодов
		/// </summary>
		/// <param name="identificationCodeIds">Id экземплярных кодов</param>
		/// <returns>Групповые и транспортные коды, вложенные - раньше внешних</returns>
		public IReadOnlyList<TrueMarkAnyCode> GetAggregateCodesContaining(IEnumerable<int> identificationCodeIds)
		{
			if(identificationCodeIds is null)
			{
				throw new ArgumentNullException(nameof(identificationCodeIds));
			}

			var aggregates = new List<TrueMarkAnyCode>();

			CollectAggregateCodesContaining(this, new HashSet<int>(identificationCodeIds), aggregates);

			return aggregates;
		}

		private static bool CollectAggregateCodesContaining(
			TrueMarkAnyCode code,
			HashSet<int> identificationCodeIds,
			List<TrueMarkAnyCode> aggregates)
		{
			if(code.IsTrueMarkIdentificationCode)
			{
				return identificationCodeIds.Contains(code.TrueMarkIdentificationCode.Id);
			}

			var containsCodes = false;

			// Обходятся все вложенные коды, чтобы собрать и вложенные агрегатные коды
			foreach(var innerCode in code.GetInnerCodes())
			{
				containsCodes |= CollectAggregateCodesContaining(innerCode, identificationCodeIds, aggregates);
			}

			if(containsCodes)
			{
				aggregates.Add(code);
			}

			return containsCodes;
		}
	}
}
