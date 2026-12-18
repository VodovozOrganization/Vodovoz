using System.Collections.Generic;
using QS.DomainModel.UoW;
using Vodovoz.Domain.Client;

namespace VodovozBusiness.Services.Orders
{
	/// <summary>
	/// Данные для проверки заказа на возможного халявщика
	/// </summary>
	public sealed class FreeLoaderCheckRequest
	{
		/// <summary>
		/// Unit of work
		/// </summary>
		public IUnitOfWork UnitOfWork { get; set; }

		/// <summary>
		/// Номер текущего заказа для исключения из выборки
		/// </summary>
		public int OrderId { get; set; }

		/// <summary>
		/// Самовывоз
		/// </summary>
		public bool IsSelfDelivery { get; set; }

		/// <summary>
		/// Точка доставки
		/// </summary>
		public DeliveryPoint DeliveryPoint { get; set; }

		/// <summary>
		/// Телефоны для проверки
		/// </summary>
		public IEnumerable<string> PhoneNumbers { get; set; }
	}
}
