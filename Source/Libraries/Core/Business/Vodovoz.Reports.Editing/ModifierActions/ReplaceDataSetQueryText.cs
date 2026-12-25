using System;
using System.Linq;
using System.Xml.Linq;
using Vodovoz.Reports.Editing.Providers;

namespace Vodovoz.Reports.Editing.ModifierActions
{
	/// <summary>
	/// Замена текста в запросе набора данных
	/// </summary>
	public class ReplaceDataSetQueryText : ModifierAction
	{
		private readonly string _dataSetName;
		private readonly string _oldText;
		private readonly string _newText;

		/// <summary>
		/// Создание действия
		/// </summary>
		/// <param name="dataSetName">Имя набора данных</param>
		/// <param name="oldText">Заменяемый текст</param>
		/// <param name="newText">Новый текст</param>
		public ReplaceDataSetQueryText(string dataSetName, string oldText, string newText)
		{
			if(string.IsNullOrWhiteSpace(dataSetName))
			{
				throw new ArgumentException($"'{nameof(dataSetName)}' cannot be null or whitespace.", nameof(dataSetName));
			}

			if(string.IsNullOrWhiteSpace(oldText))
			{
				throw new ArgumentException($"'{nameof(oldText)}' cannot be null or whitespace.", nameof(oldText));
			}

			_dataSetName = dataSetName;
			_oldText = oldText;
			_newText = newText ?? throw new ArgumentNullException(nameof(newText));
		}

		/// <inheritdoc/>
		public override void Modify(XDocument report)
		{
			var @namespace = report.Root.Attribute("xmlns").Value;

			var dataSet = report
				.Descendants(XName.Get("DataSet", @namespace))
				.SingleOrDefault(x => x.Attribute("Name")?.Value == _dataSetName)
				?? throw new InvalidOperationException($"В отчёте отсутствует набор данных \"{_dataSetName}\"");

			var commandText = dataSet
				.GetSingleChildElement("Query", @namespace)
				.GetSingleChildElement("CommandText", @namespace);

			if(!commandText.Value.Contains(_oldText))
			{
				throw new InvalidOperationException($"В запросе набора данных \"{_dataSetName}\" отсутствует текст \"{_oldText}\"");
			}

			commandText.Value = commandText.Value.Replace(_oldText, _newText);
		}
	}
}
