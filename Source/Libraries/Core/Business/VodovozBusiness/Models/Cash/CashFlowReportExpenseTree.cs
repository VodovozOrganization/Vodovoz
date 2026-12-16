using System;
using System.Collections.Generic;
using System.Linq;
using Vodovoz.Core.Domain.Organizations;
using Vodovoz.EntityRepositories.Cash;

namespace Vodovoz.Models.Cash
{
	/// <summary>
	/// Строит дерево расходов с детализацией по финансовым центрам
	/// </summary>
	public sealed class CashFlowReportExpenseTree
	{
		private const string _undefinedCenter = "Не указано";
		private const string _withoutDepartment = "Без отдела";
		private const string _withoutSector = "Без сектора";

		private readonly IReadOnlyList<CashFlowReportGrouping> _groupings;
		private readonly IReadOnlyList<CashFlowReportLine> _articles;
		private readonly IReadOnlyDictionary<int, CashFlowReportSubdivisionNode> _subdivisions;
		private readonly bool _hideZeroLeaves;

		private CashFlowReportExpenseTree(
			IReadOnlyList<CashFlowReportGrouping> groupings,
			IReadOnlyList<CashFlowReportLine> articles,
			IReadOnlyDictionary<int, CashFlowReportSubdivisionNode> subdivisions,
			bool hideZeroLeaves)
		{
			_groupings = groupings;
			_articles = articles;
			_subdivisions = subdivisions;
			_hideZeroLeaves = hideZeroLeaves;
		}

		/// <summary>
		/// Группирует учтённые расходы и возвраты по выбранным уровням
		/// </summary>
		/// <param name="groupings">Выбранные группировки в порядке вложенности</param>
		/// <param name="articles">Иерархия допустимых групп и статей расходов</param>
		/// <param name="movements">Расходы и возвраты со знаками операций</param>
		/// <param name="subdivisions">Подразделения по идентификаторам</param>
		/// <param name="hideZeroLeaves">Скрыть нулевые конечные строки и пустые ветки</param>
		/// <returns>Дочерние строки раздела расходов</returns>
		public static IReadOnlyList<CashFlowReportLine> Build(
			IReadOnlyList<CashFlowReportGrouping> groupings,
			IReadOnlyList<CashFlowReportLine> articles,
			IEnumerable<CashFlowReportExpenseNode> movements,
			IReadOnlyDictionary<int, CashFlowReportSubdivisionNode> subdivisions,
			bool hideZeroLeaves)
		{
			var expenseTree = new CashFlowReportExpenseTree(groupings, articles, subdivisions, hideZeroLeaves);
			var articleIds = new HashSet<int>(GetArticles(articles).Select(x => x.Id.Value));

			return expenseTree.BuildLevel(0, movements.Where(x => articleIds.Contains(x.ExpenseCategoryId))).ToArray();
		}

		private static IEnumerable<CashFlowReportLine> GetArticles(IEnumerable<CashFlowReportLine> lines)
		{
			return lines.SelectMany(x => x.IsArticle ? new[] { x } : GetArticles(x.Children));
		}

		private IEnumerable<CashFlowReportLine> BuildLevel(int level, IEnumerable<CashFlowReportExpenseNode> movements)
		{
			switch(_groupings[level])
			{
				case CashFlowReportGrouping.Article:
					return BuildArticleLevel(
						level, level == 0 ? _articles : GetArticles(_articles), movements.ToLookup(x => x.ExpenseCategoryId));
				case CashFlowReportGrouping.CfoSubdivision:
					return BuildCenterLevel(level, movements.GroupBy(x => x.CfoSubdivisionId));
				case CashFlowReportGrouping.CfzSubdivision:
					return BuildCenterLevel(level, movements.GroupBy(x => x.CfzSubdivisionId));
				default:
					throw new ArgumentOutOfRangeException(nameof(level));
			}
		}

		private IEnumerable<CashFlowReportLine> BuildArticleLevel(
			int level, IEnumerable<CashFlowReportLine> articles, ILookup<int, CashFlowReportExpenseNode> movements)
		{
			foreach(var article in articles)
			{
				if(article.IsArticle)
				{
					var articleMovements = movements[article.Id.Value];

					if(articleMovements.Any())
					{
						var line = CreateMovementLine(level, article.Title, article.Id, article.Numbering, true, articleMovements);

						if(line != null)
						{
							yield return line;
						}
					}

					continue;
				}

				var children = BuildArticleLevel(level, GetArticles(article.Children), movements).ToArray();

				if(children.Length > 0)
				{
					yield return new CashFlowReportLine(
						article.Title, children.Sum(x => x.Money), children, article.Id, article.Numbering, isArticleGroup: true);
				}
			}
		}

		private IEnumerable<CashFlowReportLine> BuildCenterLevel(int level, IEnumerable<IGrouping<int?, CashFlowReportExpenseNode>> centers)
		{
			if(level > 0)
			{
				return BuildNestedCenterLevel(level, centers);
			}

			var centerMovements = centers
				.Select(x => new CenterMovements(GetCenterPath(x.Key), x.ToArray()))
				.ToArray();

			return BuildSubdivisionLevel(level, 0, centerMovements);
		}

