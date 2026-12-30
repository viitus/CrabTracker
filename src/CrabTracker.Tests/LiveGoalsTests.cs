using System.Text.Json;
using System.Text.RegularExpressions;
using CrabTracker.Core;
using Xunit;

/// <summary>Contadores ao vivo: a meta certa e o texto que aparece na caixa.</summary>
public class LiveGoalsTests
{
    static string Text(string id, double value, double? goal = null, Lang? lang = null) => LiveGoals.Of(id)!.Text(value, goal, lang ?? Lang.Pt);

    /// <summary>O pedido: 0/10 mesmo sem nenhuma Cascofera encantada.</summary>
    [Fact]
    public void ZeroIsShown() => Assert.Equal("0/10", Text("Feats_ILikeTurtles", 0));

    [Fact]
    public void NeverRoundsInFavourOfThePlayer()
    {
        Assert.Equal("159/160%", Text("Genetic_Grandiose", 159.9));
        Assert.Equal("160/160%", Text("Genetic_Grandiose", 159.99999));
        Assert.Equal("51%, máx. 50%", Text("Genetic_Minimalist", 50.2));
        Assert.Equal("50%, máx. 50%", Text("Genetic_Minimalist", 50.00001));
    }

    [Fact]
    public void Limits()
    {
        Assert.Equal("8s, máx. 15s", Text("Feats_InARush", 7.4));
        Assert.Equal("8s, max 15s", Text("Feats_InARush", 7.4, null, Lang.En));
        Assert.Equal("dano: 0", Text("Genetic_Dove", 0));
        Assert.Equal("damage: 35", Text("Genetic_Dove", 34.6, null, Lang.En));
        Assert.Equal("12, máx. 30", Text("Genetic_Underdog", 12));
    }

    /// <summary>Meta que muda na partida: metade da vida máxima de agora.</summary>
    [Fact]
    public void GoalFromTheGame() => Assert.Equal("30/75", Text("Feats_HalfPlated", 30, 75));

    /// <summary>A meta escrita na tabela precisa aparecer na descrição do próprio jogo.</summary>
    [Fact]
    public void GoalsMatchTheDescriptions()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "dados-do-jogo.json")));
        var game = doc.RootElement.GetProperty("achievements").EnumerateArray().ToDictionary(a => a.GetProperty("id").GetString()!, a => a.GetProperty("description").GetString()!);
        Assert.Empty(LiveGoals.All.Keys.Except(game.Keys));
        var spelledOut = new[] { "Feats_DarwinsMusicians", "Genetic_Dove", "Feats_CantTouchThis", "Feats_Zen" };
        foreach (var (id, g) in LiveGoals.All.Where(x => x.Value.Goal != null && !spelledOut.Contains(x.Key)))
            Assert.True(Regex.IsMatch(game[id].Replace(".", ""), $@"(?<!\d){g.Goal}(?!\d)"), $"{id}: {g.Goal} não está em \"{game[id]}\"");
    }

    /// <summary>O recorde da Steam (48862, num caso real) não pode parecer o dano da partida em curso.</summary>
    [Fact]
    public void BruteCountsThisRun()
    {
        Assert.Equal(Meter.DamageDealt, LiveGoals.Of("Feats_Brutest")!.Meter);
        Assert.Equal("0/50000", Text("Feats_Brutest", 0));
    }

    [Fact]
    public void OnlySaveNumbersOutsideARun()
    {
        Assert.True(LiveGoals.Of("Feats_ILikeTurtles")!.OnlyInRun);
        Assert.True(LiveGoals.Of("Feats_Zen")!.OnlyInRun);
        Assert.False(LiveGoals.Of("Feats_Challenger_3")!.OnlyInRun);
        Assert.False(LiveGoals.Of("Feats_FullCast")!.OnlyInRun);
    }

    static Ally[] Group(params int[] kinds) => kinds.Select(k => new Ally(k, true)).ToArray();

    [Fact]
    public void AlliesAreCountedBySpecies()
    {
        Assert.Equal(3, Party.Turtoids(Group(30, 31, 32, 29, 33, 40)));
        Assert.Equal(0, Party.Musicians(Group()));
        Assert.Equal(2, Party.Musicians(Group(110, 111, 72)));
        Assert.Equal(4, Party.Musicians(Group(110, 70, 51, 42)));
        // O filhote de Carampivara não conta.
        Assert.Equal(0, Party.Musicians(Group(116)));
    }

    [Fact]
    public void OneAllyThatIsNotPreyKeepsTheGoalOutOfReach()
    {
        var calm = new Ally(20, false);
        Assert.Equal((0, 5), Party.Prey(Group()));
        Assert.Equal((3, 5), Party.Prey(new[] { calm, calm, new Ally(41, true) }));
        Assert.Equal((5, 6), Party.Prey(new[] { calm, calm, calm, calm, new Ally(70, true), new Ally(80, true) }));
        Assert.Equal((6, 6), Party.Prey(Enumerable.Repeat(calm, 6).ToArray()));
    }
}
