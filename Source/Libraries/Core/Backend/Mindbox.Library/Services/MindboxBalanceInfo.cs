using System;

namespace Mindbox.Library.Services
{
	/// <summary>
	/// Бонусный баланс клиента из Mindbox
	/// </summary>
	public sealed class MindboxBalanceInfo
	{
		/// <summary>
		/// Признак доступности данных
		/// </summary>
		public bool IsAvailable { get; set; }
		/// <summary>
		/// Текущий баланс баллов
		/// </summary>
		public int Balance { get; set; }
		/// <summary>
		/// Баланс баллов в ожидании
		/// </summary>
		public int Pending { get; set; }
		/// <summary>
		/// Количество баллов с ближайшим сроком истечения
		/// </summary>
		public int? ExpiringAmount { get; set; }
		/// <summary>
		/// Дата ближайшего истечения срока действия баллов
		/// </summary>
		public DateTime? ExpiringDate { get; set; }

		public static MindboxBalanceInfo Zero()
		{
			return new MindboxBalanceInfo { IsAvailable = true };
		}

		public static MindboxBalanceInfo Unavailable()
		{
			return new MindboxBalanceInfo { IsAvailable = false };
		}
	}
}