		private IEnumerable<CashFlowReportLine> BuildNestedCenterLevel(
			int level, IEnumerable<IGrouping<int?, CashFlowReportExpenseNode>> centers)
		{
			return centers
				.GroupBy(x => GetNestedCenterId(x.Key))
				.Select(x => new { Id = x.Key, Title = GetCenterTitle(x.Key), Movements = x.SelectMany(center => center) })
				.OrderBy(x => x.Title)
				.ThenBy(x => x.Id)
				.Select(x => CreateMovementLine(level, x.Title, x.Id, null, false, x.Movements))
				.Where(x => x != null);
		}

		private int? GetNestedCenterId(int? centerId)
		{
			if(!centerId.HasValue
				|| !_subdivisions.TryGetValue(centerId.Value, out var subdivision)
				|| string.IsNullOrWhiteSpace(subdivision.Name))
			{
				return null;
			}

			// ЦФО и отдел из полной цепочки не показываются вместо сектора
			var isAboveSector = subdivision.Level == SubdivisionLevel.Cfo
				|| (subdivision.Level == SubdivisionLevel.Department && GetCenterPath(centerId).Count > 1);

			return isAboveSector ? null : centerId;
		}

		private IEnumerable<CashFlowReportLine> BuildSubdivisionLevel(int level, int depth, IEnumerable<CenterMovements> centers)
		{
			var ordered = centers
				.GroupBy(x => x.Path[depth])
				.Select(x => new { Id = x.Key, Title = GetCenterTitle(x.Key), Centers = x })
				.OrderBy(x => x.Title)
				.ThenBy(x => x.Id);

			foreach(var item in ordered)
			{
				var line = CreateCenterLine(level, depth, item.Id, item.Title, item.Centers);

				if(line != null)
				{
					yield return line;
				}
			}
		}

		private CashFlowReportLine CreateCenterLine(int level, int depth, int? id, string title, IEnumerable<CenterMovements> centers)
		{
			var ownMovements = centers
				.Where(x => x.Path.Count == depth + 1)
				.SelectMany(x => x.Movements)
				.ToArray();
			var children = BuildSubdivisionLevel(level, depth + 1, centers.Where(x => x.Path.Count > depth + 1)).ToList();

			if(children.Count == 0)
			{
				return ownMovements.Length > 0
					? CreateMovementLine(level, title, id, null, false, ownMovements)
					: null;
			}

			if(ownMovements.Length > 0)
			{
				var ownLine = CreateMovementLine(level, GetOwnMovementsTitle(id.Value), id, null, false, ownMovements);

				if(ownLine != null)
				{
					children.Add(ownLine);
				}
			}

			return new CashFlowReportLine(title, children.Sum(x => x.Money), children, id);
		}

		private CashFlowReportLine CreateMovementLine(
			int level, string title, int? id, string numbering, bool isArticle, IEnumerable<CashFlowReportExpenseNode> movements)
		{
			if(level + 1 < _groupings.Count)
			{
				var children = BuildLevel(level + 1, movements).ToArray();

				return children.Length == 0
					? null
					: new CashFlowReportLine(title, children.Sum(x => x.Money), children, id, numbering, isArticle);
			}

			var money = movements.Sum(x => x.Money);

			return _hideZeroLeaves && money == 0
				? null
				: new CashFlowReportLine(title, money, id: id, numbering: numbering, isArticle: isArticle);
		}

		private string GetCenterTitle(int? centerId)
		{
			return centerId.HasValue
				&& _subdivisions.TryGetValue(centerId.Value, out var subdivision)
				&& !string.IsNullOrWhiteSpace(subdivision.Name)
					? subdivision.Name
					: _undefinedCenter;
		}

		private string GetOwnMovementsTitle(int subdivisionId)
		{
			return _subdivisions[subdivisionId].Level == SubdivisionLevel.Cfo
				? _withoutDepartment
				: _withoutSector;
		}

		private IReadOnlyList<int?> GetCenterPath(int? centerId)
		{
			var path = new List<int?> { centerId };

			if(!centerId.HasValue || !_subdivisions.TryGetValue(centerId.Value, out var subdivision))
			{
				return path;
			}

			while(subdivision.Level != SubdivisionLevel.Cfo)
			{
				var parentLevel = subdivision.Level == SubdivisionLevel.Sector ? SubdivisionLevel.Department : SubdivisionLevel.Cfo;

				// Подразделение без полной цепочки вышестоящих показывается отдельно
				if(!subdivision.ParentId.HasValue
					|| !_subdivisions.TryGetValue(subdivision.ParentId.Value, out var parent)
					|| parent.Level != parentLevel)
				{
					return new int?[] { centerId };
				}

				path.Insert(0, parent.Id);
				subdivision = parent;
			}

			return path;
		}

		/// <summary>
		/// Движения центра с путём от верхнего вышестоящего подразделения
		/// </summary>
		private sealed class CenterMovements
		{
			public CenterMovements(IReadOnlyList<int?> path, IReadOnlyList<CashFlowReportExpenseNode> movements)
			{
				Path = path;
				Movements = movements;
			}

			public IReadOnlyList<int?> Path { get; }

			public IReadOnlyList<CashFlowReportExpenseNode> Movements { get; }
		}
	}
}
