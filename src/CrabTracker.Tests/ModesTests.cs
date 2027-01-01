using System.Text.Json;
using CrabTracker.Core;
using Xunit;

/// <summary>Cada conquista só pode ser desbloqueada em certos modos ("Desbloqueável em", no códice).</summary>
public class ModesTests
{
    const string Fin = "Fin";
    static readonly Dictionary<string, EvolutionInfo> Catalog =
        new() { [Fin] = new(Fin, "Barbatana Dorsal", Array.Empty<string>(), Array.Empty<IReadOnlyList<Prereq>>()) };
    static readonly SetupAdvisor Pt = new(Catalog, id => id, Lang.Pt), En = new(Catalog, id => id, Lang.En);
    static Recipe In(Modes modes, SetupRule? rule = null) => new("x", "", "", new Part[] { new(Fin, null) }) { Modes = modes, Setup = rule };
    static readonly ChallengeInfo Waterworld = new("Waterworld", "Mundo Aquático", new HashSet<string>(), Fin);

    /// <summary>O caso real: tubarão completo no Mundo Aquático, e a conquista não veio.</summary>
    [Fact]
    public void ChallengeIsImpossibleForPressureOnlyAchievementsEvenWhenItStartsWithAPart()
    {
        Assert.Equal(new FitAdvice(Fit.Impossible, "não vale em Desafios"), Pt.ForChallenge(In(Modes.Pressure), Waterworld));
        Assert.Equal("doesn't count in Challenges", En.ForChallenge(In(Modes.Pressure), Waterworld).Reason);
        Assert.Equal(Fit.Helps, Pt.ForChallenge(In(Modes.Pressure | Modes.Challenges), Waterworld).Fit);
        Assert.Equal(Fit.Impossible, Pt.ForChallenge(In(Modes.Endless), Waterworld).Fit);
    }

    [Theory]
    [InlineData(Modes.Pressure, 5, Fit.None)]
    [InlineData(Modes.Pressure, 0, Fit.Impossible)] // 0 é o modo Exploração
    [InlineData(Modes.Pressure | Modes.Exploration, 0, Fit.None)]
    [InlineData(Modes.Challenges, 5, Fit.Impossible)]
    [InlineData(Modes.Endless, 9, Fit.Impossible)] // o Infinito só aparece ao vencer na Pressão 10 ou maior
    [InlineData(Modes.Endless, 10, Fit.None)]
    public void Pressure(Modes modes, int chosen, Fit fit) => Assert.Equal(fit, Pt.ForPressure(In(modes), chosen).Fit);

    [Theory]
    [InlineData(Modes.Pressure, "Só vale em Partidas de Pressão", "Only counts in Pressure runs")]
    [InlineData(Modes.Pressure | Modes.Endless, "Só vale em Partidas de Pressão e no Infinito", "Only counts in Pressure runs and Endless")]
    [InlineData(Modes.Pressure | Modes.Challenges, "Só vale em Partidas de Pressão e em Desafios", "Only counts in Pressure runs and Challenges")]
    [InlineData(Modes.Endless, "Só vale no Infinito (Pressão 10 ou maior)", "Only counts in Endless (Pressure 10 or higher)")]
    [InlineData(Modes.Pressure | Modes.Challenges | Modes.Endless, "Vale em Pressão, em Desafios e no Infinito", "Counts in Pressure, Challenges and Endless")]
    [InlineData(Modes.All, "Vale em Pressão, em Desafios e no Infinito", "Counts in Pressure, Challenges and Endless")]
    public void Text(Modes modes, string pt, string en)
    {
        Assert.Equal(pt, Pt.Requirement(In(modes)));
        Assert.Equal(en, En.Requirement(In(modes)));
    }

    [Fact]
    public void RuleThatAlreadyNamesTheModeIsNotRepeated()
    {
        Assert.Equal("Requer: Pressão 10", Pt.Requirement(In(Modes.Pressure, new(Pressure: 10))));
        Assert.Equal("Requer: modo Desafio", Pt.Requirement(In(Modes.Challenges, new(ChallengeOnly: true))));
        Assert.Equal("Só vale em Partidas de Pressão. Não vale com a genética Simple", Pt.Requirement(In(Modes.Pressure, new(AvoidGenetic: "Simple"))));
    }

