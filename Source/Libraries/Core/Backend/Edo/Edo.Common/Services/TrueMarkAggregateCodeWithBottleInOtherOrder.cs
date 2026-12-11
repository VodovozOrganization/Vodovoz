using Edo.Common.Aggregation;
using System;
using Vodovoz.Core.Data.Repositories;
using Vodovoz.Core.Domain.TrueMark;

namespace Edo.Common.Services
{
	/// <summary>
	/// Агрегатный код (групповой или транспортный), бутылка которого на любом уровне использована в другом заказе
	/// </summary>
	public class TrueMarkAggregateCodeWithBottleInOtherOrder
	{
		public TrueMarkAggregateCodeWithBottleInOtherOrder(TrueMarkAnyCode code, TrueMarkResultCodeUsageNode usage)
		{
			Code = code ?? throw new ArgumentNullException(nameof(code));
			Usage = usage ?? throw new ArgumentNullException(nameof(usage));

			if(code.IsTrueMarkIdentificationCode)
			{
				throw new ArgumentException("Агрегатным может быть только групповой или транспортный код", nameof(code));
			}
		}

		/// <summary>
		/// Групповой или транспортный код
		/// </summary>
		public TrueMarkAnyCode Code { get; }

		/// <summary>
		/// Первая найденная бутылка агрегатного кода, использованная в другом заказе
		/// </summary>
		public TrueMarkResultCodeUsageNode Usage { get; }

		/// <summary>
		/// Вид агрегатного кода
		/// </summary>
		public TrueMarkAggregateCodeKind Kind => Code.IsTrueMarkTransportCode
			? TrueMarkAggregateCodeKind.Transport
			: TrueMarkAggregateCodeKind.Group;

		/// <summary>
		/// Код для журнала и текстов: у группового кода - IdentificationCode, у транспортного - RawCode
		/// </summary>
		public string DisplayCode => Code.IsTrueMarkTransportCode
			? Code.TrueMarkTransportCode.RawCode
			: Code.TrueMarkGroupCode.IdentificationCode;
	}
}
