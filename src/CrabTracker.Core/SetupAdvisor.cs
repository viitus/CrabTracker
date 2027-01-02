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
        if (WrongMode(r, pressure == 0 ? Modes.Exploration : Modes.Pressure, pressure) is { } wrong) return new(Fit.Impossible, Lower(wrong));
        if (r.Setup is not { } rule) return Nothing;
        if (rule.ChallengeOnly) return new(Fit.Impossible, lang.T("só conta no modo Desafio", "only counts in Challenge mode"));
        if (rule.Pressure is not { } need) return Nothing;
        if (pressure < need) return new(Fit.Impossible, lang.T($"precisa de Pressão {need}", $"needs Pressure {need}"));
        return pressure == need || rule.OrHigher ? new(Fit.Required, lang.T("serve para a conquista", "works for this achievement")) : Nothing;
    }

    public FitAdvice ForChallenge(Recipe r, ChallengeInfo c, int? tier = null, bool beaten = false)
    {
        if (WrongMode(r, Modes.Challenges) is { } wrong) return new(Fit.Impossible, Lower(wrong));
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
        if (r.Setup?.GeneticHelps?.FirstOrDefault(h => h.Id == genetic) is { } help) return new(Fit.Helps, lang.T(help.Why, help.WhyEn));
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
        if (r.Setup is not { } s) return Where(r);
        var needs = new List<string>();
        if (s.Pressure is { } p) needs.Add(lang.T("Pressão ", "Pressure ") + p + (s.OrHigher ? lang.T(" ou maior", " or higher") : ""));
        if (s.ChallengeTier is { } t) needs.Add(lang.T($"desafios de categoria {t}", $"tier {t} Challenges"));
        else if (s.ChallengeOnly) needs.Add(lang.T("modo Desafio", "Challenge mode"));
        if (s.Genetic is { } g) needs.Add(lang.T("genética ", "genetic ") + geneticName(g));
        var parts = new List<string>();
        // Uma pressão ou o modo Desafio exigidos já dizem onde a conquista vale.
        if (s.Pressure == null && !s.ChallengeOnly) parts.Add(Where(r));
        if (needs.Count > 0) parts.Add(lang.T("Requer: ", "Requires: ") + string.Join(lang.T(" e ", " and "), needs));
        if (s.AvoidGenetic is { } avoid) parts.Add(lang.T("Não vale com a genética ", "Doesn't count with genetic ") + geneticName(avoid));
        if (lang.Of(s.Note, s.NoteEn) is { } note) parts.Add(note);
        return string.Join(". ", parts);
    }

    /// <summary>Aviso quando a conquista não pode sair na partida; nulo se pode.</summary>
    public string? WrongMode(Recipe r, Modes current, int pressure = 0)
    {
        if ((r.Modes & current) != 0) return null;
        // O Infinito é a continuação de uma vitória em Pressão alta.
        if (r.Modes == Modes.Endless && current == Modes.Pressure) return pressure >= EndlessPressure ? null : Where(r);
        return current switch
        {
            Modes.Challenges => lang.T("Não vale em Desafios", "Doesn't count in Challenges"),
            Modes.Endless => lang.T("Não vale no Infinito", "Doesn't count in Endless"),
            Modes.Exploration => lang.T("Não vale no modo Exploração", "Doesn't count in Exploration mode"),
            _ => lang.T("Não vale em Partidas de Pressão", "Doesn't count in Pressure runs"),
        };
    }

    /// <summary>Por que a partida em curso não serve para a conquista: modo, pressão ou genética; nulo se serve.</summary>
    public string? WrongNow(Recipe r, Modes current, int pressure, RunState s)
    {
        if (WrongMode(r, current, pressure) is { } mode) return mode;
        var start = lang.T("Não vale nesta partida: ", "Doesn't count this run: ");
        if (current == Modes.Pressure && r.Setup?.Pressure is { } need && pressure < need) return start + lang.T("precisa de Pressão ", "needs Pressure ") + need;
        if (r.Setup?.AvoidGenetic is { } avoid && s.Genetics?.Contains(avoid) == true)
            return start + lang.T($"a genética {geneticName(avoid)} está em uso", $"genetic {geneticName(avoid)} is in use");
        return WrongRun(r, s);
    }

    /// <summary>Aviso quando a genética exigida falta na partida ou já foi desperdiçada; nulo se está tudo certo.</summary>
    public string? WrongRun(Recipe r, RunState s)
    {
        if (r.Setup?.Genetic is not { } need || s.Genetics is not { } used) return null;
        if (!used.Contains(need)) return lang.T("Não vale nesta partida: falta a genética ", "Doesn't count this run: missing genetic ") + geneticName(need);
        if (!Stubborn.Wanted(r) || s.StubbornMisses is not (> 0 and var n)) return null;
        return lang.T("Não dá mais nesta partida: ", "No longer possible this run: ") + n
            + (n == 1 ? lang.T(" escolha sem o ícone de DNA", " choice without the DNA icon") : lang.T(" escolhas sem o ícone de DNA", " choices without the DNA icon"));
    }

    /// <summary>O que falta liberar no jogo antes de a conquista ser possível; nulo se nada falta.</summary>
    public string? NotYet(Recipe r, Unlocks u)
    {
        var start = lang.T("Falta liberar ", "Not unlocked yet: ");
        string From(string key) => lang.T(", da conquista ", ", from the achievement ") + u.Locked[key];
        if ((r.Setup?.Pressure ?? (r.Modes == Modes.Endless ? EndlessPressure : 0)) is var need && u.Pressure < need) return start + lang.T("a Pressão ", "Pressure ") + need;
        if (r.Modes == Modes.Challenges && !u.Challenges) return start + lang.T("os Desafios", "Challenges");
        if (r.Setup?.Genetic is { } g && u.Locked.ContainsKey(Unlocks.Genetic(g))) return start + lang.T("a genética ", "genetic ") + geneticName(g) + From(Unlocks.Genetic(g));
        foreach (var p in r.Parts)
        {
            if (LockedOn(p.EvolutionId, u, new()) is { } id) return start + NameOf(id) + From(id);
            if (p.SpecializationId is { } spec && u.Locked.ContainsKey(spec)) return start + lang.T("uma especialização de ", "a specialisation of ") + NameOf(p.EvolutionId) + From(spec);
        }
        return null;
    }

    /// <summary>A própria evolução, se travada, ou a que trava o único caminho até ela.</summary>
    string? LockedOn(string id, Unlocks u, HashSet<string> above)
    {
        if (u.Locked.ContainsKey(id)) return id;
        if (!above.Add(id) || !catalog.TryGetValue(id, out var e)) return null;
        var found = e.Requires.Where(g => g.Count > 0).Select(g => g.Select(q => LockedOn(q.EvolutionId, u, above)).ToList())
            .FirstOrDefault(g => g.All(x => x != null))?[0];
        above.Remove(id);
        return found;
    }

    string NameOf(string id) => catalog.TryGetValue(id, out var e) ? e.Name : id;

    const int EndlessPressure = 10;

    /// <summary>Exploração fica de fora do texto: só valem nela o tutorial, abrir o Discord e juntar todas as genéticas.</summary>
    public string Where(Recipe r) => (r.Modes & ~Modes.Exploration) switch
    {
        Modes.Pressure => lang.T("Só vale em Partidas de Pressão", "Only counts in Pressure runs"),
        Modes.Challenges => lang.T("Só vale em Desafios", "Only counts in Challenges"),
        Modes.Endless => lang.T("Só vale no Infinito (Pressão 10 ou maior)", "Only counts in Endless (Pressure 10 or higher)"),
        Modes.Pressure | Modes.Challenges => lang.T("Só vale em Partidas de Pressão e em Desafios", "Only counts in Pressure runs and Challenges"),
        Modes.Pressure | Modes.Endless => lang.T("Só vale em Partidas de Pressão e no Infinito", "Only counts in Pressure runs and Endless"),
        Modes.Challenges | Modes.Endless => lang.T("Só vale em Desafios e no Infinito", "Only counts in Challenges and Endless"),
        _ => lang.T("Vale em Pressão, em Desafios e no Infinito", "Counts in Pressure, Challenges and Endless"),
    };

    static string Lower(string s) => char.ToLowerInvariant(s[0]) + s[1..];

    string Names(IReadOnlyList<Part> parts)
    {
        var n = parts.Select(p => catalog.TryGetValue(p.EvolutionId, out var e) ? e.Name : p.EvolutionId).Distinct().ToList();
        return n.Count < 2 ? string.Concat(n) : string.Join(", ", n.Take(n.Count - 1)) + lang.T(" e ", " and ") + n[^1];
    }
}