    [Fact]
    public void WarnsDuringTheRun()
    {
        Assert.Equal("Não vale em Desafios", Pt.WrongMode(In(Modes.Pressure), Modes.Challenges));
        Assert.Equal("Doesn't count in Endless", En.WrongMode(In(Modes.Pressure), Modes.Endless));
        Assert.Null(Pt.WrongMode(In(Modes.Pressure), Modes.Pressure));
        // Partida de Pressão ainda pode virar Infinito, mas só a partir da 10.
        Assert.Null(Pt.WrongMode(In(Modes.Endless), Modes.Pressure, 10));
        Assert.Equal("Só vale no Infinito (Pressão 10 ou maior)", Pt.WrongMode(In(Modes.Endless), Modes.Pressure, 9));
    }

    static RunState Run(params string[] genetics) => new(new Dictionary<string, int>(), new Dictionary<string, string>(), new HashSet<string>()) { Genetics = genetics.ToHashSet() };

    [Theory]
    [InlineData(Modes.Pressure, Modes.Endless, 10, "Não vale no Infinito")]
    [InlineData(Modes.Pressure, Modes.Challenges, 0, "Não vale em Desafios")]
    [InlineData(Modes.Pressure, Modes.Exploration, 0, "Não vale no modo Exploração")]
    [InlineData(Modes.Challenges, Modes.Pressure, 5, "Não vale em Partidas de Pressão")]
    [InlineData(Modes.Endless, Modes.Endless, 10, null)]
    [InlineData(Modes.Pressure | Modes.Challenges, Modes.Challenges, 0, null)]
    public void TellsWhyTheCurrentRunDoesNotCount(Modes worksIn, Modes playing, int pressure, string? why) =>
        Assert.Equal(why, Pt.WrongNow(In(worksIn), playing, pressure, Run()));

    [Fact]
    public void RunOfTheRightModeStillNeedsThePressureAndTheGenetic()
    {
        var hard = In(Modes.Pressure, new(Pressure: 20));
        Assert.Equal("Não vale nesta partida: precisa de Pressão 20", Pt.WrongNow(hard, Modes.Pressure, 19, Run()));
        Assert.Equal("Doesn't count this run: needs Pressure 20", En.WrongNow(hard, Modes.Pressure, 1, Run()));
        Assert.Null(Pt.WrongNow(hard, Modes.Pressure, 20, Run()));
        var hoarder = In(Modes.Pressure, new(AvoidGenetic: "Simple"));
        Assert.Equal("Não vale nesta partida: a genética Simple está em uso", Pt.WrongNow(hoarder, Modes.Pressure, 1, Run("Simple")));
        Assert.Equal("Doesn't count this run: genetic Simple is in use", En.WrongNow(hoarder, Modes.Pressure, 1, Run("Simple")));
        Assert.Null(Pt.WrongNow(hoarder, Modes.Pressure, 1, Run("Vegan")));
        Assert.Equal("Não vale nesta partida: falta a genética Stubborn", Pt.WrongNow(In(Modes.Pressure, new(Genetic: "Stubborn")), Modes.Pressure, 1, Run()));
    }

    /// <summary>As regras escritas nas receitas têm de combinar com os modos que o jogo declara.</summary>
    [Fact]
    public void ShippedRecipesAgreeWithTheModesOfTheGame()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "dados-do-jogo.json")));
        var modes = doc.RootElement.GetProperty("achievements").EnumerateArray()
            .ToDictionary(a => a.GetProperty("id").GetString()!, a => (Modes)a.GetProperty("modes").GetInt32());
        Assert.Equal(124, modes.Count);
        Assert.Equal(Modes.Pressure, modes["Feats_Shaaark"]);
        foreach (var r in RecipeStore.Load(Path.Combine(AppContext.BaseDirectory, "recipes.json"), m => Assert.Fail(m)))
        {
            if (r.Setup?.Pressure != null) Assert.True(modes[r.AchievementId] == Modes.Pressure, r.AchievementId);
            if (r.Setup?.ChallengeOnly == true) Assert.True(modes[r.AchievementId] == Modes.Challenges, r.AchievementId);
            if (modes[r.AchievementId] == Modes.Challenges) Assert.True(r.Setup?.ChallengeOnly, r.AchievementId);
        }
    }
}
