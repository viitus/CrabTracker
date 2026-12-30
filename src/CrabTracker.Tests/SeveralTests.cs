using CrabTracker.Core;
using Xunit;

public class SeveralTests
{
    [Fact]
    public void WorstAdviceWins()
    {
        Assert.Null(Several.Worst(new[] { Verdict.None, Verdict.None }));
        Assert.Equal((1, 0), Several.Worst(new[] { Verdict.Needed, Verdict.Blocks, Verdict.Helps }));
        Assert.Equal((0, 0), Several.Worst(new[] { Verdict.Needed, Verdict.Hurts }));
        Assert.Equal((1, 0), Several.Worst(new[] { Verdict.Helps, Verdict.Hurts }));
        Assert.Equal((0, 1), Several.Worst(new[] { Verdict.Helps, Verdict.None, Verdict.Helps }));
        Assert.Equal((1, 0), Several.Worst(new[] { Fit.Required, Fit.Impossible }));
    }

    [Fact]
    public void BadgeNamesFromLongestToShortest()
    {
        Assert.Equal(new[] { "A, B, C", "A, B +1", "A +2" }, Several.Names(new[] { "A", "B", "C" }));
        Assert.Equal(new[] { "A" }, Several.Names(new[] { "A" }));
    }

    static EvolutionInfo Evo(string id, params string[] bans) => new(id, id, bans, Array.Empty<IReadOnlyList<Prereq>>());
    static readonly RunState Empty = new(new Dictionary<string, int>(), new Dictionary<string, string>(), new HashSet<string>());

    [Fact]
    public void SuggestionsNeverHurtTheOthers()
    {
        var advisor = new Advisor(new[] { Evo("A"), Evo("B", "Peca"), Evo("C"), Evo("D"), Evo("Peca") }.ToDictionary(e => e.Id));
        static Part P(string id) => new(id, null);
        var one = new Recipe("1", "", "", Array.Empty<Part>()) { Helps = new[] { P("A"), P("B"), P("Peca"), P("C"), P("D") } };
        var two = new Recipe("2", "", "", new[] { P("Peca") }) { Helps = new[] { P("D") }, Hurts = new[] { P("A") } };
        // A atrapalha a segunda, B bane a peça dela e a peça já é objetivo; D ajuda as duas.
        Assert.Equal(new[] { P("D"), P("C") }, Several.Suggestions(advisor, new[] { one, two }, Empty));
        Assert.Equal(advisor.Suggestions(one, Empty), Several.Suggestions(advisor, new[] { one }, Empty));
    }
}
