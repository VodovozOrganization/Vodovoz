using System;
using QS.DomainModel.Entity;

namespace Vodovoz.Core.Domain.Documents
{
	/// <summary>
	/// Состояние отношений с контрагентом в Диадоке
	/// </summary>
	public class DiadocCounteragent : PropertyChangedBase, IDomainObject
	{
		private DateTime _creationTime;
		private string _counteragentBoxId;
		private string _inn;
		private string _kpp;
		private string _name;
		private string _status;
		private string _messageToCounteragent;
		private DateTime? _lastEventTime;
		private string _lastEventIndexKey;
		private string _lastEventId;
		private DateTime? _invitationSentTime;
		private string _errorMessage;

		/// <summary>
		/// Идентификатор
		/// </summary>
		public virtual int Id { get; set; }

		/// <summary>
		/// Время создания
		/// </summary>
		public virtual DateTime CreationTime
		{
			get => _creationTime;
			set => SetField(ref _creationTime, value);
		}

		/// <summary>
		/// Идентификатор ящика контрагента
		/// </summary>
		public virtual string CounteragentBoxId
		{
			get => _counteragentBoxId;
			set => SetField(ref _counteragentBoxId, value);
		}

		/// <summary>
		/// ИНН контрагента
		/// </summary>
		public virtual string Inn
		{
			get => _inn;
			set => SetField(ref _inn, value);
		}

		/// <summary>
		/// КПП контрагента
		/// </summary>
		public virtual string Kpp
		{
			get => _kpp;
			set => SetField(ref _kpp, value);
		}

		/// <summary>
		/// Наименование контрагента
		/// </summary>
		public virtual string Name
		{
			get => _name;
			set => SetField(ref _name, value);
		}

		/// <summary>
		/// Статус отношений с контрагентом
		/// </summary>
		public virtual string Status
		{
			get => _status;
			set => SetField(ref _status, value);
		}

		/// <summary>
		/// Сообщение контрагенту при отправке приглашения
		/// </summary>
		public virtual string MessageToCounteragent
		{
			get => _messageToCounteragent;
			set => SetField(ref _messageToCounteragent, value);
		}

		/// <summary>
		/// Время последнего обработанного события
		/// </summary>
		public virtual DateTime? LastEventTime
		{
			get => _lastEventTime;
			set => SetField(ref _lastEventTime, value);
		}

		/// <summary>
		/// Ключ последнего обработанного события
		/// </summary>
		public virtual string LastEventIndexKey
		{
			get => _lastEventIndexKey;
			set => SetField(ref _lastEventIndexKey, value);
		}

		/// <summary>
		/// Идентификатор последнего обработанного события
		/// </summary>
		public virtual string LastEventId
		{
			get => _lastEventId;
			set => SetField(ref _lastEventId, value);
		}

		/// <summary>
		/// Время отправки приглашения
		/// </summary>
		public virtual DateTime? InvitationSentTime
		{
			get => _invitationSentTime;
			set => SetField(ref _invitationSentTime, value);
		}

		/// <summary>
		/// Сообщение об ошибке
		/// </summary>
		public virtual string ErrorMessage
		{
			get => _errorMessage;
			set => SetField(ref _errorMessage, value);
		}
	}
}
