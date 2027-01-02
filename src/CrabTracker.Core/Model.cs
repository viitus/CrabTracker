namespace CrabTracker.Core;

public record Prereq(string EvolutionId, int MinLevel);
/// <summary>Requires: todos os grupos precisam ser cumpridos; em cada grupo basta uma opção.</summary>
public record EvolutionInfo(string Id, string Name, IReadOnlyList<string> Bans, IReadOnlyList<IReadOnlyList<Prereq>> Requires)
{
    /// <summary>Afinidades ligadas à evolução (Predator, Prey...). Mudam a chance de ela aparecer.</summary>
    public IReadOnlyList<string> Affinities { get; init; } = Array.Empty<string>();
    /// <summary>Só aparece no Infinito ou na luta contra o Chefe Final.</summary>
    public bool Late { get; init; }
}
/// <summary>Onde a conquista pode ser desbloqueada. Mesmos valores do jogo (EUnlockMode); no códice, "Desbloqueável em".</summary>
[Flags]
public enum Modes { None = 0, Pressure = 1, Exploration = 2, Challenges = 4, Endless = 8, All = 15 }
public record Part(string EvolutionId, string? SpecializationId);
public record Recipe(string AchievementId, string Title, string Description, IReadOnlyList<Part> Parts)
{
    /// <summary>Vem do jogo a cada leitura, não do arquivo de receitas.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public Modes Modes { get; init; } = Modes.All;
    /// <summary>O que a conquista exige antes de a partida começar; nulo se não exige nada.</summary>
    public SetupRule? Setup { get; init; }
    /// <summary>Escolhas que facilitam ou dificultam, sem que nenhuma seja obrigatória.</summary>
    public IReadOnlyList<Part> Helps { get; init; } = Array.Empty<Part>();
    public IReadOnlyList<Part> Hurts { get; init; } = Array.Empty<Part>();
    /// <summary>Afinidade que a conquista pede; as evoluções ligadas a ela ajudam.</summary>
    public string? Affinity { get; init; }
    public int AffinityGoal { get; init; }
    /// <summary>Só valem evoluções Lendárias ou Ramificadas.</summary>
    public bool LegendaryOnly { get; init; }
    public string? Tip { get; init; }
    public string? TipEn { get; init; }
    public bool HasGuidance => Parts.Count > 0 || Helps.Count > 0 || Hurts.Count > 0 || Affinity != null || LegendaryOnly;
}

/// <summary>ChallengeTier: só contam os desafios dessa categoria.</summary>
public record SetupRule(int? Pressure = null, bool OrHigher = false, string? Genetic = null, string? AvoidGenetic = null,
    bool ChallengeOnly = false, int? ChallengeTier = null, string? Note = null, string? NoteEn = null)
{
    /// <summary>Genéticas que facilitam a conquista, sem serem exigidas.</summary>
    public IReadOnlyList<GeneticHelp>? GeneticHelps { get; init; }
}

public record GeneticHelp(string Id, string Why, string WhyEn);

/// <summary>Banned: evoluções e especializações que o desafio não oferece.</summary>
public record ChallengeInfo(string Id, string Name, IReadOnlySet<string> Banned, string? StartsWith = null, bool RandomEvolutions = false);

/// <summary>Estado da partida. Specializations: evolução -> especialização escolhida.</summary>
public record RunState(
    IReadOnlyDictionary<string, int> Levels,
    IReadOnlyDictionary<string, string> Specializations,
    IReadOnlySet<string> Locked)
{
    /// <summary>Evoluções e especializações banidas pelo desafio em curso.</summary>
    public IReadOnlySet<string> Banned { get; init; } = new HashSet<string>();
    /// <summary>Genéticas em uso; nulo se não deu para saber.</summary>
    public IReadOnlySet<string>? Genetics { get; init; }
    /// <summary>Quantas vezes o jogador pegou uma carta que não era a escolha de Teimoso.</summary>
    public int StubbornMisses { get; init; }
}

/// <summary>O que o jogador já liberou. Locked: evolução, especialização ou genética ainda travada -> conquista que a dá.</summary>
public record Unlocks(IReadOnlyDictionary<string, string> Locked, int Pressure = 20, bool Challenges = true)
{
    /// <summary>Genéticas e evoluções podem ter o mesmo nome no jogo.</summary>
    public static string Genetic(string id) => "Genetic:" + id;
}

public enum Verdict { None, Needed, Prerequisite, Blocks, Helps, Hurts }
public enum PartStatus { Done, Missing, Locked, Lost }
public record Advice(Verdict Verdict, string? AffectedEvolutionId);

public enum Fit { None, Helps, Required, Hurts, Impossible }
public record FitAdvice(Fit Fit, string Reason);
