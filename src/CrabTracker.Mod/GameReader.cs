using CrabTracker.Core;
using Il2Cpp;
using Il2CppUnlockables.Achievements;
using Il2CppUnlockables.Challenges;
using Il2CppUnlockables.Difficulties;
using Il2CppUnlockables.Genetics;
using Il2CppUnlockables.Rewards;
using Il2CppWorld;
using Il2CppWorld.Characters;
using Il2CppWorld.Evolutions;
using Il2CppWorld.Evolutions.Constraints;
using Il2CppWorld.Evolutions.Specializations;
using Il2CppWorld.Evolutions.UI;
using Il2CppHelpers;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace CrabTracker.Mod;

record AchievementInfo(string Id, string Title, string Description, bool Unlocked, int Progress, int Needed, Modes Modes, bool OnSteam);
/// <summary>EvolutionId vazio: opção de um ponto de interesse. Stubborn: tem o ícone de DNA da genética Teimoso.</summary>
record CardView(string EvolutionId, string? SpecializationId, Rect Screen, int? Rarity = null, bool Stubborn = false);

/// <summary>Full: outra tela do jogo ocupa o lugar da caixa.</summary>
enum RunScreen { Full, Playing, Evolution, Specialization, Poi, Paused }

/// <summary>Único ponto que conversa com as classes do jogo. Só lê.</summary>
partial class GameReader
{
    static readonly EEvolutionAbilityId[] EvoIds = Enum.GetValues<EEvolutionAbilityId>();
    static readonly ESpecializationAbilityId[] SpecIds = Enum.GetValues<ESpecializationAbilityId>()
        .Where(s => s != ESpecializationAbilityId.Invalid).ToArray();

    readonly Dictionary<string, EvolutionInfo> _catalog = new();
    readonly Dictionary<string, string> _specNames = new();
    readonly Dictionary<string, int> _specLevels = new();
    readonly Dictionary<string, string> _specOwner = new();
    SpecializationPickerUI? _specPicker;

    public IReadOnlyDictionary<string, EvolutionInfo> Catalog => _catalog;
    public string NameOf(string evolutionId) => _catalog.TryGetValue(evolutionId, out var e) ? e.Name : evolutionId;
    public string SpecName(string id) => _specNames.TryGetValue(id, out var n) ? n : id;
    /// <summary>A genética Expert adianta a especialização em um nível.</summary>
    public int SpecLevel(string evolutionId) => _specLevels.TryGetValue(evolutionId, out var l) ? Math.Max(1, l - (_usingExpert ? 1 : 0)) : 0;
    bool _usingExpert;

    public static Lang GameLanguage =>
        Il2CppODD_Localization.Localization.CurrentLocale == Il2CppODD_Localization.ESupportedLocales.pt_BR ? Lang.Pt : Lang.En;
    /// <summary>Idioma exato do jogo, para saber quando os nomes guardados ficaram velhos.</summary>
    public static string GameLocale => Il2CppODD_Localization.Localization.CurrentLocale.ToString();

    public bool TryLoadCatalog()
    {
        var data = EvolutionAbilitiesData.Instance;
        var specs = SpecializationAbilitiesData.Instance;
        if (data == null || specs == null) return false;
        _catalog.Clear();
        _challenges.Clear();
        foreach (var id in EvoIds)
        {
            if (!data.TryGetEvolutionDataEntry(id, out var e) || e == null) continue;
            var bans = new List<string>();
            if (e._banList != null) for (var i = 0; i < e._banList.Count; i++) bans.Add(e._banList[i].ToString());
            var groups = new List<IReadOnlyList<Prereq>>();
            if (e._constraintData != null) AddGroups(e._constraintData._constraints, groups);
            _catalog[id.ToString()] = new(id.ToString(), e.Title ?? id.ToString(), bans, groups)
                { Affinities = new[] { e._primaryLinkedAffinity1.ToString(), e._primaryLinkedAffinity2.ToString() }, Late = OnlyLate(e._constraintData?._constraints) };
            if (e._hasSpecializations) _specLevels[id.ToString()] = e._specializationLevel;
        }
        foreach (var id in SpecIds)
        {
            if (specs.TryGetSpecializationDataEntry(id, out var s) && s != null) _specNames[id.ToString()] = s.Title ?? id.ToString();
            _specOwner[id.ToString()] = specs.GetAssociatedEvolutionAbilityId(id).ToString();
        }
        return _catalog.Count > 0;
    }

