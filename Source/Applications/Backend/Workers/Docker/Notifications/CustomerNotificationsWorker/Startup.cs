using CustomerNotificationsWorker.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Vodovoz.Services.Notifications;

namespace CustomerNotificationsWorker
{
	/// <summary>
	/// Веб-хостинг для приёма вебхуков ботов: привязка клиентов к мессенджерам
	/// </summary>
	public class Startup
	{
		public Startup(IConfiguration configuration)
		{
			Configuration = configuration;
		}

		public IConfiguration Configuration { get; }

		public void ConfigureServices(IServiceCollection services)
		{
			services.AddControllers();

			services.Configure<MessengerWebhooksOptions>(
				Configuration.GetSection(MessengerWebhooksOptions.Path));

			services.AddScoped<IMessengerBindingService, MessengerBindingService>();
		}

		public void Configure(IApplicationBuilder app)
		{
			app.UseRouting();
			app.UseEndpoints(endpoints => endpoints.MapControllers());
		}
	}
}
