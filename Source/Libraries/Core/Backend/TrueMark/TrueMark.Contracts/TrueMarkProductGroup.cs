using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TrueMark.Contracts
{
	/// <summary>
	/// Товарная группа маркировки «Честный знак»,
	/// по которой осуществляется учёт кода маркировки.
	/// </summary>
	[JsonConverter(typeof(JsonStringEnumConverter))]
	public enum TrueMarkProductGroup
	{
		/// <summary>
		/// Упакованная вода
		/// </summary>
		[Display(Name = "Вода", ShortName = "Вода")]
		water,

		/// <summary>
		/// Корма для животных
		/// </summary>
		[Display(Name = "Корма для животных", ShortName = "Корма")]
		petfood,

		/// <summary>
		/// Безалкогольные напитки
		/// </summary>
		[Display(Name = "Безалкогольные напитки", ShortName = "Напитки")]
		softdrinks
	}
}
