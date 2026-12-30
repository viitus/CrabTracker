using CrabTracker.Core;
using Il2Cpp;
using Il2CppEIC.Analytics;
using Il2CppInterop.Runtime;
using Il2CppUnlockables.Achievements;
using Il2CppUnlockables.Challenges;
using Il2CppUnlockables.Genetics;
using Il2CppWorld;
using Il2CppWorld.Characters;
using Il2CppWorld.Characters.Enemies;
using Il2CppWorld.Evolutions;
using Il2CppWorld.Evolutions.Abilities.Attacks.Ultimates;
using Il2CppWorld.Mushrooms;
using Il2CppWorld.Stats;
using Il2CppWorld.TimeManagement;
using UnityEngine;

namespace CrabTracker.Mod;

/// <summary>Os números ao vivo de LiveGoals, lidos dos mesmos campos que o jogo compara.</summary>
partial class GameReader
{
    /// <summary>Um número que não pôde ser lido só deixa de aparecer; o motivo vai uma vez para o registro.</summary>
    public Action<string>? LiveFailed;
    readonly HashSet<Meter> _failed = new();

    /// <summary>Texto do contador ao vivo; nulo quando a conquista não tem um ou ele não vale agora.</summary>
    public string? ReadLive(string achievementId, Lang lang)
    {
        if (LiveGoals.Of(achievementId) is not { } goal || goal.OnlyInRun && PlayerCharacter.Instance == null) return null;
        try { return Measure(goal.Meter, achievementId) is { } m ? goal.Text(m.Value, m.Goal, lang) : null; }
        catch (Exception e)
        {
            if (_failed.Add(goal.Meter)) LiveFailed?.Invoke($"Contador {goal.Meter}: {e}");
            return null;
        }
    }

    static (double Value, double? Goal)? Measure(Meter meter, string achievementId)
    {
        switch (meter)
        {
            case Meter.Turtoids: return (Party.Turtoids(Allies()), null);
            case Meter.Musicians: return (Party.Musicians(Allies()), null);
            case Meter.PreyParty: return Party.Prey(Allies());
            case Meter.Allies:
                return PlayerCharacter.Instance.PlayerCharmController is { } charm ? (charm.CurrentNumCharmedAllies - charm.NumSecretCharmedAllies, null) : null;
            case Meter.Blinded: return EnemyDirector.Instance is { } d && d != null ? (d._blindedEnemies.Count, null) : null;
            case Meter.Mushrooms: return MushroomManager.Instance is { } mm && mm != null ? (mm._consumedMushroomVariants.Count, null) : null;
            case Meter.Moults:
                return PlayerCharacter.Instance.PlayerEvolutionHandler.TryGetEvolutionAbility(EEvolutionAbilityId.Attack_Moulting, out var ability)
                    && ability?.TryCast<Moulting_EvoAbility>()?._reusableResumeRunData is { } moult ? (moult.NumTimesMoultingUsed, null) : (0, null);
            case Meter.Carcinisation: return WorldStats.__currentRunWorldStats is { } w1 ? (w1.CarcinisationLevel, null) : null;
            case Meter.Mutagen: return WorldStats.__currentRunWorldStats is { } w2 ? (w2.CurrentNumMutagenPoints, null) : null;
            case Meter.Size: return PlayerStats.Instance is { } s1 ? (s1.Size.Value * 100.0, null) : null;
            case Meter.Dodge: return PlayerStats.Instance is { } s2 ? (s2.DodgeChance.Value * 100.0, null) : null;
            case Meter.Speed: return PlayerStats.Instance is { } s3 ? (s3.MovementSpeed.Value, null) : null;
            // O jogo arredonda os dois lados para cima antes de comparar.
            case Meter.Plating: return PlayerStats.Instance is { } s4 ? (Math.Ceiling(s4.MaxPlating.Value), Math.Ceiling(s4.MaxHp.Value * 0.5f)) : null;
            case Meter.BossTime: return BossTime(false);
            case Meter.FinalBossTime: return BossTime(true);
            case Meter.Level: return (PlayerCharacter.Instance.EvolutionLevel, null);
            case Meter.Extinctions: return TimeManager.Instance is { } t && t != null ? (Math.Max(0, t.ExtinctionLevel - 1), null) : null;
            case Meter.SelfDamage or Meter.DamageDealt or Meter.DamageTaken or Meter.AnyDamage: return Damage(meter);
            default: return Saved(meter, achievementId);
        }
    }

