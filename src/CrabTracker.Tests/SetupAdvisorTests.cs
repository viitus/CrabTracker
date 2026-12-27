using CrabTracker.Core;
using Xunit;

public class SetupAdvisorTests
{
    const string Fin = "Passive_DorsalFin", Dive = "Dash_Dive", Jaws = "Attack_Jaws", Tail = "Passive_Tail", Vegan = "Passive_Vegan", Meat = "Passive_Carnivore";

    static EvolutionInfo Evo(string id, string name, string[]? bans = null, string? affinity = null, params Prereq[] anyOf) =>
        new(id, name, bans ?? Array.Empty<string>(), anyOf.Length == 0 ? Array.Empty<Prereq[]>() : new[] { anyOf })
        { Affinities = affinity == null ? Array.Empty<string>() : new[] { affinity } };

    static readonly Dictionary<string, EvolutionInfo> Catalog = new[]
    {
        Evo(Fin, "Barbatana Dorsal"), Evo(Dive, "Mergulho", null, "Trickster", new Prereq(Fin, 1)),
        Evo(Jaws, "Mandíbula", null, "Predator"), Evo(Tail, "Cauda", null, "Gregarious"),
        Evo(Vegan, "Vegano", new[] { Meat }, "Prey"), Evo(Meat, "Carnívoro", new[] { Vegan }),
    }.ToDictionary(e => e.Id);

    static Recipe Of(params Part[] parts) => new("x", "", "", parts);
    static Recipe Rule(SetupRule rule) => new("x", "", "", Array.Empty<Part>()) { Setup = rule };
    static readonly Recipe Shark = Of(new(Fin, null), new(Dive, null), new(Jaws, "Stalker"), new(Tail, "CaudalFin"));
    static ChallengeInfo Challenge(params string[] banned) => new("C", "Desafio", banned.ToHashSet());

    readonly SetupAdvisor _a = new(Catalog, id => id == "SpawnOfChaos" ? "Cria do Caos" : id, Lang.Pt);

    [Fact]
    public void ChallengeThatBansPartsIsImpossible() =>
        Assert.Equal(new FitAdvice(Fit.Impossible, "bane Barbatana Dorsal e Mergulho"), _a.ForChallenge(Shark, Challenge(Fin, Dive)));

    [Fact]
    public void ChallengeThatBansTheSpecializationIsImpossible() =>
        Assert.Equal(Fit.Impossible, _a.ForChallenge(Shark, Challenge("Stalker")).Fit);

    [Fact]
    public void ChallengeThatBansTheOnlyPrerequisiteIsImpossible() =>
        Assert.Equal(new FitAdvice(Fit.Impossible, "impede Mergulho"), _a.ForChallenge(Of(new Part(Dive, null)), Challenge(Fin)));

    [Fact]
    public void UnrelatedBanSaysNothing() => Assert.Equal(Fit.None, _a.ForChallenge(Shark, Challenge(Meat)).Fit);

    [Fact]
    public void ChallengeThatStartsWithAPartHelps() =>
        Assert.Equal(new FitAdvice(Fit.Helps, "começa com Barbatana Dorsal"), _a.ForChallenge(Shark, Challenge() with { StartsWith = Fin }));

    [Fact]
    public void RandomEvolutionsHurtOnlyWhenThereAreParts()
    {
        Assert.Equal(Fit.Hurts, _a.ForChallenge(Shark, Challenge() with { RandomEvolutions = true }).Fit);
        Assert.Equal(Fit.None, _a.ForChallenge(Of(), Challenge() with { RandomEvolutions = true }).Fit);
    }

    [Theory]
    [InlineData(3, false, Fit.Required)]
    [InlineData(3, true, Fit.None)]
    [InlineData(2, false, Fit.None)]
    public void TierAchievementMarksOnlyItsUnbeatenChallenges(int tier, bool beaten, Fit fit) =>
        Assert.Equal(fit, _a.ForChallenge(Rule(new(ChallengeOnly: true, ChallengeTier: 3)), Challenge(), tier, beaten).Fit);

