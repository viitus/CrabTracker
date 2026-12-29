namespace CrabTracker.Core;

public enum Clash { None, Warning, Conflict }
public record ClashAdvice(Clash Level, string Reason);

/// <summary>Diz se duas conquistas cabem na mesma partida. Conflito: impossível cumprir as duas. Aviso: uma dificulta a outra.</summary>
public class PairAdvisor(IReadOnlyDictionary<string, EvolutionInfo> catalog, Lang lang)
{
    static readonly ClashAdvice Nothing = new(Clash.None, "");

    // O jogo não guarda estes objetivos como dado: vêm da descrição de cada conquista.
    static readonly HashSet<string>
        DealsNone = Ids("Genetic_Dove Feats_Zen"),
        Deals = Ids("Genetic_Bonk Feats_Megabonk Feats_Ultrabonk Playstyle_MountainMan Feats_Brute Feats_Bruter Feats_Brutest Evolution_Toxic " +
                    "Genetic_Spiky Genetic_Bullseye Feats_GetTurtled Feats_Yeet Feats_HowDoYouLikeItThen Feats_Wahoo Feats_PestControl " +
                    "Feats_TwoBirdsOneStone Feats_Sniped Feats_Ole"),
        TakesNone = Ids("Feats_CantTouchThis Feats_Zen"),
        // Espinhas devolvem uma parte do dano recebido.
        Takes = Ids("Evolution_Resistant Evolution_NotEvenYourself Genetic_Spiky Feats_GetTurtled");

    static HashSet<string> Ids(string s) => s.Split(' ').ToHashSet();
    /// <summary>Todos os ids escritos à mão, para os testes conferirem com o jogo.</summary>
    public static IEnumerable<string> ListedIds => DealsNone.Concat(Deals).Concat(TakesNone).Concat(Takes);

    public ClashAdvice Between(Recipe a, Recipe b)
    {
        if (a.AchievementId == b.AchievementId) return Nothing;
        if ((Mode(a, b) ?? Evolutions(a, b)) is { } reason) return new(Clash.Conflict, reason);
        return Goals(a, b) ?? Goals(b, a) ?? Warning(a, b);
    }

    string? Mode(Recipe a, Recipe b)
    {
        // O Infinito continua uma partida de Pressão: conta como o mesmo modo.
        static Modes Run(Modes m) => (m & Modes.Endless) != 0 ? m | Modes.Pressure : m;
        return (Run(a.Modes) & Run(b.Modes)) != 0 ? null
            : lang.T("uma só vale em Desafios e a outra não", "one only counts in Challenges and the other doesn't");
    }

    string? Evolutions(Recipe a, Recipe b)
    {
        foreach (var p in a.Parts)
            if (p.SpecializationId != null && b.Parts.Any(q => q.EvolutionId == p.EvolutionId && q.SpecializationId is { } s && s != p.SpecializationId))
                return lang.T("pedem especializações diferentes de ", "they need different specialisations of ") + Name(p.EvolutionId);
        HashSet<string> mine = Needs(a), other = Needs(b);
        foreach (var x in mine)
            foreach (var y in other)
            {
                if (Bans(x, y)) return Name(x) + lang.T(" bane ", " bans ") + Name(y);
                if (Bans(y, x)) return Name(y) + lang.T(" bane ", " bans ") + Name(x);
            }
        var all = mine.Union(other).ToList();
        foreach (var id in all.Where(catalog.ContainsKey))
            foreach (var g in catalog[id].Requires.Where(g => g.Count > 0))
            {
                var banners = g.Select(o => all.FirstOrDefault(x => Bans(x, o.EvolutionId) || Bans(o.EvolutionId, x))).ToList();
                if (banners.Contains(null)) continue;
                var options = string.Join(lang.T(" ou ", " or "), g.Select(o => Name(o.EvolutionId)).Distinct());
                var by = string.Join(lang.T(" e ", " and "), banners.Distinct().Select(x => Name(x!)));
                return lang.T($"{Name(id)} precisa de {options}, que {by} bane", $"{Name(id)} needs {options}, banned by {by}");
            }
        return null;
    }

    /// <summary>As peças e tudo que elas exigem sem dar outra opção.</summary>
    HashSet<string> Needs(Recipe r)
    {
        var found = new HashSet<string>();
        var todo = new Stack<string>(r.Parts.Select(p => p.EvolutionId));
        while (todo.TryPop(out var id))
            if (found.Add(id) && catalog.TryGetValue(id, out var e))
                foreach (var g in e.Requires.Where(g => g.Count == 1)) todo.Push(g[0].EvolutionId);
        return found;
    }

    ClashAdvice? Goals(Recipe a, Recipe b)
    {
        string? why = DealsNone.Contains(a.AchievementId) && Deals.Contains(b.AchievementId) ? lang.T("uma pede causar dano e a outra proíbe", "one needs you to deal damage and the other forbids it")
            : TakesNone.Contains(a.AchievementId) && Takes.Contains(b.AchievementId) ? lang.T("uma pede receber dano e a outra proíbe", "one needs you to take damage and the other forbids it")
            : null;
        if (why == null) return null;
        // Depois de vencer sem dano, dá para continuar no Infinito e aí causar dano.
        return (b.Modes & Modes.Endless) != 0
            ? new(Clash.Warning, why + lang.T(". Só dá vencendo antes e seguindo no Infinito", ". Only by winning first, then in Endless"))
            : new(Clash.Conflict, why);
    }

    ClashAdvice Warning(Recipe a, Recipe b)
    {
        if (a.Setup?.Genetic is { } g && b.Setup?.Genetic is { } h && g != h)
            return new(Clash.Warning, lang.T("exigem genéticas diferentes: só com Emenda", "they need different genetics: only with Splicing"));
        if (a.LegendaryOnly && b.Parts.Count > 0 || b.LegendaryOnly && a.Parts.Count > 0)
            return new(Clash.Warning, lang.T("as peças também precisam ser Lendárias ou Ramificadas", "the pieces must also be Legendary or Branched"));
        var both = Opposed(a, b).Concat(Opposed(b, a)).Distinct().Select(Name).ToList();
        if (both.Count == 0) return Nothing;
        var names = string.Join(", ", both.Take(2)) + (both.Count > 2 ? lang.T($" e mais {both.Count - 2}", $" and {both.Count - 2} more") : "");
        return new(Clash.Warning, both.Count == 1
            ? lang.T($"{names} ajuda uma e atrapalha a outra", $"{names} helps one and hurts the other")
            : lang.T($"{names} ajudam uma e atrapalham a outra", $"{names} help one and hurt the other"));
    }

    static IEnumerable<string> Opposed(Recipe helped, Recipe hurt) => hurt.Hurts
        .Where(h => helped.Parts.Concat(helped.Helps).Any(p => p.EvolutionId == h.EvolutionId && (h.SpecializationId == null || h.SpecializationId == p.SpecializationId)))
        .Select(h => h.EvolutionId);

    bool Bans(string a, string b) => a != b && catalog.TryGetValue(a, out var e) && e.Bans.Contains(b);
    string Name(string id) => catalog.TryGetValue(id, out var e) ? e.Name : id;
}
