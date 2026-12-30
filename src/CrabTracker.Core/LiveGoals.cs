namespace CrabTracker.Core;

/// <summary>Números que o jogo guarda durante a partida, ou no salvamento, mas que não aparecem como progresso da conquista.</summary>
public enum Meter
{
    Turtoids, Allies, PreyParty, Musicians, Blinded, Mushrooms, Moults, Carcinisation, Mutagen,
    Size, Dodge, Speed, Plating, SelfDamage, BossTime, FinalBossTime, Level, DamageDealt, AnyDamage, DamageTaken, Extinctions,
    BeatenChallenges, FinalisedChallenges, TierChallenges, Genetics, MasteredGenetics,
}

/// <summary>AtMost: vence quem fica no limite ou abaixo dele. Goal nulo: a meta vem do jogo junto com o valor.</summary>
public record LiveGoal(Meter Meter, double? Goal = null, string Unit = "", bool AtMost = false)
{
    /// <summary>Fora da partida só existem os números do salvamento.</summary>
    public bool OnlyInRun => Meter < Meter.BeatenChallenges;

    /// <summary>Arredonda sempre contra o jogador: 159,9% não aparece como 160%.</summary>
    public string Text(double value, double? goal, Lang lang)
    {
        var end = goal ?? Goal ?? 0;
        if (!AtMost) return $"{(long)Math.Floor(value + Tiny)}/{end:0}{Unit}";
        var now = $"{(long)Math.Ceiling(value - Tiny)}{Unit}";
        return end == 0 ? lang.T("dano: ", "damage: ") + now : $"{now}, {lang.T("máx.", "max")} {end:0}{Unit}";
    }
    const double Tiny = 0.001;
}

/// <summary>Conferido no código do jogo (versão 1.3.3): o que cada conquista compara, e com qual número.</summary>
public static class LiveGoals
{
    public static LiveGoal? Of(string achievementId) => All.TryGetValue(achievementId, out var g) ? g : null;

    public static readonly IReadOnlyDictionary<string, LiveGoal> All = new Dictionary<string, LiveGoal>
    {
        ["Feats_ILikeTurtles"] = new(Meter.Turtoids, 10),
        ["Feats_Frens"] = new(Meter.Allies, 12),
        ["Feats_IntrovertParty"] = new(Meter.PreyParty),
        ["Feats_DarwinsMusicians"] = new(Meter.Musicians, 4),
        ["Evolution_BlindingStrike"] = new(Meter.Blinded, 3),
        ["Evolution_Mycologist"] = new(Meter.Mushrooms, 5),
        ["Feats_100Coats"] = new(Meter.Moults, 10),
        ["Evolution_Carcinised"] = new(Meter.Carcinisation, 4),
        ["Evolution_CarcinisedPlus"] = new(Meter.Carcinisation, 7),
        ["Feats_CarcinisedPlusPlus"] = new(Meter.Carcinisation, 10),
        // O progresso do jogo guarda o maior valor já atingido; aqui interessa o que se tem agora.
        ["Playstyle_Hoarder"] = new(Meter.Mutagen, 50),
        ["Playstyle_HoarderPlus"] = new(Meter.Mutagen, 100),
        ["Playstyle_HoarderPlusPlus"] = new(Meter.Mutagen, 200),
        // Aqui o progresso do jogo é o recorde guardado na Steam, não o dano desta partida.
        ["Feats_Brute"] = new(Meter.DamageDealt, 20000),
        ["Feats_Bruter"] = new(Meter.DamageDealt, 35000),
        ["Feats_Brutest"] = new(Meter.DamageDealt, 50000),
        ["Genetic_Grandiose"] = new(Meter.Size, 160, "%"),
        ["Playstyle_Chonkers"] = new(Meter.Size, 200, "%"),
        ["Genetic_Minimalist"] = new(Meter.Size, 50, "%", AtMost: true),
        ["Playstyle_Dechonked"] = new(Meter.Size, 40, "%", AtMost: true),
        ["Evolution_Shifty"] = new(Meter.Dodge, 30, "%"),
        ["Playstyle_Dodgy"] = new(Meter.Dodge, 75, "%"),
        ["Feats_YouShowSpeed"] = new(Meter.Speed, 12),
        ["Feats_HalfPlated"] = new(Meter.Plating),
        ["Evolution_NotEvenYourself"] = new(Meter.SelfDamage),
        ["Feats_InARush"] = new(Meter.BossTime, 15, "s", AtMost: true),
        ["Feats_InARushPlus"] = new(Meter.BossTime, 5, "s", AtMost: true),
        ["Feats_CarciniseThis"] = new(Meter.FinalBossTime, 15, "s", AtMost: true),
        ["Feats_Extinction_2"] = new(Meter.Extinctions, 2),
        ["Feats_Extinction_3"] = new(Meter.Extinctions, 3),
        ["Feats_Extinction_4"] = new(Meter.Extinctions, 4),
        ["Feats_Extinction_5"] = new(Meter.Extinctions, 5),
        ["Genetic_Underdog"] = new(Meter.Level, 30, AtMost: true),
        ["Genetic_Dove"] = new(Meter.DamageDealt, 0, AtMost: true),
        ["Feats_CantTouchThis"] = new(Meter.DamageTaken, 0, AtMost: true),
        ["Feats_Zen"] = new(Meter.AnyDamage, 0, AtMost: true),
        ["Feats_Challengednt"] = new(Meter.BeatenChallenges),
        ["Feats_Really"] = new(Meter.FinalisedChallenges),
        ["Feats_Challenger_1"] = new(Meter.TierChallenges),
        ["Feats_Challenger_2"] = new(Meter.TierChallenges),
        ["Feats_Challenger_3"] = new(Meter.TierChallenges),
        ["Feats_Challenger_4"] = new(Meter.TierChallenges),
        ["Feats_Challenger_5"] = new(Meter.TierChallenges),
        ["Feats_Challenger_6"] = new(Meter.TierChallenges),
        ["Feats_Challenger_7"] = new(Meter.TierChallenges),
        ["Feats_FullCast"] = new(Meter.Genetics),
        ["Feats_Complete"] = new(Meter.MasteredGenetics),
    };
}

/// <summary>Um aliado encantado: Kind é o número do jogo para o animal, em dezenas por espécie (30 a 32 são Cascoferas).</summary>
public record Ally(int Kind, bool CanAttack);

/// <summary>As contas que o jogo faz com os aliados encantados.</summary>
public static class Party
{
    const int Turtoid = 30, HatBirb = 40, Pantther = 50, Pilferret = 70, Crabbybara = 110;
    static bool Is(Ally a, int kind) => a.Kind >= kind && a.Kind <= kind + (kind == Crabbybara ? 1 : 2);

    public static int Turtoids(IEnumerable<Ally> all) => all.Count(a => Is(a, Turtoid));

    /// <summary>Quantas das quatro espécies já estão no grupo.</summary>
    public static int Musicians(IReadOnlyList<Ally> all) => new[] { Crabbybara, Pilferret, Pantther, HatBirb }.Count(k => all.Any(a => Is(a, k)));

    /// <summary>Presa é quem não ataca, mais Chapepio e Furapilha. Um só aliado de outro tipo impede a conquista, por isso ele aumenta a meta.</summary>
    public static (int Prey, int Goal) Prey(IReadOnlyList<Ally> all) =>
        (all.Count(a => !a.CanAttack || Is(a, HatBirb) || Is(a, Pilferret)), Math.Max(5, all.Count));
}