    [Theory]
    [InlineData(9, false, Fit.Impossible)]
    [InlineData(10, false, Fit.Required)]
    [InlineData(12, false, Fit.None)] // a descrição não diz "ou maior": não afirmamos nada
    [InlineData(12, true, Fit.Required)]
    public void Pressure(int chosen, bool orHigher, Fit fit) =>
        Assert.Equal(fit, _a.ForPressure(Rule(new(Pressure: 10, OrHigher: orHigher)), chosen).Fit);

    [Fact]
    public void PressureRunDoesNotCountForChallengeAchievements() =>
        Assert.Equal(Fit.Impossible, _a.ForPressure(Rule(new(ChallengeOnly: true)), 20).Fit);

    [Fact]
    public void SharkDoesNotCareAboutPressure() => Assert.Equal(Fit.None, _a.ForPressure(Shark, 0).Fit);

    [Fact]
    public void VeganHurtsPredatorParts() =>
        Assert.Equal(new FitAdvice(Fit.Hurts, "menos chance de Mandíbula"), _a.ForGenetic(Shark, "Vegan"));

    [Fact]
    public void VeganIsImpossibleWhenItBansAPart() =>
        Assert.Equal(new FitAdvice(Fit.Impossible, "bane Carnívoro"), _a.ForGenetic(Of(new Part(Meat, null)), "Vegan"));

    [Fact]
    public void VeganIsNeutralForOtherAffinities() => Assert.Equal(Fit.None, _a.ForGenetic(Of(new Part(Tail, null)), "Vegan").Fit);

    [Fact]
    public void ExpertHelpsOnlyWithSpecializations()
    {
        Assert.Equal(Fit.Helps, _a.ForGenetic(Shark, "Expert").Fit);
        Assert.Equal(Fit.None, _a.ForGenetic(Of(new Part(Jaws, null)), "Expert").Fit);
    }

    [Theory]
    [InlineData("SpawnOfChaos", false, Fit.Required)]
    [InlineData("SpawnOfChaos", true, Fit.Required)]
    [InlineData("Standard", false, Fit.Impossible)]
    [InlineData("Standard", true, Fit.None)] // na Emenda a exigida ainda pode ser a outra
    public void RequiredGenetic(string id, bool splicing, Fit fit) =>
        Assert.Equal(fit, _a.ForGenetic(Rule(new(Genetic: "SpawnOfChaos")), id, splicing).Fit);

    [Fact]
    public void AvoidedGeneticNeverCounts() =>
        Assert.Equal(Fit.Impossible, _a.ForGenetic(Rule(new(AvoidGenetic: "Simple")), "Simple", splicing: true).Fit);

    [Fact]
    public void RequirementText()
    {
        Assert.Equal("Requer: Pressão 10 ou maior e genética Cria do Caos", _a.Requirement(Rule(new(Pressure: 10, OrHigher: true, Genetic: "SpawnOfChaos"))));
        Assert.Equal("Requer: desafios de categoria 3", _a.Requirement(Rule(new(ChallengeOnly: true, ChallengeTier: 3))));
        Assert.Equal("Requer: modo Desafio. Vença com todas as genéticas", _a.Requirement(Rule(new(ChallengeOnly: true, Note: "Vença com todas as genéticas"))));
        Assert.Equal("Vale em Pressão, em Desafios e no Infinito. Não vale com a genética Simple", _a.Requirement(Rule(new(AvoidGenetic: "Simple"))));
        Assert.Equal("Vale em Pressão, em Desafios e no Infinito", _a.Requirement(Shark));
    }

    [Fact]
    public void DuringTheRunBannedPartsAreLostAndNotListedAsBlockers()
    {
        var run = new RunState(new Dictionary<string, int>(), new Dictionary<string, string>(), new HashSet<string>()) { Banned = new HashSet<string> { Fin, "Stalker" } };
        var a = new Advisor(Catalog);
        Assert.Equal(PartStatus.Lost, a.StatusOf(Shark, run, Shark.Parts[0]));
        Assert.Equal(PartStatus.Lost, a.StatusOf(Shark, run, Shark.Parts[2]));
        Assert.Equal(PartStatus.Missing, a.StatusOf(Shark, run, Shark.Parts[3]));
        var owned = run with { Levels = new Dictionary<string, int> { [Fin] = 1 } };
        Assert.Equal(PartStatus.Done, a.StatusOf(Shark, owned, Shark.Parts[0]));
    }
}
