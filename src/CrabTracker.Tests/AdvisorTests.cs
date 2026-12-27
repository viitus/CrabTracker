using CrabTracker.Core;
using Xunit;

public class AdvisorTests
{
    const string Fin = "Passive_DorsalFin", Dive = "Dash_Dive", Jaws = "Attack_Jaws", Tail = "Passive_Tail";
    const string Beak = "Attack_Beak", Shell = "Passive_Shell", Fur = "Passive_Fur", Wings = "Passive_Wings";

    static readonly Recipe Shark = new("Feats_Shaaark", "Shaaark!", "",
        new Part[] { new(Fin, null), new(Dive, null), new(Jaws, "Stalker"), new(Tail, "CaudalFin") });

    static EvolutionInfo Evo(string id, string[]? bans = null, params Prereq[] anyOf) => new(id, id, bans ?? Array.Empty<string>(), anyOf.Length == 0 ? Array.Empty<Prereq[]>() : new[] { anyOf });

    static readonly Dictionary<string, EvolutionInfo> Catalog = new[]
    {
        Evo(Fin, new[] { Shell }), Evo(Dive, null, new Prereq(Fin, 1), new Prereq(Wings, 1)),
        Evo(Jaws), Evo(Beak, new[] { Jaws }), // banimento declarado só no Beak
        Evo(Tail), Evo(Shell, new[] { Fin }), Evo(Fur), Evo(Wings),
    }.ToDictionary(e => e.Id);

    readonly Advisor _a = new(Catalog);

    static RunState State(string[]? owned = null, (string evo, string spec)[]? specs = null, string[]? locked = null) => new(
        (owned ?? Array.Empty<string>()).ToDictionary(x => x, _ => 1),
        (specs ?? Array.Empty<(string, string)>()).ToDictionary(x => x.Item1, x => x.Item2),
        (locked ?? Array.Empty<string>()).ToHashSet());

    [Theory]
    [InlineData(Jaws, Verdict.Needed, Jaws)]
    [InlineData(Beak, Verdict.Blocks, Jaws)]
    [InlineData(Shell, Verdict.Blocks, Fin)]
    [InlineData(Fur, Verdict.None, null)]
    [InlineData(Wings, Verdict.Prerequisite, Dive)]
    [InlineData("Desconhecida", Verdict.None, null)]
    public void EmptyRun(string card, Verdict verdict, string? affected) =>
        Assert.Equal(new Advice(verdict, affected), _a.ForEvolution(Shark, State(), card));

    [Fact]
    public void PrerequisiteAlreadySatisfied() =>
        Assert.Equal(Verdict.None, _a.ForEvolution(Shark, State(new[] { Fin }), Wings).Verdict);

    [Fact]
    public void FinishedPartNeedsNoBadge()
    {
        var s = State(new[] { Jaws }, new[] { (Jaws, "Stalker") });
        Assert.Equal(Verdict.None, _a.ForEvolution(Shark, s, Beak).Verdict);
        Assert.Equal(Verdict.None, _a.ForEvolution(Shark, s, Jaws).Verdict);
        Assert.Equal(PartStatus.Done, _a.StatusOf(Shark, s, Shark.Parts[2]));
    }

    [Fact]
    public void Specializations()
    {
        var s = State(new[] { Jaws });
        Assert.Equal(PartStatus.Missing, _a.StatusOf(Shark, s, Shark.Parts[2]));
        Assert.Equal(new Advice(Verdict.Needed, Jaws), _a.ForSpecialization(Shark, s, Jaws, "Stalker"));
        Assert.Equal(new Advice(Verdict.Blocks, Jaws), _a.ForSpecialization(Shark, s, Jaws, "Outra"));
        Assert.Equal(Verdict.None, _a.ForSpecialization(Shark, State(new[] { Fur }), Fur, "Qualquer").Verdict);
    }

    [Fact]
    public void WrongSpecializationLosesRun() =>
        Assert.True(_a.IsLost(Shark, State(new[] { Jaws }, new[] { (Jaws, "Outra") })));

    [Fact]
    public void BannedPartIsLostAndNotReportedAgain()
    {
        var s = State(new[] { Beak });
        Assert.Equal(PartStatus.Lost, _a.StatusOf(Shark, s, Shark.Parts[2]));
        Assert.True(_a.IsLost(Shark, s));
    }

    [Fact]
    public void LockedIsNotLost()
    {
        var s = State(locked: new[] { Fin });
        Assert.Equal(PartStatus.Locked, _a.StatusOf(Shark, s, Shark.Parts[0]));
        Assert.False(_a.IsLost(Shark, s));
    }

    [Fact]
    public void PartThatBansAnotherPartBlocks()
    {
        var r = new Recipe("x", "x", "", new Part[] { new(Beak, null), new(Jaws, null) });
        Assert.Equal(new Advice(Verdict.Blocks, Jaws), _a.ForEvolution(r, State(), Beak));
    }

    [Fact]
    public void BanningEveryPrerequisiteLosesThePart()
    {
        var c = new[] { Evo("P", null, new Prereq("Q", 1)), Evo("Q"), Evo("Z", new[] { "Q" }) }.ToDictionary(e => e.Id);
        var r = new Recipe("x", "x", "", new Part[] { new("P", null) });
        Assert.Equal(new Advice(Verdict.Blocks, "P"), new Advisor(c).ForEvolution(r, State(), "Z"));
    }

    [Fact]
    public void UpgradeTowardsPrerequisiteLevel()
    {
        var c = new[] { Evo("Synapse", null, new Prereq("Cortex", 3)), Evo("Cortex") }.ToDictionary(e => e.Id);
        var r = new Recipe("x", "x", "", new Part[] { new("Synapse", null) });
        Assert.Equal(Verdict.Prerequisite, new Advisor(c).ForEvolution(r, State(new[] { "Cortex" }), "Cortex").Verdict);
    }

    [Fact]
    public void EveryPrerequisiteGroupIsRequired()
    {
        var omni = new EvolutionInfo("Omni", "Omni", Array.Empty<string>(),
            new[] { new[] { new Prereq("Herb", 1) }, new[] { new Prereq("Carn", 1) } });
        var c = new[] { omni, Evo("Herb"), Evo("Carn"), Evo("Vegan", new[] { "Carn" }) }.ToDictionary(e => e.Id);
        var a = new Advisor(c);
        var r = new Recipe("x", "x", "", new Part[] { new("Omni", null) });
        var s = State(new[] { "Herb" });
        Assert.Equal(new Advice(Verdict.Prerequisite, "Omni"), a.ForEvolution(r, s, "Carn"));
        Assert.Equal(Verdict.None, a.ForEvolution(r, s, "Herb").Verdict);
        Assert.Equal(new Advice(Verdict.Blocks, "Omni"), a.ForEvolution(r, s, "Vegan"));
    }

    [Fact]
    public void UpgradeIsNeededUntilSpecializationIsChosen() =>
        Assert.Equal(new Advice(Verdict.Needed, Jaws), _a.ForEvolution(Shark, State(new[] { Jaws }), Jaws));

    [Fact]
    public void BlockersListsOnlyWhatStillHurts()
    {
        Assert.Equal(new[] { Beak, Shell }, _a.Blockers(Shark, State()).OrderBy(x => x));
        Assert.Equal(new[] { Beak }, _a.Blockers(Shark, State(new[] { Fin })));
    }
}
