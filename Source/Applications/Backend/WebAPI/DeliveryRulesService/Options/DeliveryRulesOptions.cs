namespace DeliveryRulesService.Options
{
	public class DeliveryRulesOptions
	{
		public const string Path = "ApiSettings";

		public FastDeliveryDistrictEnabled FastDeliveryDistrictEnabled { get; set; } = new FastDeliveryDistrictEnabled();
	}

	public class FastDeliveryDistrictEnabled
	{
		public string DistrictName = "невский 2";
		public bool Enabled { get; set; } = false;
	}
}
