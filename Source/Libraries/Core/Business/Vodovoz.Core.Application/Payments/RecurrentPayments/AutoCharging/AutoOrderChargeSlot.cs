using System;

namespace Vodovoz.Core.Application.Payments.RecurrentPayments.AutoCharging
{
	/// <summary>
	/// Слот попытки списания: момент времени и номер попытки (позиция в таймлайне, 1..N).
	/// </summary>
	public sealed class AutoOrderChargeSlot
	{
		/// <summary>
		/// Номер попытки по таймлайну (1..N).
		/// </summary>
		public int AttemptNumber { get; }

		/// <summary>
		/// Момент, когда попытка должна состояться.
		/// </summary>
		public DateTime SlotTime { get; }

		public AutoOrderChargeSlot(int attemptNumber, DateTime slotTime)
		{
			AttemptNumber = attemptNumber;
			SlotTime = slotTime;
		}
	}
}
