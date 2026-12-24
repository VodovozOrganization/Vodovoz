using Autofac;
using VodovozBusiness.Factories;

namespace Vodovoz.Factories
{
	/// <inheritdoc/>
	public class ScopeFromRootFactory : IScopeFromRootFactory
	{
		/// <inheritdoc/>
		public ILifetimeScope BeginLifetimeScope()
		{
			return Startup.AppDIContainer.BeginLifetimeScope();
		}
	}
}
