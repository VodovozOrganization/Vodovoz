using Gamma.Utilities;
using QS.ViewModels;
using System;
using System.Collections.Generic;
using System.Linq;
using Vodovoz.Core.Data.Repositories;

namespace Vodovoz.ViewModels.Edo
{
	public class EdoInOrderProblemViewModel : ViewModelBase
	{
		public EdoInOrderProblemViewModel(EdoInOrderProblemNode problemNode)
		{
			ProblemNode = problemNode ?? throw new ArgumentNullException(nameof(problemNode));
			CreationTime = ProblemNode.Time.ToString("dd.MM.yyyy HH:mm");
			State = ProblemNode.State.GetEnumTitle();
			Message = BuildMessage(ProblemNode);
			Description = ProblemNode.Description;
			Recomendation = ProblemNode.Recommendation;
			ProblemItems = ProblemNode.ProblemItems.ToList();
		}

		/// <summary>
		/// Формирует сообщение проблемы с подробностями, если они есть
		/// </summary>
		private static string BuildMessage(EdoInOrderProblemNode problemNode)
		{
			if(string.IsNullOrWhiteSpace(problemNode.CustomMessage))
			{
				return problemNode.Message;
			}

			if(string.IsNullOrWhiteSpace(problemNode.Message))
			{
				return problemNode.CustomMessage;
			}

			return $"{problemNode.Message}: {problemNode.CustomMessage}";
		}

		public EdoInOrderProblemNode ProblemNode { get; }

		public string CreationTime { get; }
		public string State { get; }
		public string Message { get; }
		public string Description { get; }
		public string Recomendation { get; }
		public IList<string> ProblemItems { get; }
	}
}
