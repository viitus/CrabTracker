namespace CrabTracker.Core;

/// <summary>Diz como cada escolha afeta a conquista, simulando a escolha e comparando as peças antes e depois.</summary>
public class Advisor(IReadOnlyDictionary<string, EvolutionInfo> catalog)
{
    static readonly Advice Nothing = new(Verdict.None, null);

    public Advice ForEvolution(Recipe r, RunState s, string evolutionId, int? rarity = null)
    {
        var after = s with { Levels = With(s.Levels, evolutionId, Level(s, evolutionId) + 1) };
        if (NewlyLost(r, s, after) is { } lost) return new(Verdict.Blocks, lost);
        if (r.Parts.Any(p => p.EvolutionId == evolutionId && StatusOf(r, s, p) is (PartStatus.Missing or PartStatus.Locked)))
            return new(Verdict.Needed, evolutionId);

        var unlocks = r.Parts.FirstOrDefault(p =>
            Level(s, p.EvolutionId) == 0 && StatusOf(r, s, p) != PartStatus.Lost &&
            OpenGroups(s, p.EvolutionId).Any(g => g.Any(q => q.EvolutionId == evolutionId)));
        if (unlocks != null) return new(Verdict.Prerequisite, unlocks.EvolutionId);
        if (r.LegendaryOnly && rarity is { } level) return new(level >= LegendaryRarity ? Verdict.Helps : Verdict.Hurts, null);
        return new(Effect(r, s, evolutionId), null);
    }

    /// <summary>Raridades do jogo: 0 Comum, 1 Rara, 2 Épica, 3 Lendária, 4 Ramificada.</summary>
    const int LegendaryRarity = 3;

    Verdict Effect(Recipe r, RunState s, string id)
    {
        if (r.Hurts.Any(p => p.EvolutionId == id && p.SpecializationId == null)) return Verdict.Hurts;
        var helps = r.Helps.Any(p => p.EvolutionId == id && (p.SpecializationId == null
                || !s.Banned.Contains(p.SpecializationId) && (!s.Specializations.TryGetValue(id, out var chosen) || chosen == p.SpecializationId)))
            || r.Affinity != null && catalog.TryGetValue(id, out var e) && e.Affinities.Contains(r.Affinity);
        return helps ? Verdict.Helps : Verdict.None;
    }

    /// <summary>Evoluções da partida que já ajudam (ou atrapalham) a conquista, fora as obrigatórias, que têm linha própria.</summary>
    public IReadOnlyList<string> Owned(Recipe r, RunState s, Verdict effect) => s.Levels.Keys.Where(id =>
    {
        if (r.Parts.Any(p => p.EvolutionId == id)) return false;
        var specialized = (effect == Verdict.Helps ? r.Helps : r.Hurts).Where(p => p.EvolutionId == id && p.SpecializationId != null).ToList();
        if (specialized.Count == 0) return Effect(r, s, id) == effect;
        return s.Specializations.TryGetValue(id, out var chosen) && specialized.Any(p => p.SpecializationId == chosen)
            || (effect == Verdict.Helps ? r.Helps : r.Hurts).Any(p => p.EvolutionId == id && p.SpecializationId == null);
    }).ToList();

    /// <summary>Escolhas opcionais que ainda podem aparecer nesta partida; na ordem da receita (da mais forte para a mais fraca); nas de afinidade, primeiro as que não dependem de outra evolução.</summary>
    public IReadOnlyList<Part> Suggestions(Recipe r, RunState s)
    {
        var affinity = r.Affinity == null ? Enumerable.Empty<Part>()
            : catalog.Values.Where(e => !e.Late && Effect(r, s, e.Id) == Verdict.Helps).Select(e => new Part(e.Id, null));
        var open = r.Helps.Concat(affinity).Distinct()
            .Where(p => StatusOf(r, s, p) == PartStatus.Missing && !r.Parts.Any(q => q.EvolutionId == p.EvolutionId && (p.SpecializationId == null || q.SpecializationId != null)))
            .Where(p => ForEvolution(r, s, p.EvolutionId).Verdict != Verdict.Blocks
                        && (p.SpecializationId == null || ForSpecialization(r, s, p.EvolutionId, p.SpecializationId).Verdict != Verdict.Blocks)).ToList();
        return open.Where(p => p.SpecializationId == null || !open.Any(q => q.EvolutionId == p.EvolutionId && q.SpecializationId == null))
            .OrderBy(p => !r.Helps.Contains(p) && Level(s, p.EvolutionId) == 0 && OpenGroups(s, p.EvolutionId).Count > 0).ToList();
    }

