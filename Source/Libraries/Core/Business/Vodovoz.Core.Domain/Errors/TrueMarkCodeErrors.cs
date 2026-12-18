using Vodovoz.Core.Domain.Results;

namespace Vodovoz.Core.Domain.Errors
{
	public static class TrueMarkCodeErrors
	{
		/// <summary>
		/// Ошибка получения кода
		/// </summary>
		public static Error TrueMarkCodeParsingError =>
			new Error(
				typeof(TrueMarkCodeErrors),
				nameof(TrueMarkCodeParsingError),
				"Ошибка получения кода");

		/// <summary>
		/// Ошибка получения кода из базы
		/// </summary>
		public static Error MissingPersistedTrueMarkCode =>
			new Error(
				typeof(TrueMarkCodeErrors),
				nameof(MissingPersistedTrueMarkCode),
				"Отсутствует сохраненный код ЧЗ");
		
		/// <summary>
		/// Ошибка валидации строки кода
		/// </summary>
		public static Error TrueMarkCodeStringIsNotValid =>
			new Error(
				typeof(TrueMarkCodeErrors),
				nameof(TrueMarkCodeStringIsNotValid),
				"Полученная строка кода ЧЗ невалидна");

		/// <summary>
		/// Ошибка проверки кода в ЧЗ
		/// </summary>
		public static Error TrueMarkCodeNotCheckedInTrueMark =>
			new Error(
				typeof(TrueMarkCodeErrors),
				nameof(TrueMarkCodeNotCheckedInTrueMark),
				"Код не получилось проверить в ЧЗ");

		/// <summary>
		/// Ошибка валидации строки кода с указанием полученной строки
		/// </summary>
		/// <param name="codeString">Строка кода</param>
		/// <returns>Ошибка</returns>
		public static Error CreateTrueMarkCodeStringIsNotValid(string codeString) =>
			string.IsNullOrEmpty(codeString) ? TrueMarkCodeStringIsNotValid : new Error(
				typeof(TrueMarkCodeErrors),
				nameof(TrueMarkCodeStringIsNotValid),
				$"Полученная строка кода ЧЗ ({codeString}) невалидна");

		/// <summary>
		/// Ошибка дубля кода ЧЗ в базе
		/// </summary>
		public static Error TrueMarkCodeIsAlreadyUsed =>
			new Error(
				typeof(TrueMarkCodeErrors),
				nameof(TrueMarkCodeIsAlreadyUsed),
				"Код ЧЗ уже имеется в базе. Добавляемый код является дублем");

		/// <summary>
		/// Ошибка дубля кода ЧЗ в базе с указанием Id кода
		/// </summary>
		/// <param name="identificationCodeId">Id кода</param>
		/// <returns>Ошибка</returns>
		public static Error CreateTrueMarkCodeIsAlreadyUsed(int identificationCodeId) =>
			new Error(
				typeof(TrueMarkCodeErrors),
				nameof(TrueMarkCodeIsAlreadyUsed),
				$"Код ЧЗ (Id = {identificationCodeId}) уже был использован. Добавляемый код является дублем");

		/// <summary>
		/// Ошибка дубля кода ЧЗ в заказе с указанием Id заказа
		/// </summary>
		/// <param name="orderId">Id заказа</param>
		/// <returns>Ошибка</returns>
		public static Error CreateTrueMarkCodeIsAlreadyUsedInOrder(int orderId) =>
			new Error(
				typeof(TrueMarkCodeErrors),
				nameof(TrueMarkCodeIsAlreadyUsed),
				$"Код ЧЗ уже был использован в заказе {orderId}");

		/// <summary>
		/// Ошибка: код ЧЗ уже использован как итоговый код строки кода товара другого заказа.
		/// Если заказ строки определить нельзя, указывается Id строки
		/// </summary>
		/// <param name="identificationCode">Код идентификации</param>
		/// <param name="orderId">Id заказа, null - заказ не определён</param>
		/// <param name="productCodeId">Id строки кода товара</param>
		/// <returns>Ошибка</returns>
		public static Error CreateTrueMarkCodeIsAlreadyUsedInOrder(string identificationCode, int? orderId, int productCodeId) =>
			new Error(
				typeof(TrueMarkCodeErrors),
				nameof(TrueMarkCodeIsAlreadyUsed),
				orderId.HasValue
					? $"Код {identificationCode} уже использован в заказе {orderId}"
					: $"Код {identificationCode} уже использован: заказ не определён, строка кода {productCodeId}");

