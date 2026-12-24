using Autofac;

namespace VodovozBusiness.Factories
{
	/// <summary>
	/// Фабрика получения скоупа от рута
	/// </summary>
	public interface IScopeFromRootFactory
	{
		/// <summary>
		/// Открытие нового скоупа от рута
		/// </summary>
		/// <returns></returns>
		ILifetimeScope BeginLifetimeScope();
	}
}
