using CrabTracker.Core;
using Xunit;

/// <summary>O caminho até uma peça que exige outras evoluções antes, como Braços → Pinça → Pinça-pistola.</summary>
public class PathTests
{
    static EvolutionInfo Evo(string id, params Prereq[][] requires) => new(id, id, Array.Empty<string>(), requires);
    static Prereq[] Any(params (string id, int level)[] options) => options.Select(o => new Prereq(o.id, o.level)).ToArray();

    static readonly Dictionary<string, EvolutionInfo> Catalog = new[]
    {
        Evo("Pistol", Any(("Pincer", 1))), Evo("Pincer", Any(("Tentacles", 3), ("Arms", 1))), Evo("Arms"), Evo("Tentacles"),
        Evo("Stoner", Any(("Arms", 1), ("Tentacles", 1), ("Thrower", 1))), Evo("Thrower", Any(("Tail", 1))), Evo("Tail"),
        Evo("Dive", Any(("Fin", 1), ("Wings", 1))), Evo("Fin"), Evo("Wings"),
        new EvolutionInfo("Legs", "Legs", new[] { "Tentacles" }, Array.Empty<Prereq[]>()),
        Evo("LoopA", Any(("LoopB", 1))), Evo("LoopB", Any(("LoopA", 1))),
    }.ToDictionary(e => e.Id);

    static readonly Advisor A = new(Catalog);
    static Recipe Of(params string[] parts) => new("x", "x", "", parts.Select(p => new Part(p, null)).ToArray());
    static readonly Recipe Yeet = Of("Pistol") with { Helps = new Part[] { new("Arms", null), new("Tail", null) } };

    static RunState Run(params (string id, int level)[] owned) => new(owned.ToDictionary(x => x.id, x => x.level), new Dictionary<string, string>(), new HashSet<string>());
    static RunState Banned(params string[] ids) => Run() with { Banned = ids.ToHashSet() };
    static string Text(Recipe r, RunState s, Lang lang) => A.Path(r, s, r.Parts[^1]) is { Count: > 0 } p ? Advisor.Describe(p, x => x, lang) : "";

    [Fact]
    public void ShowsEveryStepAndShrinksAsTheRunAdvances()
    {
        Assert.Equal("Antes: Arms ou Tentacles 3, depois Pincer", Text(Yeet, Run(), Lang.Pt));
        Assert.Equal("First: Arms or Tentacles 3, then Pincer", Text(Yeet, Run(), Lang.En));
        Assert.Equal("Antes: Arms ou Tentacles 3, depois Pincer", Text(Yeet, Run(("Tentacles", 2)), Lang.Pt));
        Assert.Equal("Antes: Pincer", Text(Yeet, Run(("Arms", 1)), Lang.Pt));
        Assert.Equal("Antes: Pincer", Text(Yeet, Run(("Tentacles", 3)), Lang.Pt));
        Assert.Equal("", Text(Yeet, Run(("Arms", 1), ("Pincer", 1)), Lang.Pt));
        Assert.Equal("", Text(Yeet, Run(("Pistol", 1)), Lang.Pt));
    }

    [Fact]
    public void ListsOnlyOptionsThatCanStillAppear()
    {
        Assert.Equal("Antes: Arms ou Tentacles", Text(Of("Stoner"), Run(), Lang.Pt));
        Assert.Equal("Antes: Arms, Tentacles ou Thrower", Text(Of("Stoner"), Run(("Tail", 1)), Lang.Pt));
        Assert.Equal("Antes: Arms, depois Pincer", Text(Yeet, Run(("Legs", 1)), Lang.Pt));
        Assert.Equal("Antes: Arms, depois Pincer", Text(Yeet, Run() with { Locked = new HashSet<string> { "Tentacles" } }, Lang.Pt));
        Assert.Equal("Antes: Tail, depois Thrower", Text(Of("Stoner"), Banned("Arms", "Tentacles"), Lang.Pt));
    }

    [Fact]
    public void SaysNothingWhenAnotherPieceAlreadyOpensTheWay() => Assert.Equal("", Text(Of("Fin", "Dive"), Run(), Lang.Pt));

    [Theory]
    [InlineData("Arms", Verdict.Prerequisite)]
    [InlineData("Tentacles", Verdict.Prerequisite)]
    [InlineData("Pincer", Verdict.Prerequisite)]
    [InlineData("Pistol", Verdict.Needed)]
    [InlineData("Tail", Verdict.Helps)]
    [InlineData("Wings", Verdict.None)]
    public void BadgesFollowTheWholePath(string card, Verdict verdict) => Assert.Equal(verdict, A.ForEvolution(Yeet, Run(), card).Verdict);

    [Fact]
    public void AStepAlreadyTakenStopsBeingAPrerequisite()
    {
        Assert.Equal(Verdict.Helps, A.ForEvolution(Yeet, Run(("Arms", 1)), "Arms").Verdict);
        Assert.Equal(Verdict.None, A.ForEvolution(Yeet, Run(("Arms", 1)), "Tentacles").Verdict);
        Assert.Equal(Verdict.Prerequisite, A.ForEvolution(Yeet, Run(("Tentacles", 2)), "Tentacles").Verdict);
    }

    [Fact]
    public void LosingTheFirstStepLosesTheAchievement()
    {
        Assert.False(A.IsLost(Yeet, Banned("Arms")));
        Assert.True(A.IsLost(Yeet, Banned("Arms", "Tentacles")));
        Assert.Equal(new Advice(Verdict.Blocks, "Pistol"), A.ForEvolution(Yeet, Banned("Arms"), "Legs"));
    }

    [Fact]
    public void WhatIsOnThePathIsNotListedAsOptional()
    {
        Assert.Equal(new[] { "Tail" }, A.Suggestions(Yeet, Run()).Select(p => p.EvolutionId));
        var other = Of("Fin") with { Helps = new Part[] { new("Arms", null), new("Wings", null) } };
        Assert.DoesNotContain(new Part("Arms", null), Several.Suggestions(A, new[] { Yeet, other }, Run()));
    }

    [Fact]
    public void CircularRequirementsDoNotHang()
    {
        Assert.False(A.IsLost(Of("LoopA"), Run()));
        Assert.NotNull(A.Path(Of("LoopA"), Run(), new Part("LoopA", null)));
    }
}