		/// <summary>
		/// Ошибка несоответствия GTIN кода ЧЗ и номенклатуры
		/// </summary>
		public static Error TrueMarkCodeGtinIsNotEqualsNomenclatureGtin =>
			new Error(
				typeof(TrueMarkCodeErrors),
				nameof(TrueMarkCodeGtinIsNotEqualsNomenclatureGtin),
				"Значение GTIN переданного кода не соответствует значению GTIN для указанной номенклатуры");

		/// <summary>
		/// Ошибка несоответствия GTIN кода ЧЗ и номенклатуры с указанием строки кода
		/// </summary>
		/// <param name="codeString">Строка кода</param>
		/// <returns>Ошибка</returns>
		public static Error CreateTrueMarkCodeGtinIsNotEqualsNomenclatureGtin(string codeString) =>
			string.IsNullOrEmpty(codeString) ? TrueMarkCodeGtinIsNotEqualsNomenclatureGtin : new Error(
				typeof(TrueMarkCodeErrors),
				nameof(TrueMarkCodeGtinIsNotEqualsNomenclatureGtin),
				$"Значение GTIN переданного кода ({codeString}) не соответствует значению GTIN для указанной номенклатуры");

		/// <summary>
		/// Ошибка несоответствия GTIN кодов ЧЗ
		/// </summary>
		public static Error TrueMarkCodesGtinsNotEqual =>
			new Error(
				typeof(TrueMarkCodeErrors),
				nameof(TrueMarkCodesGtinsNotEqual),
				"Значения GTIN переданных кодов не равны");

		/// <summary>
		/// Ошибка несоответствия GTIN кодов ЧЗ с указанием строк кодов
		/// </summary>
		/// <param name="codeString1">Строка кода 1</param>
		/// <param name="codeString2">Строка кода 2</param>
		/// <returns>Ошибка</returns>
		public static Error CreateTrueMarkCodesGtinsNotEqual(string codeString1, string codeString2) =>
			string.IsNullOrEmpty(codeString1) || string.IsNullOrEmpty(codeString2) ? TrueMarkCodesGtinsNotEqual : new Error(
				typeof(TrueMarkCodeErrors),
				nameof(TrueMarkCodesGtinsNotEqual),
				$"Значения GTIN переданных кодов ({codeString1}) и ({codeString2}) не равны");

		/// <summary>
		/// Ошибка несоответствия GTIN кода ЧЗ и документа погрузки
		/// </summary>
		public static Error TrueMarkCodeForCarLoadDocumentItemNotFound =>
			new Error(
				typeof(TrueMarkCodeErrors),
				nameof(TrueMarkCodeForCarLoadDocumentItemNotFound),
				"Код ЧЗ не найден среди добавленных в строке документа погрузки");

		/// <summary>
		/// Ошибка несоответствия GTIN кода ЧЗ и документа погрузки с указанием строки кода
		/// </summary>
		/// <param name="codeString">Строка кода</param>
		/// <returns>Ошибка</returns>
		public static Error CreateTrueMarkCodeForCarLoadDocumentItemNotFound(string codeString) =>
			string.IsNullOrEmpty(codeString) ? TrueMarkCodeForCarLoadDocumentItemNotFound : new Error(
				typeof(TrueMarkCodeErrors),
				nameof(TrueMarkCodeForCarLoadDocumentItemNotFound),
				$"Код ЧЗ ({codeString}) не найден среди добавленных в строке документа погрузки");

		/// <summary>
		/// Ошибка кода ЧЗ не в обороте
		/// </summary>
		public static Error TrueMarkCodeIsNotIntroduced =>
			new Error(
				typeof(TrueMarkCodeErrors),
				nameof(TrueMarkCodeIsNotIntroduced),
				"Код ЧЗ не в обороте");

		/// <summary>
		/// Ошибка владельца кода ЧЗ
		/// </summary>
		public static Error TrueMarkCodeOwnerInnIsNotCorrect =>
			new Error(
				typeof(TrueMarkCodeErrors),
				nameof(TrueMarkCodeOwnerInnIsNotCorrect),
				"По данным ЧЗ владельцем кода является сторонняя организация");

		/// <summary>
		/// Ошибка владельца кода ЧЗ с указанием ИНН
		/// </summary>
		/// <param name="inn">ИНН</param>
		/// <returns>Ошибка</returns>
		public static Error CreateTrueMarkCodeOwnerInnIsNotCorrect(string inn) =>
			new Error(
				typeof(TrueMarkCodeErrors),
				nameof(TrueMarkCodeOwnerInnIsNotCorrect),
				$"По данным ЧЗ владельцем кода является сторонняя организация с ИНН {inn}");

		/// <summary>
		/// Ошибка истекшего срока годности кода ЧЗ
		/// </summary>
		public static Error TrueMarkCodeIsExpired =>
			new Error(
				typeof(TrueMarkCodeErrors),
				nameof(TrueMarkCodeIsExpired),
				$"Срок годности истек");

