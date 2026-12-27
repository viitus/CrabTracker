using CrabTracker.Core;
using Xunit;

public class EnglishTests
{
    static readonly Dictionary<string, EvolutionInfo> Catalog = new[] { "Fin", "Dive", "Jaws" }
        .ToDictionary(n => n, n => new EvolutionInfo(n, n, Array.Empty<string>(), Array.Empty<IReadOnlyList<Prereq>>()));
    static readonly SetupAdvisor A = new(Catalog, id => id, Lang.En);
    static Recipe Rule(SetupRule? rule, params Part[] parts) => new("x", "", "", parts) { Setup = rule };
    static ChallengeInfo Challenge(params string[] banned) => new("C", "C", banned.ToHashSet());

    [Fact]
    public void Requirement()
    {
        Assert.Equal("Requires: Pressure 10 or higher and genetic Simple", A.Requirement(Rule(new(Pressure: 10, OrHigher: true, Genetic: "Simple"))));
        Assert.Equal("Requires: tier 3 Challenges", A.Requirement(Rule(new(ChallengeOnly: true, ChallengeTier: 3))));
        Assert.Equal("Requires: Challenge mode. Win", A.Requirement(Rule(new(ChallengeOnly: true, Note: "Vença", NoteEn: "Win"))));
        Assert.Equal("Counts in Pressure, Challenges and Endless. Doesn't count with genetic Simple", A.Requirement(Rule(new(AvoidGenetic: "Simple"))));
        Assert.Equal("Counts in Pressure, Challenges and Endless", A.Requirement(Rule(null)));
    }

    [Fact]
    public void Reasons()
    {
        var all = Rule(null, new("Fin", null), new("Dive", null), new("Jaws", null));
        Assert.Equal("bans Fin, Dive and Jaws", A.ForChallenge(all, Challenge("Fin", "Dive", "Jaws")).Reason);
        Assert.Equal("starts with Fin", A.ForChallenge(all, Challenge() with { StartsWith = "Fin" }).Reason);
        Assert.Equal("needs Pressure 10", A.ForPressure(Rule(new(Pressure: 10)), 5).Reason);
        Assert.Equal("needs Simple", A.ForGenetic(Rule(new(Genetic: "Simple")), "Standard").Reason);
    }

    [Fact]
    public void OldRecipeWithoutEnglishKeepsItsText() => Assert.EndsWith(". Vença", A.Requirement(Rule(new(Note: "Vença"))));

    [Fact]
    public void EveryShippedNoteAndTipHasEnglish()
    {
        var recipes = RecipeStore.Load(Path.Combine(AppContext.BaseDirectory, "recipes.json"), m => Assert.Fail(m));
        Assert.Contains(recipes, r => r.Tip != null);
        Assert.Contains(recipes, r => r.Setup?.Note != null);
        foreach (var r in recipes)
        {
            Assert.True(r.Tip == null == (r.TipEn == null), r.AchievementId);
            Assert.True(r.Setup?.Note == null == (r.Setup?.NoteEn == null), r.AchievementId);
        }
    }
}
