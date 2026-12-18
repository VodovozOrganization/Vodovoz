namespace DeliveryRulesService.Options
{
	/// <summary>
	/// Настройки для апи
	/// </summary>
	public class DeliveryRulesOptions
	{
		public const string Path = "ApiSettings";

		/// <summary>
		/// Доступность ДЗЧ по определенному району
		/// </summary>
		public FastDeliveryDistrictEnabled FastDeliveryDistrictEnabled { get; set; } = new FastDeliveryDistrictEnabled();
	}

	/// <summary>
	/// Доступность ДЗЧ по району
	/// </summary>
	public class FastDeliveryDistrictEnabled
	{
		/// <summary>
		/// Название района
		/// </summary>
		public string DistrictName { get; set; } = "невский 2";

		/// <summary>
		/// Доступность
		/// </summary>
		public bool Enabled { get; set; } = false;
	}
}
