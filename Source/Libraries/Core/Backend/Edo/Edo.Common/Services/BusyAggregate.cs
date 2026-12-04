using Edo.Common.Aggregation;
using System;
using Vodovoz.Core.Domain.TrueMark;

namespace Edo.Common.Services
{
	/// <summary>
	/// Агрегат, бутылка которого использована в другом заказе
	/// </summary>
	public class BusyAggregate
	{
		public BusyAggregate(TrueMarkAnyCode aggregate, CodeUsageInOtherOrder usage)
		{
			Aggregate = aggregate ?? throw new ArgumentNullException(nameof(aggregate));
			Usage = usage ?? throw new ArgumentNullException(nameof(usage));

			if(aggregate.IsTrueMarkIdentificationCode)
			{
				throw new ArgumentException("Агрегатом может быть только групповой или транспортный код", nameof(aggregate));
			}
		}

		/// <summary>
		/// Групповой или транспортный код
		/// </summary>
		public TrueMarkAnyCode Aggregate { get; }

		/// <summary>
		/// Первая найденная бутылка агрегата, использованная в другом заказе
		/// </summary>
		public CodeUsageInOtherOrder Usage { get; }

		/// <summary>
		/// Вид агрегата
		/// </summary>
		public AggregateKind Kind => Aggregate.IsTrueMarkTransportCode ? AggregateKind.Transport : AggregateKind.Group;

		/// <summary>
		/// Код агрегата: у группового кода - IdentificationCode, у транспортного - RawCode
		/// </summary>
		public string AggregateCode => Aggregate.IsTrueMarkTransportCode
			? Aggregate.TrueMarkTransportCode.RawCode
			: Aggregate.TrueMarkGroupCode.IdentificationCode;
	}
}
