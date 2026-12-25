using System;
using QS.DomainModel.Entity;

namespace Vodovoz.Core.Domain.Documents
{
	/// <summary>
	/// Сохранённый refresh-токен Диадока
	/// </summary>
	public class DiadocRefreshToken : PropertyChangedBase, IDomainObject
	{
		/// <summary>
		/// Идентификатор
		/// </summary>
		public virtual int Id { get; set; }

		/// <summary>
		/// Ключ интеграции (контур, клиент, ящик)
		/// </summary>
		public virtual string TokenKey { get; set; }

		/// <summary>
		/// Refresh-токен
		/// </summary>
		public virtual string RefreshToken { get; set; }

		/// <summary>
		/// Время последнего обновления
		/// </summary>
		public virtual DateTime UpdatedTime { get; set; }
	}
}
