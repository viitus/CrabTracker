namespace CrabTracker.Core;

/// <summary>Diz se pressão, desafio e genética servem para a conquista, antes de a partida começar.</summary>
public class SetupAdvisor(IReadOnlyDictionary<string, EvolutionInfo> catalog, Func<string, string> geneticName)
{
    /// <summary>A genética Vegano começa com esta evolução, que também tira afinidade de Predador.</summary>
    const string VeganGenetic = "Vegan", VeganEvolution = "Passive_Vegan", VeganLowers = "Predator", ExpertGenetic = "Expert";

    static readonly FitAdvice Nothing = new(Fit.None, "");
    readonly Advisor _advisor = new(catalog);

    public FitAdvice ForPressure(Recipe r, int pressure)
    {
        if (r.Setup is not { } rule) return Nothing;
        if (rule.ChallengeOnly) return new(Fit.Impossible, "só conta no modo Desafio");
        if (rule.Pressure is not { } need) return Nothing;
        if (pressure < need) return new(Fit.Impossible, $"precisa de Pressão {need}");
        return pressure == need || rule.OrHigher ? new(Fit.Required, "serve para a conquista") : Nothing;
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
            return banned.Count > 0 ? new(Fit.Impossible, "bane " + Names(banned)) : new(Fit.Impossible, "impede " + Names(lost));
        }
        if (r.Setup is { ChallengeTier: { } want } && tier == want && !beaten) return new(Fit.Required, "falta vencer este");
        if (r.HasGuidance && c.RandomEvolutions) return new(Fit.Hurts, "evoluções aleatórias");
        return r.Parts.Where(p => p.EvolutionId == c.StartsWith).ToList() is { Count: > 0 } start ? new(Fit.Helps, "começa com " + Names(start)) : Nothing;
    }

    /// <param name="splicing">Emenda: duas genéticas na mesma partida, então a exigida ainda pode ser a outra.</param>
    public FitAdvice ForGenetic(Recipe r, string genetic, bool splicing = false)
    {
        if (r.Setup?.AvoidGenetic == genetic) return new(Fit.Impossible, "não conta com esta genética");
        if (r.Setup?.Genetic is { } need)
        {
            if (need == genetic) return new(Fit.Required, "a conquista exige");
            if (!splicing) return new(Fit.Impossible, $"precisa de {geneticName(need)}");
        }
        if (genetic == VeganGenetic && catalog.TryGetValue(VeganEvolution, out var vegan))
        {
            var banned = r.Parts.Where(p => vegan.Bans.Contains(p.EvolutionId)
                || catalog.TryGetValue(p.EvolutionId, out var e) && e.Bans.Contains(VeganEvolution)).ToList();
            if (banned.Count > 0) return new(Fit.Impossible, "bane " + Names(banned));
            var rarer = r.Parts.Where(p => catalog.TryGetValue(p.EvolutionId, out var e) && e.Affinities.Contains(VeganLowers)).ToList();
            if (r.Affinity == VeganLowers) return new(Fit.Hurts, "tira afinidade de Predador");
            if (rarer.Count > 0) return new(Fit.Hurts, "menos chance de " + Names(rarer));
        }
        if (genetic == ExpertGenetic && r.Parts.Any(p => p.SpecializationId != null)) return new(Fit.Helps, "especialização um nível antes");
        return Nothing;
    }

    public string Requirement(Recipe r)
    {
        if (r.Setup is not { } s) return "Não exige pressão, desafio ou genética";
        var needs = new List<string>();
        if (s.Pressure is { } p) needs.Add($"Pressão {p}" + (s.OrHigher ? " ou maior" : ""));
        if (s.ChallengeTier is { } t) needs.Add($"desafios de categoria {t}");
        else if (s.ChallengeOnly) needs.Add("modo Desafio");
        if (s.Genetic is { } g) needs.Add("genética " + geneticName(g));
        var parts = new List<string>();
        if (needs.Count > 0) parts.Add("Requer: " + string.Join(" e ", needs));
        if (s.AvoidGenetic is { } avoid) parts.Add("Não vale com a genética " + geneticName(avoid));
        if (s.Note != null) parts.Add(s.Note);
        return string.Join(". ", parts);
    }

    string Names(IReadOnlyList<Part> parts)
    {
        var n = parts.Select(p => catalog.TryGetValue(p.EvolutionId, out var e) ? e.Name : p.EvolutionId).Distinct().ToList();
        return n.Count < 2 ? string.Concat(n) : string.Join(", ", n.Take(n.Count - 1)) + " e " + n[^1];
    }
}
