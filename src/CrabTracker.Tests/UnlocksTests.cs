using CrabTracker.Core;
using Xunit;

/// <summary>Conquistas que dependem de algo que o jogador ainda não liberou.</summary>
public class UnlocksTests
{
    static EvolutionInfo Evo(string id, string name, params string[] anyOf) => new(id, name, Array.Empty<string>(),
        anyOf.Length == 0 ? Array.Empty<IReadOnlyList<Prereq>>() : new[] { anyOf.Select(x => new Prereq(x, 1)).ToArray() });
    static readonly Dictionary<string, EvolutionInfo> Catalog = new[]
    {
        Evo("Fin", "Barbatana"), Evo("Dive", "Mergulho", "Fin"), Evo("Arms", "Braços"), Evo("Tentacles", "Tentáculos"),
        Evo("Pincer", "Pinça", "Arms", "Tentacles"), Evo("LoopA", "A", "LoopB"), Evo("LoopB", "B", "LoopA"),
    }.ToDictionary(e => e.Id);

    static readonly SetupAdvisor Pt = new(Catalog, id => id == "Stubborn" ? "Teimoso" : id, Lang.Pt), En = new(Catalog, id => id, Lang.En);
    static Recipe Of(params Part[] parts) => new("x", "", "", parts);
    static Recipe Rule(Modes modes, SetupRule? rule = null) => new("x", "", "", Array.Empty<Part>()) { Modes = modes, Setup = rule };
    static Unlocks Locked(params string[] ids) => new(ids.ToDictionary(i => i, _ => "Nadador"));

    [Fact]
    public void EverythingUnlockedIsFine()
    {
        Assert.Null(Pt.NotYet(Of(new("Dive", "S"), new("Pincer", null)), Locked()));
        Assert.Null(Pt.NotYet(Rule(Modes.Pressure, new(Pressure: 20, Genetic: "Stubborn")), Locked("Arms")));
        Assert.Null(Pt.NotYet(Of(new Part("LoopA", null)), Locked()));
    }

    [Fact]
    public void LockedPieceSaysWhichAchievementGivesIt()
    {
        Assert.Equal("Falta liberar Mergulho, da conquista Nadador", Pt.NotYet(Of(new Part("Dive", null)), Locked("Dive")));
        Assert.Equal("Not unlocked yet: Mergulho, from the achievement Nadador", En.NotYet(Of(new Part("Dive", null)), Locked("Dive")));
        Assert.Equal("Falta liberar uma especialização de Mergulho, da conquista Nadador", Pt.NotYet(Of(new Part("Dive", "S")), Locked("S")));
    }

    [Fact]
    public void LockedPrerequisiteCountsOnlyWhenThereIsNoOtherWay()
    {
        Assert.Equal("Falta liberar Barbatana, da conquista Nadador", Pt.NotYet(Of(new Part("Dive", null)), Locked("Fin")));
        Assert.Null(Pt.NotYet(Of(new Part("Pincer", null)), Locked("Arms")));
        Assert.NotNull(Pt.NotYet(Of(new Part("Pincer", null)), Locked("Arms", "Tentacles")));
    }

    [Fact]
    public void GeneticPressureAndChallenges()
    {
        Assert.Equal("Falta liberar a genética Teimoso, da conquista Nadador", Pt.NotYet(Rule(Modes.Pressure, new(Genetic: "Stubborn")), Locked(Unlocks.Genetic("Stubborn"))));
        Assert.Equal("Falta liberar a Pressão 20", Pt.NotYet(Rule(Modes.Pressure, new(Pressure: 20)), Locked() with { Pressure = 19 }));
        Assert.Equal("Not unlocked yet: Pressure 10", En.NotYet(Rule(Modes.Endless), Locked() with { Pressure = 9 }));
        Assert.Null(Pt.NotYet(Rule(Modes.Pressure | Modes.Endless), Locked() with { Pressure = 1 }));
        Assert.Equal("Falta liberar os Desafios", Pt.NotYet(Rule(Modes.Challenges), Locked() with { Challenges = false }));
        Assert.Null(Pt.NotYet(Rule(Modes.Pressure | Modes.Challenges), Locked() with { Challenges = false }));
    }

    [Fact]
    public void FilterChoiceIsRemembered()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        Assert.False(Settings.Load(path).OnlyValid);
        new Settings { OnlyValid = true }.Save(path);
        Assert.True(Settings.Load(path).OnlyValid);
        File.Delete(path);
    }
}
