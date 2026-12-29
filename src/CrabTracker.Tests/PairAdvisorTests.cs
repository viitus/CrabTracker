using System.Text.Json;
using System.Text.RegularExpressions;
using CrabTracker.Core;
using Xunit;

/// <summary>Quais conquistas cabem na mesma partida, com as receitas e as evoluções reais do jogo.</summary>
public class PairAdvisorTests
{
    static readonly JsonElement Game = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "dados-do-jogo.json"))).RootElement;
    static readonly Dictionary<string, Recipe> Recipes = RecipeStore.Load(Path.Combine(AppContext.BaseDirectory, "recipes.json"), m => Assert.Fail(m)).ToDictionary(r => r.AchievementId);
    static readonly Dictionary<string, EvolutionInfo> Catalog = Game.GetProperty("evolutions").EnumerateArray().Select(e => new EvolutionInfo(
        e.GetProperty("id").GetString()!, e.GetProperty("name").GetString()!, e.GetProperty("bans").EnumerateArray().Select(b => b.GetString()!).ToList(),
        (e.GetProperty("constraints").GetString() ?? "").Split(" E ")
            .Select(g => (IReadOnlyList<Prereq>)Regex.Matches(g, @"(\w+) GreaterThanOrEquals (\d+)").Select(m => new Prereq(m.Groups[1].Value, int.Parse(m.Groups[2].Value))).ToList())
            .Where(g => g.Count > 0).ToList())).ToDictionary(e => e.Id);
    static readonly PairAdvisor Pt = new(Catalog, Lang.Pt), En = new(Catalog, Lang.En);

    static Recipe R(string id, Modes modes = Modes.Pressure) => (Recipes.TryGetValue(id, out var r) ? r : new(id, "", "", Array.Empty<Part>())) with { Modes = modes };

    [Theory]
    [InlineData("Feats_Shaaark", "Feats_GetTurtled", "Barbatana Dorsal bane Espinhas")]
    [InlineData("Feats_Shaaark", "Genetic_Spiky", "Barbatana Dorsal bane Espinhas")]
    [InlineData("Feats_Disguised", "Feats_GetTurtled", "Barbatana Dorsal bane Espinhas")]
    [InlineData("Feats_Shaaark", "Feats_JustParry", "Golpe Carapaça precisa de Carapaça ou Concha, que Barbatana Dorsal bane")]
    [InlineData("Feats_Zen", "Feats_Brutest", "uma pede causar dano e a outra proíbe")]
    [InlineData("Feats_CantTouchThis", "Evolution_Resistant", "uma pede receber dano e a outra proíbe")]
    public void Conflicts(string a, string b, string reason)
    {
        Assert.Equal(new ClashAdvice(Clash.Conflict, reason), Pt.Between(R(a), R(b)));
        Assert.Equal(Clash.Conflict, Pt.Between(R(b), R(a)).Level);
    }

    /// <summary>O jogo compara com a maior pressão já vencida, e dois avanços cabem na mesma partida.</summary>
    [Theory]
    [InlineData("Genetic_SelectivePressure_5", "Genetic_SelectivePressure_10")]
    [InlineData("Feats_GetTurtled", "Feats_JustParry")]
    [InlineData("Feats_Wahoo", "Feats_JustParry")]
    [InlineData("Feats_Shaaark", "Feats_Brutest")]
    [InlineData("Feats_Zen", "Feats_CantTouchThis")]
    [InlineData("Feats_Zen", "Feats_Zen")]
    public void FitTogether(string a, string b) => Assert.Equal(new ClashAdvice(Clash.None, ""), Pt.Between(R(a), R(b)));

    [Theory]
    [InlineData(Modes.Pressure, Modes.Challenges, Clash.Conflict)]
    [InlineData(Modes.Endless, Modes.Challenges, Clash.Conflict)]
    [InlineData(Modes.Pressure, Modes.Endless, Clash.None)]
    [InlineData(Modes.Pressure | Modes.Challenges, Modes.Challenges, Clash.None)]
    [InlineData(Modes.All, Modes.Challenges, Clash.None)]
    public void RunModes(Modes a, Modes b, Clash level) => Assert.Equal(level, Pt.Between(R("a", a), R("b", b)).Level);

    [Fact]
    public void Warnings()
    {
        void Is(string text, Recipe a, Recipe b) => Assert.Equal(new ClashAdvice(Clash.Warning, text), Pt.Between(a, b));
        Is("uma pede causar dano e a outra proíbe. Só dá vencendo antes e seguindo no Infinito", R("Feats_Zen"), R("Playstyle_MountainMan", Modes.Pressure | Modes.Endless));
        Is("exigem genéticas diferentes: só com Emenda", R("Genetic_EnvoyOfChaos"), R("Feats_Hardheaded"));
        Is("as peças também precisam ser Lendárias ou Ramificadas", R("Feats_Shaaark"), R("Feats_ThePauseMenu"));
        Is("Barbatana Dorsal ajuda uma e atrapalha a outra", R("Feats_Shaaark"), R("Evolution_Carcinised"));
        Assert.Equal(Clash.Warning, Pt.Between(R("Genetic_Minimalist"), R("Genetic_Grandiose")).Level);
        Assert.Equal("Barbatana Dorsal helps one and hurts the other", En.Between(R("Feats_Shaaark"), R("Evolution_Carcinised")).Reason);
    }

    [Fact]
    public void DifferentSpecializationsOfTheSameEvolutionConflict()
    {
        static Recipe S(string id, string? spec) => new(id, "", "", new[] { new Part("Attack_Jaws", spec) });
        Assert.Equal(new ClashAdvice(Clash.Conflict, "pedem especializações diferentes de Mandíbula"), Pt.Between(S("a", "x"), S("b", "y")));
        Assert.Equal(Clash.None, Pt.Between(S("a", "x"), S("b", null)).Level);
    }

    /// <summary>Banimento que só aparece no pré-requisito obrigatório de uma peça.</summary>
    [Fact]
    public void RequiredPrerequisiteCounts()
    {
        static Recipe P(string id, string evo) => new(id, "", "", new[] { new Part(evo, null) });
        Assert.Equal("Pinça bane Garras", Pt.Between(P("a", "Attack_PistolPincer"), P("b", "Attack_Claws")).Reason);
    }

    [Fact]
    public void ListedIdsExistInTheGame()
    {
        var known = Game.GetProperty("achievements").EnumerateArray().Select(a => a.GetProperty("id").GetString()).ToHashSet();
        Assert.All(PairAdvisor.ListedIds, id => Assert.Contains(id, known));
    }

    /// <summary>A lista compara de duas em duas: três que cabem em pares também têm de caber juntas.</summary>
    [Fact]
    public void ThreeThatFitInPairsFitTogether()
    {
        var all = Recipes.Values.Where(r => r.Parts.Count > 0).ToList();
        bool Ok(Recipe a, Recipe b) => Pt.Between(a, b).Level != Clash.Conflict;
        foreach (var a in all) foreach (var b in all) foreach (var c in all)
            if (Ok(a, b) && Ok(a, c) && Ok(b, c))
                Assert.True(Ok(a with { AchievementId = "juntas", Parts = a.Parts.Concat(b.Parts).ToList() }, c), $"{a.AchievementId} {b.AchievementId} {c.AchievementId}");
    }
}