    public Advice ForSpecialization(Recipe r, RunState s, string evolutionId, string specializationId)
    {
        var after = s with
        {
            Levels = With(s.Levels, evolutionId, Math.Max(1, Level(s, evolutionId))),
            Specializations = With(s.Specializations, evolutionId, specializationId),
        };
        if (NewlyLost(r, s, after) is { } lost) return new(Verdict.Blocks, lost);
        var needed = r.Parts.Any(p => p.EvolutionId == evolutionId && p.SpecializationId == specializationId
                                      && StatusOf(r, s, p) != PartStatus.Done);
        if (needed) return new(Verdict.Needed, evolutionId);
        bool Marked(IReadOnlyList<Part> list) => list.Any(p => p.EvolutionId == evolutionId && p.SpecializationId == specializationId);
        return Marked(r.Hurts) ? new(Verdict.Hurts, null) : Marked(r.Helps) ? new(Verdict.Helps, null) : Nothing;
    }

    public PartStatus StatusOf(Recipe r, RunState s, Part p)
    {
        if (Level(s, p.EvolutionId) > 0)
        {
            if (p.SpecializationId is null) return PartStatus.Done;
            if (!s.Specializations.TryGetValue(p.EvolutionId, out var chosen))
                return s.Banned.Contains(p.SpecializationId) ? PartStatus.Lost : PartStatus.Missing;
            return chosen == p.SpecializationId ? PartStatus.Done : PartStatus.Lost;
        }
        if (IsBanned(s, p.EvolutionId) || p.SpecializationId is { } spec && s.Banned.Contains(spec)) return PartStatus.Lost;
        if (OpenGroups(s, p.EvolutionId).Any(g => g.All(q => Level(s, q.EvolutionId) == 0 && IsBanned(s, q.EvolutionId)))) return PartStatus.Lost;
        return s.Locked.Contains(p.EvolutionId) ? PartStatus.Locked : PartStatus.Missing;
    }

    public bool IsLost(Recipe r, RunState s) => r.Parts.Any(p => StatusOf(r, s, p) == PartStatus.Lost);

    /// <summary>Evoluções que, se escolhidas agora, tornariam a conquista impossível.</summary>
    public IReadOnlyList<string> Blockers(Recipe r, RunState s) => catalog.Keys
        .Where(id => Level(s, id) == 0 && !IsBanned(s, id) && ForEvolution(r, s, id).Verdict == Verdict.Blocks).ToList();

    string? NewlyLost(Recipe r, RunState before, RunState after) => r.Parts.FirstOrDefault(p =>
        StatusOf(r, before, p) != PartStatus.Lost && StatusOf(r, after, p) == PartStatus.Lost)?.EvolutionId;

    static int Level(RunState s, string id) => s.Levels.TryGetValue(id, out var l) ? l : 0;
    IReadOnlyList<IReadOnlyList<Prereq>> OpenGroups(RunState s, string id) => catalog.TryGetValue(id, out var e)
        ? e.Requires.Where(g => !g.Any(q => Level(s, q.EvolutionId) >= q.MinLevel)).ToList()
        : Array.Empty<IReadOnlyList<Prereq>>();
    bool IsBanned(RunState s, string id) => s.Banned.Contains(id) || s.Levels.Any(o => o.Value > 0 && o.Key != id && (Bans(o.Key, id) || Bans(id, o.Key)));
    bool Bans(string a, string b) => catalog.TryGetValue(a, out var e) && e.Bans.Contains(b);

    static Dictionary<string, T> With<T>(IReadOnlyDictionary<string, T> d, string key, T value) => new(d) { [key] = value };
}
