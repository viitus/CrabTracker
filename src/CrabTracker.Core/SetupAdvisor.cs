namespace CrabTracker.Core;

/// <summary>Diz se pressão, desafio e genética servem para a conquista, antes de a partida começar.</summary>
public class SetupAdvisor(IReadOnlyDictionary<string, EvolutionInfo> catalog, Func<string, string> geneticName, Lang lang)
{
    /// <summary>A genética Vegano começa com esta evolução, que também tira afinidade de Predador.</summary>
    const string VeganGenetic = "Vegan", VeganEvolution = "Passive_Vegan", VeganLowers = "Predator", ExpertGenetic = "Expert";

    static readonly FitAdvice Nothing = new(Fit.None, "");
    readonly Advisor _advisor = new(catalog);

    public FitAdvice ForPressure(Recipe r, int pressure)
    {
        if (r.Setup is not { } rule) return Nothing;
        if (rule.ChallengeOnly) return new(Fit.Impossible, lang.T("só conta no modo Desafio", "only counts in Challenge mode"));
        if (rule.Pressure is not { } need) return Nothing;
        if (pressure < need) return new(Fit.Impossible, lang.T($"precisa de Pressão {need}", $"needs Pressure {need}"));
        return pressure == need || rule.OrHigher ? new(Fit.Required, lang.T("serve para a conquista", "works for this achievement")) : Nothing;
    }

    public FitAdvice ForChallenge(Recipe r, ChallengeInfo c, int? tier = null, bool beaten = false)
    {
        var levels = new Dictionary<string, int>();
        if (c.StartsWith != null) levels[c.StartsWith] = 1;
        var run = new RunState(levels, new Dictionary<string, string>(), new HashSet<string>()) { Banned = c.Banned };
        var lost = r.Parts.Where(p => _advisor.StatusOf(r, run, p) == PartStatus.Lost).ToList();
        if (lost.Count > 0)
        {
            var banned = lost.Where(p => c.Banned.Contains(p.EvolutionId) || p.SpecializationId is { } s && c.Banned.Contains(s)).ToList();
            return banned.Count > 0 ? new(Fit.Impossible, lang.T("bane ", "bans ") + Names(banned)) : new(Fit.Impossible, lang.T("impede ", "blocks ") + Names(lost));
        }
        if (r.Setup is { ChallengeTier: { } want } && tier == want && !beaten) return new(Fit.Required, lang.T("falta vencer este", "not beaten yet"));
        if (r.HasGuidance && c.RandomEvolutions) return new(Fit.Hurts, lang.T("evoluções aleatórias", "random evolutions"));
        return r.Parts.Where(p => p.EvolutionId == c.StartsWith).ToList() is { Count: > 0 } start ? new(Fit.Helps, lang.T("começa com ", "starts with ") + Names(start)) : Nothing;
    }

    /// <param name="splicing">Emenda: duas genéticas na mesma partida, então a exigida ainda pode ser a outra.</param>
    public FitAdvice ForGenetic(Recipe r, string genetic, bool splicing = false)
    {
        if (r.Setup?.AvoidGenetic == genetic) return new(Fit.Impossible, lang.T("não conta com esta genética", "doesn't count with this genetic"));
        if (r.Setup?.Genetic is { } need)
        {
            if (need == genetic) return new(Fit.Required, lang.T("a conquista exige", "required by the achievement"));
            if (!splicing) return new(Fit.Impossible, lang.T("precisa de ", "needs ") + geneticName(need));
        }
        if (genetic == VeganGenetic && catalog.TryGetValue(VeganEvolution, out var vegan))
        {
            var banned = r.Parts.Where(p => vegan.Bans.Contains(p.EvolutionId)
                || catalog.TryGetValue(p.EvolutionId, out var e) && e.Bans.Contains(VeganEvolution)).ToList();
            if (banned.Count > 0) return new(Fit.Impossible, lang.T("bane ", "bans ") + Names(banned));
            var rarer = r.Parts.Where(p => catalog.TryGetValue(p.EvolutionId, out var e) && e.Affinities.Contains(VeganLowers)).ToList();
            if (r.Affinity == VeganLowers) return new(Fit.Hurts, lang.T("tira afinidade de Predador", "lowers Predator affinity"));
            if (rarer.Count > 0) return new(Fit.Hurts, lang.T("menos chance de ", "lower chance of ") + Names(rarer));
        }
        if (genetic == ExpertGenetic && r.Parts.Any(p => p.SpecializationId != null)) return new(Fit.Helps, lang.T("especialização um nível antes", "specialisation one level earlier"));
        return Nothing;
    }

    public string Requirement(Recipe r)
    {
        if (r.Setup is not { } s) return lang.T("Não exige pressão, desafio ou genética", "No Pressure, Challenge or genetic required");
        var needs = new List<string>();
        if (s.Pressure is { } p) needs.Add(lang.T("Pressão ", "Pressure ") + p + (s.OrHigher ? lang.T(" ou maior", " or higher") : ""));
        if (s.ChallengeTier is { } t) needs.Add(lang.T($"desafios de categoria {t}", $"tier {t} Challenges"));
        else if (s.ChallengeOnly) needs.Add(lang.T("modo Desafio", "Challenge mode"));
        if (s.Genetic is { } g) needs.Add(lang.T("genética ", "genetic ") + geneticName(g));
        var parts = new List<string>();
        if (needs.Count > 0) parts.Add(lang.T("Requer: ", "Requires: ") + string.Join(lang.T(" e ", " and "), needs));
        if (s.AvoidGenetic is { } avoid) parts.Add(lang.T("Não vale com a genética ", "Doesn't count with genetic ") + geneticName(avoid));
        if (lang.Of(s.Note, s.NoteEn) is { } note) parts.Add(note);
        return string.Join(". ", parts);
    }

    string Names(IReadOnlyList<Part> parts)
    {
        var n = parts.Select(p => catalog.TryGetValue(p.EvolutionId, out var e) ? e.Name : p.EvolutionId).Distinct().ToList();
        return n.Count < 2 ? string.Concat(n) : string.Join(", ", n.Take(n.Count - 1)) + lang.T(" e ", " and ") + n[^1];
    }
}
