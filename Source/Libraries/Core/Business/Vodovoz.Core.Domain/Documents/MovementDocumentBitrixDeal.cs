using System;
using System.ComponentModel.DataAnnotations;
using QS.DomainModel.Entity;

namespace Vodovoz.Core.Domain.Documents
{
	/// <summary>
	/// Запись на создание сделки в Битрикс24 по перемещению
	/// </summary>
	[Appellative(
		Gender = GrammaticalGender.Feminine,
		Nominative = "сделка битрикс по складскому перемещению",
		NominativePlural = "сделки битрикс по складскому перемещению")]
	public class MovementDocumentBitrixDeal : PropertyChangedBase, IDomainObject
	{
		private const int _lastErrorMaxLength = 1000;

		private int _id;
		private int _movementDocumentId;
		private MovementDocumentBitrixRequestStatus _status = MovementDocumentBitrixRequestStatus.DealNotCreated;
		private DateTime _creationDate;
		private DateTime? _lastUpdateDate;
		private long? _bitrixItemId;
		private string _lastError;

		/// <summary>
		/// Идентификатор
		/// </summary>
		[Display(Name = "Идентификатор")]
		public virtual int Id
		{
			get => _id;
			set => SetField(ref _id, value);
		}

		/// <summary>
		/// Идентификатор документа перемещения
		/// </summary>
		[Display(Name = "Идентификатор документа перемещения")]
		public virtual int MovementDocumentId
		{
			get => _movementDocumentId;
			set => SetField(ref _movementDocumentId, value);
		}

		/// <summary>
		/// Статус сделки
		/// </summary>
		[Display(Name = "Статус сделки")]
		public virtual MovementDocumentBitrixRequestStatus Status
		{
			get => _status;
			set => SetField(ref _status, value);
		}

		/// <summary>
		/// Дата создания
		/// </summary>
		[Display(Name = "Дата создания")]
		public virtual DateTime CreationDate
		{
			get => _creationDate;
			set => SetField(ref _creationDate, value);
		}

		/// <summary>
		/// Дата последнего изменения записи
		/// </summary>
		[Display(Name = "Дата обновления")]
		public virtual DateTime? LastUpdateDate
		{
			get => _lastUpdateDate;
			set => SetField(ref _lastUpdateDate, value);
		}

		/// <summary>
		/// Идентификатор сделки в Битрикс24
		/// </summary>
		[Display(Name = "Идентификатор сделки в Битрикс24")]
		public virtual long? BitrixItemId
		{
			get => _bitrixItemId;
			set => SetField(ref _bitrixItemId, value);
		}

		/// <summary>
		/// Причина ошибки при обработке сделки
		/// </summary>
		[Display(Name = "Ошибка")]
		public virtual string LastError
		{
			get => _lastError;
			set => SetField(ref _lastError, LimitLastError(value));
		}

		private static string LimitLastError(string value)
		{
			if(value == null || value.Length <= _lastErrorMaxLength)
			{
				return value;
			}

			return value.Substring(0, _lastErrorMaxLength);
		}
	}
}
