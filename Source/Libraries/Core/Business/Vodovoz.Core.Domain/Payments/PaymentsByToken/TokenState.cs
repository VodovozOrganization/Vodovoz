using System.ComponentModel.DataAnnotations;

namespace Vodovoz.Core.Domain.Payments.PaymentsByToken
{
	/// <summary>
	/// Состояние токена
	/// </summary>
	public enum TokenState
	{
		/// <summary>
		/// Токен привязан и рабочий
		/// </summary>
		[Display(Name = "Токен привязан")]
		Attached,
		
		/// <summary>
		/// Токен испорчен (жёсткий отказ, недействительная привязка) — автосписания по нему прекращены
		/// </summary>
		[Display(Name = "Токен испорчен")]
		Problem
	}
}