		/// <summary>
		/// Ошибка при выполнении запроса к API честного знака
		/// </summary>
		public static Error TrueMarkApiRequestError =>
			new Error(
				typeof(TrueMarkCodeErrors),
				nameof(TrueMarkApiRequestError),
				"Ошибка при выполнении запроса к API честного знака");

		/// <summary>
		/// Ошибка при выполнении запроса к API честного знака с указанием сообщения
		/// </summary>
		/// <param name="message">Сообщение об ошибке</param>
		/// <returns>Ошибка</returns>
		public static Error CreateTrueMarkApiRequestError(string message) =>
			string.IsNullOrEmpty(TrueMarkApiRequestError) ? TrueMarkApiRequestError : new Error(
				typeof(TrueMarkCodeErrors),
				nameof(TrueMarkApiRequestError),
				$"{message}");

		/// <summary>
		/// Количество переданных кодов ЧЗ для заказ не равно количеству ранее сохраненных кодов
		/// </summary>
		public static Error AddedAndSavedCodesCountNotEquals =>
			new Error(typeof(TrueMarkCodeErrors),
				nameof(AddedAndSavedCodesCountNotEquals),
				"Количество переданных кодов ЧЗ для заказ не равно количеству ранее сохраненных кодов");

		/// <summary>
		/// Переданные коды ЧЗ для заказа отличаются от ранее сохраненных кодов
		/// </summary>
		public static Error AddedAndSavedCodesNotEquals =>
			new Error(typeof(TrueMarkCodeErrors),
				nameof(AddedAndSavedCodesNotEquals),
				"Переданные коды ЧЗ для заказа отличаются от ранее сохраненных кодов");

		/// <summary>
		/// Не все коды ЧЗ для заказа были добавлены
		/// </summary>
		public static Error NotAllCodesAdded =>
			new Error(typeof(TrueMarkCodeErrors),
				nameof(NotAllCodesAdded),
				"Не все коды ЧЗ для заказа были добавлены");

		/// <summary>
		/// Нужное количество кодов ЧЗ для заказа уже было добавлено
		/// </summary>
		public static Error AllCodesAlreadyAdded =>
			new Error(typeof(TrueMarkCodeErrors),
				nameof(AllCodesAlreadyAdded),
				"Нужное количество кодов ЧЗ для заказа уже было добавлено");

		/// <summary>
		/// Код ЧЗ не найден среди добавленных к адресу доставки
		/// </summary>
		public static Error TrueMarkCodeForRouteListItemNotFound =>
			new Error(
				typeof(TrueMarkCodeErrors),
				nameof(TrueMarkCodeForRouteListItemNotFound),
				"Код ЧЗ не найден среди добавленных к адресу доставки");

		/// <summary>
		/// Коды ЧЗ сетевого заказа должны добавляться на складе
		/// </summary>
		public static Error TrueMarkCodesHaveToBeAddedInWarehouse =>
			new Error(
				typeof(TrueMarkCodeErrors),
				nameof(TrueMarkCodesHaveToBeAddedInWarehouse),
				"Коды ЧЗ сетевого заказа должны добавляться на складе");

		/// <summary>
		/// По заказу формируется чек, транспортный код использовать нельзя
		/// </summary>
		public static Error TransportCodeIsNotAllowedForOrderWithReceipt =>
			new Error(
				typeof(TrueMarkCodeErrors),
				nameof(TransportCodeIsNotAllowedForOrderWithReceipt),
				"По заказу требуется отправка чека, транспортный код использовать нельзя. Отсканируйте коды по отдельности");

		/// <summary>
		/// Код ЧЗ участвует в агрегации
		/// </summary>
		public static Error AggregatedCode =>
			new Error(
				typeof(TrueMarkCodeErrors),
				nameof(AggregatedCode),
				"Код ЧЗ участвует в агрегации");

		/// <summary>
		/// Срок годности товара истек
		/// </summary>
		public static Error CodeExpired =>
			new Error(
				typeof(TrueMarkCodeErrors),
				nameof(CodeExpired),
				"Истек срок годности товара");

		/// <summary>
		/// Код ЧЗ уже был добавлен
		/// </summary>
		public static Error StagingTrueMarkCodeDuplicate =>
			new Error(
				typeof(TrueMarkCodeErrors),
				nameof(StagingTrueMarkCodeDuplicate),
				"Код ЧЗ уже был добавлен");