    static bool OnlyLate(Il2CppSystem.Collections.Generic.List<AConstraint>? list)
    {
        for (var i = 0; list != null && i < list.Count; i++)
            if (list[i]?.TryCast<IsInEndlessMode_Constraint>() != null || list[i]?.TryCast<IsInFinalBossFight_Constraint>() != null) return true;
        return false;
    }

    /// <summary>Itens de topo são "E"; um Or vira um grupo com as opções que são evoluções.</summary>
    static void AddGroups(Il2CppSystem.Collections.Generic.List<AConstraint>? list, List<IReadOnlyList<Prereq>> groups)
    {
        if (list == null) return;
        for (var i = 0; i < list.Count; i++)
        {
            var c = list[i];
            if (c == null) continue;
            if (c.TryCast<And_Constraint>() is { } and) AddGroups(and._constraints, groups);
            else if (c.TryCast<Or_Constraint>() is { } or)
            {
                var options = new List<Prereq>();
                for (var k = 0; or._constraints != null && k < or._constraints.Count; k++)
                    if (AsPrereq(or._constraints[k]) is { } p) options.Add(p);
                if (options.Count > 0) groups.Add(options);
            }
            else if (AsPrereq(c) is { } single) groups.Add(new[] { single });
        }
    }

    static Prereq? AsPrereq(AConstraint? c)
    {
        if (c?.TryCast<AbilityEvolutionLevel_Constraint>() is { } l)
            return l._operator switch
            {
                EOperatorComparison.GreaterThanOrEquals => new(l._evolutionAbilityId.ToString(), Math.Max(1, l._abilityEvolutionLevel)),
                EOperatorComparison.GreaterThan => new(l._evolutionAbilityId.ToString(), l._abilityEvolutionLevel + 1),
                _ => null,
            };
        if (c?.TryCast<HasSpecialization_Constraint>() is { } s)
            return new(SpecializationAbilitiesData.Instance.GetAssociatedEvolutionAbilityId(s._specializationAbilityId).ToString(), 1);
        return null;
    }

    /// <summary>Lê o estado inteiro a cada chamada, então partida nova ou retomada nunca herda estado antigo.</summary>
    public RunState? ReadRun()
    {
        var player = PlayerCharacter.Instance;
        if (player == null) return null;
        var handler = player.PlayerEvolutionHandler;
        if (handler == null) return null;

        var levels = new Dictionary<string, int>();
        foreach (var id in EvoIds)
            if (_catalog.ContainsKey(id.ToString()) && handler.HasEvolution(id, out var level))
                levels[id.ToString()] = Math.Max(1, level);

        var specs = new Dictionary<string, string>();
        foreach (var id in SpecIds)
            if (handler.HasSpecialization(id) && _specOwner.TryGetValue(id.ToString(), out var owner)) specs[owner] = id.ToString();

        var locked = new HashSet<string>();
        var set = EvolutionChoiceHelper._achievementLockedEvolutions;
        if (set != null) foreach (var id in EvoIds) if (set.Contains(id)) locked.Add(id.ToString());
        var genetics = GeneticsRuntimeManager.Instance;
        _usingExpert = genetics != null && genetics.IsUsingGenetic(EGenetic.Expert);
        return new(levels, specs, locked)
        {
            Banned = CurrentChallenges().SelectMany(c => c.Banned).ToHashSet(),
            Genetics = genetics == null ? null : GeneticIds.Where(g => genetics.IsUsingGenetic(g)).Select(g => g.ToString()).ToHashSet(),
            StubbornMisses = genetics == null ? 0 : Math.Max(Misses(genetics._initialGeneticRuntimeLogic), Misses(genetics._secondGeneticRuntimeLogic)),
        };

        static int Misses(AGeneticRuntimeLogic? g) => g?.TryCast<Il2CppUnlockables.Genetics.Stubborn.Stubborn_GeneticRuntimeLogic>() is { } s ? s._numTimesStubbornNotChosen : 0;
    }

    /// <summary>Pontos de afinidade da partida em curso; nulo fora dela.</summary>
    public int? ReadAffinity(string name)
    {
        var points = PlayerCharacter.Instance == null ? null : WorldStats.__currentRunWorldStats?.CurrentAffinityPoints;
        return points != null && Enum.TryParse<Il2CppWorld.Evolutions.Affinities.EAffinity>(name, out var a) ? points.GetAffinityScore(a) : null;
    }

    public List<AchievementInfo>? ReadAchievements()
    {
        var m = AchievementsRuntimeManager.Instance;
        if (m == null || m.UnlockRequirementsData == null) return null;
        var list = new List<AchievementInfo>();
        foreach (var id in Enum.GetValues<EAchievement>())
            if (Read(m, id) is { } a) list.Add(a);
        return list;
    }

