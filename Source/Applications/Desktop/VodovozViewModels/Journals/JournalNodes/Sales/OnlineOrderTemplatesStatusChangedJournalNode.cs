using System;
using System.Text;
using QS.Project.Journal;
using Vodovoz.Core.Domain.Sale;

namespace Vodovoz.ViewModels.Journals.JournalNodes.Sales
{
	public class OnlineOrderTemplatesStatusChangedJournalNode : JournalEntityNodeBase
	{
		private DateTime _statusChangedAt;
		private string _initiator;
		
		public override string Title { get; }
		
		/// <summary>
		/// Идентификатор шаблона автозаказа
		/// </summary>
		public int TemplateId { get; set; }
		
		/// <summary>
		/// Наименование клиента
		/// </summary>
		public string CounterpartyName { get; set; }
		
		/// <summary>
		/// Фамилия и инициалы сотрудника
		/// </summary>
		public string EmployeeName { get; set; }

		/// <summary>
		/// Дата и время изменения
		/// </summary>
		public DateTime StatusChangedAt
		{
			get => _statusChangedAt;
			set
			{
				_statusChangedAt = value;
				StatusChangedAtText = _statusChangedAt.ToString();
			}
		}

		/// <summary>
		/// Дата и время изменения(строкой)
		/// </summary>
		public string StatusChangedAtText { get; private set; }
		
		/// <summary>
		/// Тип события
		/// </summary>
		public OnlineOrderTemplateStatusChangedType StatusChangedType { get; set; }

		/// <summary>
		/// Инициатор
		/// </summary>
		public string Initiator
		{
			get
			{
				if(_initiator is null)
				{
					var sb = new StringBuilder();
					
					if(CounterpartyName != null)
					{
						sb.Append("Клиент:");
						sb.Append('\n');
						sb.Append(CounterpartyName);
					}
					else if(EmployeeName != null)
					{
						sb.Append("Сотрудник:");
						sb.Append('\n');
						sb.Append(EmployeeName);
					}
					else
					{
						sb.Append("Неизвестный");
					}
					
					_initiator = sb.ToString();
				}
				
				return _initiator;
			}
		}

		/// <summary>
		/// Статус шаблона
		/// </summary>
		public OnlineOrderTemplateStatus TemplateStatus { get; set; }
		
		/// <summary>
		/// Причина архивации
		/// </summary>
		public string ArchivingReason { get; set; }
		
		/// <summary>
		/// Идентификатор онлайн заказа, по которому был создан шаблон
		/// </summary>
		public int SourceOnlineOrderId { get; set; }
	}
}
