using CrabTracker.Core;
using Xunit;

public class StubbornTests
{
    static SetupAdvisor A(Lang lang) => new(new Dictionary<string, EvolutionInfo>(), id => id == "Stubborn" ? "Teimoso" : id, lang);
    static Recipe Rule(string? genetic) => new("x", "", "", Array.Empty<Part>()) { Setup = genetic == null ? null : new(Genetic: genetic) };
    static RunState Run(int misses, params string[]? genetics) =>
        new(new Dictionary<string, int>(), new Dictionary<string, string>(), new HashSet<string>()) { Genetics = genetics?.ToHashSet(), StubbornMisses = misses };

    [Fact]
    public void RunStaysValidWhileEveryStubbornChoiceIsTaken() => Assert.Null(A(Lang.Pt).WrongRun(Rule("Stubborn"), Run(0, "Stubborn", "Vegan")));

    [Fact]
    public void OneMissEndsIt()
    {
        Assert.Equal("Não dá mais nesta partida: 1 escolha sem o ícone de DNA", A(Lang.Pt).WrongRun(Rule("Stubborn"), Run(1, "Stubborn")));
        Assert.Equal("No longer possible this run: 3 choices without the DNA icon", A(Lang.En).WrongRun(Rule("Stubborn"), Run(3, "Stubborn")));
    }

    [Fact]
    public void RunWithoutTheGeneticIsWrong()
    {
        Assert.Equal("Não vale nesta partida: falta a genética Teimoso", A(Lang.Pt).WrongRun(Rule("Stubborn"), Run(0, "Vegan")));
        Assert.Equal("Doesn't count this run: missing genetic SpawnOfChaos", A(Lang.En).WrongRun(Rule("SpawnOfChaos"), Run(0)));
    }

    [Fact]
    public void SaysNothingWhenItDoesNotApply()
    {
        Assert.Null(A(Lang.Pt).WrongRun(Rule(null), Run(5, "Stubborn")));
        Assert.Null(A(Lang.Pt).WrongRun(Rule("SpawnOfChaos"), Run(5, "SpawnOfChaos", "Stubborn")));
        Assert.Null(A(Lang.Pt).WrongRun(Rule("Stubborn"), Run(0, null)));
    }

    [Theory]
    [InlineData(true, true, false, Verdict.Needed)]
    [InlineData(true, true, true, Verdict.Needed)]
    [InlineData(false, true, true, Verdict.Blocks)]
    [InlineData(false, true, false, Verdict.None)]
    [InlineData(false, false, true, Verdict.None)]
    public void MarksTheChoiceAndWarnsOnlyWhereAnotherTagWouldMislead(bool marked, bool offered, bool recommended, Verdict expected) =>
        Assert.Equal(expected, Stubborn.For(marked, offered, recommended));
}