    /// <summary>O jogo libera evoluções, especializações e genéticas como recompensa de conquistas.</summary>
    public Unlocks ReadUnlocks()
    {
        var locked = new Dictionary<string, string>();
        var m = AchievementsRuntimeManager.Instance;
        if (m != null && m.UnlockRequirementsData != null)
            foreach (var id in Enum.GetValues<EAchievement>())
            {
                if (!m.UnlockRequirementsData.TryGetData(id, out var a) || a == null || a._rewards == null || m.IsUnlocked(id)) continue;
                for (var i = 0; i < a._rewards.Count; i++)
                {
                    var r = a._rewards[i];
                    var key = r?.TryCast<EvolutionReward>() is { } evo ? evo._evolutionAbilityId.ToString()
                        : r?.TryCast<SpecialisationReward>() is { } spec ? spec._specializationAbilityId.ToString()
                        : r?.TryCast<GeneticReward>() is { } gen ? Unlocks.Genetic(gen._genetic.ToString()) : null;
                    if (key != null) locked.TryAdd(key, a.Title ?? id.ToString());
                }
            }
        // Sem resposta do jogo, não esconde nada.
        var pressures = DifficultiesRuntimeManager.Instance;
        var challenges = ChallengeRuntimeManager.Instance;
        return new(locked, pressures == null ? 20 : (int)pressures.HighestUnlockedRegularDifficulty, challenges == null || challenges.AreChallengesUnlocked());
    }

    public AchievementInfo? ReadAchievement(string id)
    {
        var m = AchievementsRuntimeManager.Instance;
        return m != null && m.UnlockRequirementsData != null && Enum.TryParse<EAchievement>(id, out var a) ? Read(m, a) : null;
    }

    /// <summary>Modo da partida em curso. O Infinito vem primeiro: ele continua uma partida de Pressão.</summary>
    public static Modes CurrentMode =>
        RuntimeDataManager.IsInEndlessMode ? Modes.Endless
        : RuntimeDataManager.IsInChallengeRun ? Modes.Challenges
        : RuntimeDataManager.IsInExplorationModeRun ? Modes.Exploration : Modes.Pressure;
    public static int CurrentPressure => RuntimeDataManager.RunData is { } run ? (int)run.Difficulty : 0;

    static AchievementInfo? Read(AchievementsRuntimeManager m, EAchievement id)
    {
        if (!m.UnlockRequirementsData.TryGetData(id, out var a) || a == null) return null;
        return new(id.ToString(), a.Title ?? id.ToString(), (a.Description ?? "").Trim(), m.IsUnlocked(id), m.GetProgress(id), m.GetProgressNeeded(id), (Modes)(int)a._unlockMode, a._isPlatformAchievement);
    }

    /// <summary>
    /// Tela aberta na partida, do ponto de vista da caixa. Personagem, códice, troca de teclas, fim e progresso
    /// ocupam a tela até a borda direita: neles não há lugar.
    /// </summary>
    public RunScreen ReadRunScreen()
    {
        var g = WorldGuiManager.Instance;
        if (g == null || g.IsShowingCharacterScreen || g.IsShowingCodex || g.IsEndScreenOpen
            || g.IsShowingGeneticsScreen || g.IsShowingProgressScreen) return RunScreen.Full;
        if (_pause == null && g.PauseScreen != null) _pause = g.PauseScreen.GetComponent<Il2CppWorld.UI.PauseScreenUI>();
        // O formulário de relato (F1) fecha a pausa e abre por cima de tudo.
        if (_pause != null && _pause._listeningToBugReport) return RunScreen.Full;
        if (g.IsShowingPauseScreen)
            // Com o mouse na câmera, a pausa fica transparente para fotografar a criatura: a caixa não pode sair na foto.
            return g.IsInputRebindigOpen || Il2CppWorld.UI.GenericPopupUI.IsShowing
                || _pause != null && _pause._contentCanvasGroup is { } c && c != null && c.alpha < 0.5f ? RunScreen.Full : RunScreen.Paused;
        if (g.IsShowingSpecializationPickerUI || g.IsShowingEvolutionPickerScreen)
            foreach (var p in new[] { g.EvolutionPickerUI, g.EvolutionPickerUI_Touch })
                if (p != null && IsOn(p._secondaryStatsPopup)) return RunScreen.Full;
        if (g.IsShowingSpecializationPickerUI) return RunScreen.Specialization;
        // A votação da Twitch usa o mesmo canto.
        if (g.IsShowingPoiScreen)
            return g.PoiChoicePickerUI is { } poi && poi != null && poi._twitchPollCountdownUI is { } poll && poll != null && poll.isActiveAndEnabled ? RunScreen.Full : RunScreen.Poi;
        return g.IsShowingEvolutionPickerScreen ? RunScreen.Evolution : RunScreen.Playing;
    }
    Il2CppWorld.UI.PauseScreenUI? _pause;

