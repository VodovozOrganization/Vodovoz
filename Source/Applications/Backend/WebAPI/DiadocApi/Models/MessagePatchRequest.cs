using System.Collections.Generic;

namespace DiadocApi.Models
{
	/// <summary>
	/// Запрос дополнения к сообщению
	/// </summary>
	public class MessagePatchRequest
	{
		/// <summary>
		/// Идентификатор ЭДО-аккаунта (ящика), которому адресовано сообщение
		/// </summary>
		public string EdoAccountId { get; set; }

		/// <summary>
		/// Идентификатор сообщения
		/// </summary>
		public string MessageId { get; set; }

		/// <summary>
		/// Извещения о получении
		/// </summary>
		public List<SignedAttachmentModel> Receipts { get; set; } = new List<SignedAttachmentModel>();

		/// <summary>
		/// Предложения об аннулировании
		/// </summary>
		public List<SignedAttachmentModel> RevocationRequests { get; set; } = new List<SignedAttachmentModel>();

		/// <summary>
		/// Отказы от подписи
		/// </summary>
		public List<SignedAttachmentModel> SignatureRejections { get; set; } = new List<SignedAttachmentModel>();
	}
}
