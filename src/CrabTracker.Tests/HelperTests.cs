using CrabTracker.Core;
using Xunit;

public class HelperTests
{
    static EvolutionInfo Evo(string id, params string[] affinities) =>
        new(id, id, Array.Empty<string>(), Array.Empty<IReadOnlyList<Prereq>>()) { Affinities = affinities };

    static readonly Dictionary<string, EvolutionInfo> Catalog =
        new[] { Evo("Jaws", "Predator"), Evo("Herbivore", "Prey"), Evo("Passive_Vegan", "Prey"), Evo("Pouch"), Evo("Tail", "Gregarious"), Evo("Other") }.ToDictionary(e => e.Id);

    static readonly Recipe Predator = new("p", "", "", Array.Empty<Part>()) { Affinity = "Predator", Hurts = new Part[] { new("Herbivore", null) } };
    static readonly Recipe Charm = new("c", "", "", Array.Empty<Part>()) { Helps = new Part[] { new("Pouch", "Provider"), new("Tail", null) } };

    readonly Advisor _a = new(Catalog);

    static RunState Run(Dictionary<string, int>? levels = null, Dictionary<string, string>? specs = null) =>
        new(levels ?? new(), specs ?? new(), new HashSet<string>());

    [Theory]
    [InlineData("Jaws", Verdict.Helps)]
    [InlineData("Herbivore", Verdict.Hurts)]
    [InlineData("Other", Verdict.None)]
    public void AffinityGoalMarksItsCards(string card, Verdict v) => Assert.Equal(v, _a.ForEvolution(Predator, Run(), card).Verdict);

    [Fact]
    public void HelpingEvolutionStillHelpsWhenAlreadyOwned() =>
        Assert.Equal(Verdict.Helps, _a.ForEvolution(Charm, Run(new() { ["Tail"] = 2 }), "Tail").Verdict);

    [Fact]
    public void OwnerOfAHelpingSpecializationHelpsUntilAnotherIsChosen()
    {
        Assert.Equal(Verdict.Helps, _a.ForEvolution(Charm, Run(), "Pouch").Verdict);
        Assert.Equal(Verdict.None, _a.ForEvolution(Charm, Run(new() { ["Pouch"] = 3 }, new() { ["Pouch"] = "Storage" }), "Pouch").Verdict);
    }

    [Fact]
    public void OnlyTheHelpingSpecializationIsMarked()
    {
        Assert.Equal(Verdict.Helps, _a.ForSpecialization(Charm, Run(), "Pouch", "Provider").Verdict);
        Assert.Equal(Verdict.None, _a.ForSpecialization(Charm, Run(), "Pouch", "Storage").Verdict);
    }

    [Fact]
    public void RequiredPartWinsOverHelp()
    {
        var r = Charm with { Parts = new Part[] { new("Tail", null) } };
        Assert.Equal(Verdict.Needed, _a.ForEvolution(r, Run(), "Tail").Verdict);
    }

    [Fact]
    public void ListsWhatTheRunAlreadyHas()
    {
        var run = Run(new() { ["Jaws"] = 1, ["Herbivore"] = 1, ["Other"] = 1 });
        Assert.Equal(new[] { "Jaws" }, _a.Owned(Predator, run, Verdict.Helps));
        Assert.Equal(new[] { "Herbivore" }, _a.Owned(Predator, run, Verdict.Hurts));
        Assert.Empty(_a.Owned(Charm, Run(new() { ["Pouch"] = 1 }), Verdict.Helps));
    }

    [Theory]
    [InlineData(0, Verdict.Hurts)]
    [InlineData(2, Verdict.Hurts)]
    [InlineData(3, Verdict.Helps)]
    [InlineData(4, Verdict.Helps)]
    public void LegendaryOnlyGoalLooksAtTheCardRarity(int rarity, Verdict v) =>
        Assert.Equal(v, _a.ForEvolution(new("m", "", "", Array.Empty<Part>()) { LegendaryOnly = true }, Run(), "Other", rarity).Verdict);

    [Fact]
    public void VeganGeneticHurtsThePredatorGoal() =>
        Assert.Equal(Fit.Hurts, new SetupAdvisor(Catalog, id => id, Lang.Pt).ForGenetic(Predator, "Vegan").Fit);

    static readonly EvolutionInfo Thrower = new("Thrower", "", Array.Empty<string>(), new[] { new[] { new Prereq("Tail", 1) } });
    static readonly Advisor Stones = new(new[] { Evo("Stoner"), Evo("Arms"), Evo("Tail"), Thrower, Evo("Rival") with { Bans = new[] { "Stoner" } } }.ToDictionary(e => e.Id));
    static readonly Recipe Stone = new("s", "", "", new Part[] { new("Stoner", null) })
        { Helps = new Part[] { new("Stoner", null), new("Thrower", "Far"), new("Rival", null), new("Arms", null), new("Tail", null) } };

    static string[] Names(IEnumerable<Part> parts) => parts.Select(p => p.EvolutionId).ToArray();

    /// <summary>Fora da lista: a peça obrigatória e o que a bloquearia. A ordem é a da receita, mesmo se a mais forte ainda depende de outra evolução.</summary>
    [Fact]
    public void SuggestsOnlyOptionalChoices() => Assert.Equal(new[] { "Thrower", "Arms", "Tail" }, Names(Stones.Suggestions(Stone, Run())));

    [Fact]
    public void OwnedAndImpossibleChoicesLeaveTheList()
    {
        Assert.Equal(new[] { "Thrower", "Arms" }, Names(Stones.Suggestions(Stone, Run(new() { ["Tail"] = 1 }))));
        Assert.Equal(new[] { "Arms" }, Names(Stones.Suggestions(Stone, Run(new() { ["Tail"] = 1, ["Thrower"] = 3 }, new() { ["Thrower"] = "Near" }))));
        var run = new RunState(new Dictionary<string, int>(), new Dictionary<string, string>(), new HashSet<string> { "Arms" }) { Banned = new HashSet<string> { "Tail" } };
        Assert.Empty(Stones.Suggestions(Stone, run));
    }

    /// <summary>A obrigatória já aparece com o próprio item no card.</summary>
    [Fact]
    public void RequiredEvolutionIsNotListedAgainAsHelping() =>
        Assert.Equal(new[] { "Arms" }, Stones.Owned(Stone, Run(new() { ["Stoner"] = 1, ["Arms"] = 1 }), Verdict.Helps));

    [Fact]
    public void AffinityGoalSuggestsItsEvolutionsButNotTheLateOnes()
    {
        var a = new Advisor(new[] { Evo("Jaws", "Predator"), Evo("Herbivore", "Predator"), Evo("Aggressive", "Predator") with { Late = true }, Evo("Other") }.ToDictionary(e => e.Id));
        Assert.Equal(new[] { "Jaws" }, Names(a.Suggestions(Predator, Run())));
    }
}