		/// <summary>
		/// В связанный документ уже были добавлены коды ЧЗ. Добавление кода для промежуточного хранения невозможно
		/// </summary>
		public static Error RelatedDocumentHasTrueMarkCodes =>
			new Error(
				typeof(TrueMarkCodeErrors),
				nameof(RelatedDocumentHasTrueMarkCodes),
				"В связанный документ уже были добавлены коды ЧЗ. Добавление кода для промежуточного хранения невозможно");

		/// <summary>
		/// Суммарное количество кодов превышает необходимое для строки заказа
		/// </summary>
		public static Error TrueMarkCodesCountMoreThenInOrderItem =>
			new Error(
				typeof(TrueMarkCodeErrors),
				nameof(TrueMarkCodesCountMoreThenInOrderItem),
				"Суммарное количество кодов превышает необходимое для строки заказа");

		/// <summary>
		/// Номенклатура с Gtin полученного кода отсутствует в заказе
		/// </summary>
		public static Error GtinNomenclatureNotFoundInOrder =>
			new Error(
				typeof(TrueMarkCodeErrors),
				nameof(GtinNomenclatureNotFoundInOrder),
				"Номенклатура с Gtin полученного кода отсутствует в заказе");

		/// <summary>
		/// Номенклатура с Gtin полученного кода отсутствует в заказе
		/// </summary>
		public static Error CreateGtinNomenclatureNotFoundInOrder(string nomenclatureName, string gtin) =>
			new Error(
				typeof(TrueMarkCodeErrors),
				nameof(GtinNomenclatureNotFoundInOrder),
				$"Номенклатура {nomenclatureName} с данным Gtin {gtin} отсутствует в заказе.");

		/// <summary>
		/// Не удалось получить ни одного валидного кода для GTIN
		/// </summary>
		/// <param name="gtin">GTIN</param>
		/// <returns>Ошибка</returns>
		public static Error NoCodes(string gtin)
			=> new Error(
				typeof(TrueMarkCodeErrors),
				nameof(NoCodes),
				$"Не удалось получить ни одного валидного кода для GTIN: {gtin}");

		/// <summary>
		/// Товарная группа, распознанная парсером, не совпадает с группой, которую вернул ЧЗ
		/// </summary>
		public static Error ProductGroupMismatch =>
			new Error(
				typeof(TrueMarkCodeErrors),
				nameof(ProductGroupMismatch),
				"Код относится к другой товарной группе маркировки");

		/// <summary>
		/// Товарная группа, распознанная парсером, не совпадает с группой, которую вернул ЧЗ
		/// </summary>
		/// <param name="codeString">Строка кода</param>
		/// <returns>Ошибка</returns>
		public static Error CreateProductGroupMismatch(string codeString) =>
			string.IsNullOrEmpty(codeString) ? ProductGroupMismatch : new Error(
				typeof(TrueMarkCodeErrors),
				nameof(ProductGroupMismatch),
				$"Код ({codeString}) относится к другой товарной группе маркировки");

		/// <summary>
		/// Товарная группа кода не поддерживается (ЧЗ не вернул группу для группового или единичного кода)
		/// </summary>
		public static Error ProductGroupNotSupported =>
			new Error(
				typeof(TrueMarkCodeErrors),
				nameof(ProductGroupNotSupported),
				"Товарная группа маркировки этого кода не поддерживается");

		/// <summary>
		/// Товарная группа кода не поддерживается
		/// </summary>
		/// <param name="codeString">Строка кода</param>
		/// <returns>Ошибка</returns>
		public static Error CreateProductGroupNotSupported(string codeString) =>
			string.IsNullOrEmpty(codeString) ? ProductGroupNotSupported : new Error(
				typeof(TrueMarkCodeErrors),
				nameof(ProductGroupNotSupported),
				$"Товарная группа маркировки кода ({codeString}) не поддерживается");

		/// <summary>
		/// Не удалось извлечь серийный номер из кода идентификации
		/// </summary>
		/// <param name="codeString">Строка кода</param>
		/// <returns>Ошибка</returns>
		public static Error CreateSerialNumberNotExtracted(string codeString) =>
			new Error(
				typeof(TrueMarkCodeErrors),
				nameof(TrueMarkCodeStringIsNotValid),
				string.IsNullOrEmpty(codeString)
					? "Не удалось извлечь серийный номер из кода ЧЗ"
					: $"Не удалось извлечь серийный номер из кода ЧЗ ({codeString})");

		/// <summary>
		/// Собраны не все коды. Недостаточно кодов в пуле для GTIN
		/// </summary>
		/// <param name="gtin">GTIN</param>
		/// <returns>Ошибка</returns>
		public static Error PartialResult(string gtin)
			=> new Error(
				typeof(TrueMarkCodeErrors),
				nameof(PartialResult),
				$"Собраны не все коды. Недостаточно кодов в пуле для GTIN: {gtin}");
	}
}
