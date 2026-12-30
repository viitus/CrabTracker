namespace CrabTracker.Core;

/// <summary>Junta os avisos de várias conquistas acompanhadas ao mesmo tempo.</summary>
public static class Several
{
    public const int Limit = 3;

    /// <summary>Do mais grave para o mais leve.</summary>
    static readonly Verdict[] Verdicts = { Verdict.Blocks, Verdict.Needed, Verdict.Prerequisite, Verdict.Hurts, Verdict.Helps };
    static readonly Fit[] Fits = { Fit.Impossible, Fit.Required, Fit.Hurts, Fit.Helps };

    /// <summary>Índice da conquista com o aviso mais grave e quantas outras têm o mesmo; nulo se nenhuma tem aviso.</summary>
    public static (int Index, int Others)? Worst(IReadOnlyList<Verdict> all) => Worst(all, Verdicts);
    public static (int Index, int Others)? Worst(IReadOnlyList<Fit> all) => Worst(all, Fits);

    static (int, int)? Worst<T>(IReadOnlyList<T> all, T[] order)
    {
        foreach (var level in order)
            for (var i = 0; i < all.Count; i++)
                if (Equals(all[i], level)) return (i, all.Count(x => Equals(x, level)) - 1);
        return null;
    }

    /// <summary>Nomes para uma etiqueta, do texto mais completo ao mais curto: "A, B, C", "A, B +1", "A +2".</summary>
    public static IReadOnlyList<string> Names(IReadOnlyList<string> titles) =>
        Enumerable.Range(0, titles.Count).Select(cut => string.Join(", ", titles.Take(titles.Count - cut)) + (cut > 0 ? $" +{cut}" : "")).ToList();

    /// <summary>O que ajuda alguma sem bloquear, atrapalhar nem repetir peça de outra; primeiro o que ajuda mais conquistas.</summary>
    public static IReadOnlyList<Part> Suggestions(Advisor advisor, IReadOnlyList<Recipe> recipes, RunState s)
    {
        var each = recipes.Select(r => advisor.Suggestions(r, s)).ToList();
        bool Bad(Recipe r, Part p) => r.Parts.Any(q => q.EvolutionId == p.EvolutionId) || advisor.Listed(r, s, p)
            || advisor.ForEvolution(r, s, p.EvolutionId).Verdict is Verdict.Blocks or Verdict.Hurts
            || p.SpecializationId is { } spec && advisor.ForSpecialization(r, s, p.EvolutionId, spec).Verdict is Verdict.Blocks or Verdict.Hurts;
        return each.SelectMany((list, k) => list.Select((part, order) => (part, order, k)))
            .Where(x => !recipes.Where((_, k) => k != x.k).Any(r => Bad(r, x.part)))
            .GroupBy(x => x.part).OrderByDescending(g => g.Count()).ThenBy(g => g.Min(x => x.order)).Select(g => g.Key).ToList();
    }
}
