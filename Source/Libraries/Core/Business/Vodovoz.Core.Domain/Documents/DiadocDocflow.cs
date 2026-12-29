using System;
using QS.DomainModel.Entity;

namespace Vodovoz.Core.Domain.Documents
{
	/// <summary>
	/// Документооборот в Диадоке
	/// </summary>
	public class DiadocDocflow : PropertyChangedBase, IDomainObject
	{
		private DateTime _creationTime;
		private int _edoDocumentId;
		private string _messageId;
		private string _entityId;
		private string _counteragentBoxId;
		private string _typeNamedId;
		private string _function;
		private string _version;
		private int? _workflowId;
		private string _title;
		private string _documentDirection;
		private bool _isReceived;
		private string _lastEventId;
		private DateTime? _lastEventTime;
		private string _lastEventIndexKey;
		private EdoDocFlowStatus _docFlowState = EdoDocFlowStatus.NotStarted;
		private DateTime? _stateChangeTime;
		private string _errorMessage;
		private string _statusText;
		private TrueMarkTraceabilityStatus? _trueMarkTraceabilityStatus;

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
		/// Идентификатор документа ЭДО на нашей стороне
		/// </summary>
		public virtual int EdoDocumentId
		{
			get => _edoDocumentId;
			set => SetField(ref _edoDocumentId, value);
		}

		/// <summary>
		/// Идентификатор сообщения в Диадоке
		/// </summary>
		public virtual string MessageId
		{
			get => _messageId;
			set => SetField(ref _messageId, value);
		}

		/// <summary>
		/// Идентификатор сущности документа в Диадоке
		/// </summary>
		public virtual string EntityId
		{
			get => _entityId;
			set => SetField(ref _entityId, value);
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
		/// Тип документа
		/// </summary>
		public virtual string TypeNamedId
		{
			get => _typeNamedId;
			set => SetField(ref _typeNamedId, value);
		}

		/// <summary>
		/// Функция документа
		/// </summary>
		public virtual string Function
		{
			get => _function;
			set => SetField(ref _function, value);
		}

		/// <summary>
		/// Версия формата документа
		/// </summary>
		public virtual string Version
		{
			get => _version;
			set => SetField(ref _version, value);
		}

		/// <summary>
		/// Идентификатор вида документооборота
		/// </summary>
		public virtual int? WorkflowId
		{
			get => _workflowId;
			set => SetField(ref _workflowId, value);
		}

		/// <summary>
		/// Заголовок документа
		/// </summary>
		public virtual string Title
		{
			get => _title;
			set => SetField(ref _title, value);
		}

		/// <summary>
		/// Направление документа
		/// </summary>
		public virtual string DocumentDirection
		{
			get => _documentDirection;
			set => SetField(ref _documentDirection, value);
		}

		/// <summary>
		/// Доставлено
		/// </summary>
		public virtual bool IsReceived
		{
			get => _isReceived;
			set => SetField(ref _isReceived, value);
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
		/// Время последнего обработанного события
		/// </summary>
		public virtual DateTime? LastEventTime
		{
			get => _lastEventTime;
			set => SetField(ref _lastEventTime, value);
		}

		/// <summary>
		/// Ключ для постраничного опроса событий
		/// </summary>
		public virtual string LastEventIndexKey
		{
			get => _lastEventIndexKey;
			set => SetField(ref _lastEventIndexKey, value);
		}

		/// <summary>
		/// Текущее состояние документооборота
		/// </summary>
		public virtual EdoDocFlowStatus DocFlowState
		{
			get => _docFlowState;
			set => SetField(ref _docFlowState, value);
		}

		/// <summary>
		/// Время изменения текущего состояния
		/// </summary>
		public virtual DateTime? StateChangeTime
		{
			get => _stateChangeTime;
			set => SetField(ref _stateChangeTime, value);
		}

		/// <summary>
		/// Сообщение об ошибке текущего состояния
		/// </summary>
		public virtual string ErrorMessage
		{
			get => _errorMessage;
			set => SetField(ref _errorMessage, value);
		}

		/// <summary>
		/// Текстовый статус документооборота из Диадока
		/// </summary>
		public virtual string StatusText
		{
			get => _statusText;
			set => SetField(ref _statusText, value);
		}

		/// <summary>
		/// Статус прослеживаемости в ЧЗ текущего состояния
		/// </summary>
		public virtual TrueMarkTraceabilityStatus? TrueMarkTraceabilityStatus
		{
			get => _trueMarkTraceabilityStatus;
			set => SetField(ref _trueMarkTraceabilityStatus, value);
		}
	}
}
