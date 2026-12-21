using MySqlConnector;
using QS.DomainModel.Entity;
using QS.Print;
using QS.Report;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Vodovoz.Core.Domain.Clients;
using Vodovoz.Core.Domain.Employees;
using Vodovoz.Core.Domain.Orders.Documents;
using Vodovoz.Core.Domain.Organizations;

namespace Vodovoz.Core.Domain.Orders.OrdersWithoutShipment
{
	/// <summary>
	/// Базовый класс счета без отгрузки
	/// </summary>
	public abstract class OrderWithoutShipmentEntityBase : PropertyChangedBase, IDomainObject, IPrintableRDLDocument, ISignableDocument
	{
		private int _id;
		private DateTime? _createDate;
		private EmployeeEntity _author;
		private CounterpartyEntity _client;
		private OrganizationEntity _organization;
		private bool _isBillWithoutShipmentSent;
		private bool _hideSignature;
		private int _copiesToPrint = 1;

		/// <summary>
		/// Id счета
		/// </summary>
		public virtual int Id
		{
			get => _id;
			set => SetField(ref _id, value);
		}

		/// <summary>
		/// Дата создания
		/// </summary>
		[Display(Name = "Дата создания")]
		public virtual DateTime? CreateDate
		{
			get => _createDate;
			set => SetField(ref _createDate, value);
		}

		/// <summary>
		/// Создатель счета
		/// </summary>
		[Display(Name = "Создатель заказа")]
		public virtual EmployeeEntity Author
		{
			get => _author;
			set => SetField(ref _author, value);
		}

		/// <summary>
		/// Клиент
		/// </summary>
		[Display(Name = "Клиент")]
		public virtual CounterpartyEntity Client
		{
			get => _client;
			set => SetField(ref _client, value);
		}

		/// <summary>
		/// Организация в счете
		/// </summary>
		[Display(Name = "Организация в счете")]
		public virtual OrganizationEntity Organization
		{
			get => _organization;
			set => SetField(ref _organization, value);
		}

		/// <summary>
		/// Счет отправлен
		/// </summary>
		[Display(Name = "Счет отправлен")]
		public virtual bool IsBillWithoutShipmentSent
		{
			get => _isBillWithoutShipmentSent;
			set => SetField(ref _isBillWithoutShipmentSent, value);
		}

		/// <summary>
		/// Без подписей и печати
		/// </summary>
		[Display(Name = "Без подписей и печати")]
		public virtual bool HideSignature
		{
			get => _hideSignature;
			set => SetField(ref _hideSignature, value);
		}

		/// <summary>
		/// Дата документа
		/// </summary>
		public virtual DateTime? DocumentDate => CreateDate;

		/// <summary>
		/// Наименование счета
		/// </summary>
		public virtual string Name => $"Счет №Ф{Id}";

		/// <summary>
		/// Заголовок счета
		/// </summary>
		public virtual string Title => $"{Name} от {CreateDate:d} {SpecialContractNumber}";

		/// <summary>
		/// Особый договор клиента для розницы
		/// </summary>
		public virtual string SpecialContractNumber => Client.IsForRetail ? Client.GetSpecialContractString() : string.Empty;

		/// <summary>
		/// Тип формата для печати документа
		/// </summary>
		public virtual PrinterType PrintType => PrinterType.RDL;

		/// <summary>
		/// Ориентация страницы для печати документа
		/// </summary>
		public virtual DocumentOrientation Orientation => DocumentOrientation.Portrait;

		/// <summary>
		/// Количество копий для печати
		/// </summary>
		public virtual int CopiesToPrint
		{
			get => _copiesToPrint;
			set => _copiesToPrint = value;
		}

		/// <summary>
		/// Параметры печати
		/// </summary>
		public virtual Dictionary<object, object> Parameters { get; set; }

		/// <summary>
		/// Информация для формирования печатной формы счета
		/// </summary>
		/// <param name="connectionString">Строка подключения к БД</param>
		/// <returns>Информация для формирования отчета</returns>
		public abstract ReportInfo GetReportInfo(string connectionString = null);

		/// <summary>
		/// Создание информации для формирования печатной формы счета
		/// </summary>
		/// <param name="connectionString">Строка подключения к БД</param>
		/// <param name="identifier">Идентификатор отчета</param>
		/// <param name="idParameterName">Имя параметра отчета с Id счета</param>
		/// <returns>Информация для формирования отчета</returns>
		protected virtual ReportInfo CreateReportInfo(string connectionString, string identifier, string idParameterName)
		{
			var reportInfoFactory = new DefaultReportInfoFactory(new MySqlConnectionStringBuilder(connectionString));
			var reportInfo = reportInfoFactory.Create();
			reportInfo.Identifier = identifier;
			reportInfo.Title = Title;
			reportInfo.Parameters = new Dictionary<string, object>
			{
				{ idParameterName, Id },
				{ "special_contract_number", SpecialContractNumber },
				{ "organization_id", Organization.Id },
				{ "hide_signature", HideSignature },
				{ "special", false }
			};

			return reportInfo;
		}
	}
}