    /// <summary>Até onde descem as dicas do jogo abertas dentro da área dada, em pixels; nulo sem nenhuma.</summary>
    public float? TooltipsBottom(Rect area)
    {
        if (_tooltips.Count == 0 || _tooltips[0] == null)
            _tooltips = UnityEngine.Object.FindObjectsOfType<Il2CppWorld.UI.GenericTooltip>(true).ToList();
        float? bottom = null;
        foreach (var t in _tooltips)
            if (t != null && t.isActiveAndEnabled && ScreenRect(t) is { } r && r.Overlaps(area)) bottom = Math.Max(bottom ?? 0, r.yMax);
        return bottom;
    }
    List<Il2CppWorld.UI.GenericTooltip> _tooltips = new();

    static bool HasDna(Il2CppWorld.UI.StubbornMpIcon? icon) => icon != null && IsOn(icon.gameObject);

    static bool IsOn(GameObject? o) => o != null && o.activeInHierarchy;

    /// <summary>Cartas visíveis agora. Não revela cartas ainda viradas nem as escondidas pela Amnésia.</summary>
    public List<CardView> ReadCards()
    {
        var cards = new List<CardView>();
        var gui = WorldGuiManager.Instance;
        // Pausa, personagem e códex abrem por cima das cartas.
        if (gui == null || gui.IsPauseOrCharacterScreenOrCodexOpen) return cards;

        if (gui.IsShowingSpecializationPickerUI)
        {
            if (_specPicker == null) _specPicker = UnityEngine.Object.FindObjectOfType<SpecializationPickerUI>();
            if (_specPicker == null) return cards;
            foreach (var c in new[] { _specPicker.SpecializationChoiceCard_1, _specPicker.SpecializationChoiceCard_2 })
                if (c != null && c.gameObject.activeInHierarchy && ScreenRect(c) is { } r)
                    cards.Add(new(c.EvolutionAbilityId.ToString(), c.SpecializationAbilityId.ToString(), r));
            return cards;
        }

        if (gui.IsShowingPoiScreen && gui.PoiChoicePickerUI is { } poi && poi != null && poi._availableCards is { } options)
            for (var i = 0; i < options.Count; i++)
                if (options[i] is { } o && o != null && o.IsRevealed && HasDna(o._stubbornMpIcon) && ScreenRect(o) is { } r)
                    cards.Add(new("", null, r, Stubborn: true));

        if (!gui.IsShowingEvolutionPickerScreen) return cards;
        foreach (var picker in new[] { gui.EvolutionPickerUI, gui.EvolutionPickerUI_Touch })
        {
            if (picker == null || !picker.isActiveAndEnabled || !picker.IsShowing || picker._numCardsStillToReveal > 0 || picker._availableCards == null) continue;
            // Tela "Continuar": a carta já foi escolhida, não há decisão a avisar.
            if (IsOn(picker._continueButton)) continue;
            for (var i = 0; i < picker._availableCards.Count; i++)
            {
                var c = picker._availableCards[i];
                if (c == null || !c.gameObject.activeInHierarchy || c._IsAmnesiac_k__BackingField) continue;
                if (ScreenRect(c) is { } r) cards.Add(new(c.UpgradeData.EvolutionAbilityId.ToString(), null, r, (int)c.UpgradeData.Rarity, HasDna(c._stubbornMpIcon)));
            }
        }
        return cards;
    }

    static Rect? ScreenRect(Component c)
    {
        var rt = c.transform.TryCast<RectTransform>();
        if (rt == null) return null;
        var canvas = c.GetComponentInParent<Canvas>();
        var root = canvas == null ? null : canvas.rootCanvas;
        var cam = root == null || root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
        var corners = new Il2CppStructArray<Vector3>(4);
        rt.GetWorldCorners(corners);
        Vector3 a = corners[0], b = corners[2];
        if (cam != null) { a = cam.WorldToScreenPoint(a); b = cam.WorldToScreenPoint(b); }
        return Rect.MinMaxRect(Math.Min(a.x, b.x), Screen.height - Math.Max(a.y, b.y), Math.Max(a.x, b.x), Screen.height - Math.Min(a.y, b.y));
    }
}
