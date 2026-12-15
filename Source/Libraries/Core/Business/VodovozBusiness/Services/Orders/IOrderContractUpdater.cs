using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Results;
using Vodovoz.Domain.Orders;
using Vodovoz.Domain.Organizations;

namespace VodovozBusiness.Services.Orders
{
	/// <summary>
	/// Контракт сервиса по обновлению контракта/договора заказа
	/// </summary>
	public interface IOrderContractUpdater
	{
		/// <summary>
		/// Обновление договора в заказе
		/// </summary>
		/// <param name="uow">UnitOfWork</param>
		/// <param name="order">Заказ</param>
		/// <param name="onPaymentTypeChanged"><c>true</c> менялся тип оплаты, <c>false</c> не менялся тип оплаты</param>
		void UpdateContract(IUnitOfWork uow, Order order, bool onPaymentTypeChanged = false);
		/// <summary>
		/// Принудительное обновление договора
		/// </summary>
		/// <param name="uow">UnitOfWork</param>
		/// <param name="order">Заказ</param>
		/// <param name="organization">Организация, под которую нужен договор</param>
		void ForceUpdateContract(IUnitOfWork uow, Order order, Organization organization = null);
		/// <summary>
		/// Обновление или создание нового договора
		/// </summary>
		/// <param name="uow">UnitOfWork</param>
		/// <param name="order">Заказ</param>
		/// <param name="organization">Организация, под которую нужен договор</param>
		void UpdateOrCreateContract(IUnitOfWork uow, Order order, Organization organization = null);

		/// <summary>
		/// Получение организации по форме оплаты (игнорируя организацию заказа и клиента)
		/// </summary>
		/// <param name="uow">UnitOfWork</param>
		/// <param name="order">Заказ</param>
		/// <returns>Организация, соответствующая форме оплаты и настройкам</returns>
		Organization GetOrganizationByPaymentType(IUnitOfWork uow, Order order);

		/// <summary>
		/// Замена организации договора на организацию по форме оплаты,
		/// если по заказу ожидается чек, а у текущей организации нет кассового аппарата
		/// </summary>
		/// <param name="uow">UnitOfWork</param>
		/// <param name="order">Заказ</param>
		/// <returns>Результат операции</returns>
		Result TryReplaceOrganizationWithoutCashBoxByPaymentType(IUnitOfWork uow, Order order);
	}
}
