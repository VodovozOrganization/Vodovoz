namespace Vodovoz.Core.Application.Payments.PaymentsByToken.AutoCharging
{
	/// <summary>
	/// Класс генерации ключа блокировки ресурсов для списания по автозаказу
	/// </summary>
	public class AutoOrderChargeResourceLockerKeyBuilder
	{
		private const string _resourceKeyFormat = "autoorder-charge-onlineorder-{0}";
		
		/// <summary>
		/// Получение значения ключа блокировки ресурсов для списания по автозаказу
		/// </summary>
		/// <param name="onlineOrderId">Идентификатор онлайн заказа</param>
		/// <returns></returns>
		public static string Build(int onlineOrderId) => string.Format(_resourceKeyFormat, onlineOrderId);
	}
}