    static List<Ally> Allies()
    {
        var list = new List<Ally>();
        var all = PlayerCharacter.Instance.PlayerCharmController?._currentCharmedAllies;
        for (var i = 0; all != null && i < all.Count; i++)
            if (all[i] is { } a && a != null) list.Add(new((int)a._enemyArchetype, a.CanAttack));
        return list;
    }

    /// <summary>Só existe com o chefe vivo.</summary>
    static (double, double?)? BossTime(bool final) =>
        EnemyDirector.Instance is { } d && d != null && d.HasCurrentActiveBosses && (!final || d.IsInFinalBossFight) ? (Math.Max(0, Time.time - d.BossSpawnedTime), null) : null;

    static (double, double?)? Damage(Meter meter)
    {
        var run = TrackRunData.Instance;
        if (run == null) return null;
        var dealt = run.GetTotalDamageDealtByPlayer();
        if (meter == Meter.DamageDealt) return (dealt, null);
        // Como na tela de resultado: o maior dano a si mesmo contra o do terreno, o do cataclismo e o do pior inimigo.
        run.TryGetBiggestSelfDamage(out _, out var self);
        run.IdentifyEnemyTypeWhichDamagedPlayerTheMost(out _, out _, out var enemy);
        var others = new[] { run.TerrainDamageSand, run.TerrainDamageSnow, run.CataclysmDamage, enemy };
        if (meter == Meter.SelfDamage) return (self, Math.Max(1, Math.Ceiling(others.Max())));
        var taken = self + others.Sum();
        return (meter == Meter.AnyDamage ? dealt + taken : taken, null);
    }

    /// <summary>Números do salvamento: valem também no menu.</summary>
    static (double, double?)? Saved(Meter meter, string achievementId)
    {
        if (meter is Meter.Genetics or Meter.MasteredGenetics)
        {
            var g = GeneticsRuntimeManager.Instance;
            if (g == null || g.UnlockRequirementsData == null) return null;
            var all = GeneticIds.Where(x => !g.IsHiddenInCurrentBuild(x)).ToList();
            return (all.Count(x => meter == Meter.Genetics ? g.IsUnlocked(x) : BeatenAt20(g, x)), all.Count);
        }
        var c = ChallengeRuntimeManager.Instance;
        if (c == null || c.UnlockRequirementsData == null || c.ChallengeTreeStructure is not { } tree) return null;
        var wanted = new List<EChallenge>();
        for (var i = 0; i < tree._tiers.Count; i++)
            if (meter != Meter.TierChallenges || tree._tiers[i].TierLinkedAchievement.ToString() == achievementId) wanted.AddRange(tree._tiers[i].Challenges);
        wanted.RemoveAll(x => c.IsHiddenInCurrentBuild(x));
        return wanted.Count == 0 ? null : (wanted.Count(x => meter == Meter.FinalisedChallenges ? c.IsFinalised(x) : c.IsCompleted(x)), wanted.Count);
    }

    /// <summary>
    /// O jogo entrega este valor empacotado: sem vitória vem um ponteiro nulo (que vira exceção) e, com vitória, só o número,
    /// sem o campo de "tem valor". Por isso HasValue e Value não servem aqui.
    /// </summary>
    static bool BeatenAt20(GeneticsRuntimeManager g, EGenetic id) => HighestBeaten(g, id) >= 20;
    static unsafe int HighestBeaten(GeneticsRuntimeManager g, EGenetic id)
    {
        try { return *(int*)IL2CPP.il2cpp_object_unbox(g.GetHighestDifficultyBeatenWithGenetic(id).Pointer); }
        catch (NullReferenceException) { return 0; }
    }

    static readonly EGenetic[] GeneticIds = Enum.GetValues<EGenetic>().Where(g => g.ToString() is not ("None" or "Invalid")).Distinct().ToArray();
}
