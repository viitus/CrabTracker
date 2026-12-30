using CrabTracker.Core;
using Il2Cpp;
using Il2CppUnlockables.Challenges;
using Il2CppUnlockables.Genetics;
using Il2CppWorld;
using Il2CppWorld.Evolutions;
using Il2CppWorld.UI.Challenges;
using Il2CppWorld.UI.Genetics;
using Il2CppWorld.UI.MainMenuScreen;
using UnityEngine;

namespace CrabTracker.Mod;

enum SetupScreen { MainMenu, Pressure, Challenges, Mix, Genetics }
record GeneticTile(string Id, Rect Screen);
record ChallengeTile(ChallengeInfo Info, int? Tier, bool Beaten, Rect Screen);
/// <summary>O que está na tela antes da partida. Pressure: nulo quando não se aplica. Challenges: os já escolhidos.
/// FreeUntil: onde começa o primeiro botão do menu principal, em pixels.</summary>
record SetupView(SetupScreen Screen, int? Pressure, IReadOnlyList<ChallengeInfo> Challenges, bool Splicing,
    IReadOnlyList<GeneticTile> GeneticTiles, IReadOnlyList<ChallengeTile> ChallengeTiles, float? FreeUntil = null);

/// <summary>Leitura das telas de pressão, desafio e genética.</summary>
partial class GameReader
{
    static readonly EChallenge[] ChallengeIds = Enum.GetValues<EChallenge>().Where(c => c != EChallenge.None).ToArray();
    readonly Dictionary<EChallenge, ChallengeInfo> _challenges = new();
    MainMenuScreenUI? _menu;
    MixedUpSplicingUI? _mix;
    List<(SelectableChallengesBoxUI box, int? tier)> _boxes = new();
    float _nextMenuSearch;

    public void ForgetScreens() { _menu = null; _mix = null; _boxes.Clear(); _tooltips.Clear(); _nextMenuSearch = 0; }

    public string GeneticName(string id)
    {
        var m = GeneticsRuntimeManager.Instance;
        return m != null && m.UnlockRequirementsData != null && Enum.TryParse<EGenetic>(id, out var g)
            && m.UnlockRequirementsData.TryGetData(g, out var e) && e != null ? e.Title ?? id : id;
    }

    public SetupView? ReadSetup()
    {
        var gui = WorldGuiManager.Instance;
        if (gui != null) return gui.IsShowingGeneticsScreen && !gui.IsPauseOrCharacterScreenOrCodexOpen ? ReadGenetics(gui._geneticsManagerUI) : null;

        if (_menu == null && _mix == null)
        {
            if (Time.realtimeSinceStartup < _nextMenuSearch) return null;
            _nextMenuSearch = Time.realtimeSinceStartup + 2f;
            _menu = UnityEngine.Object.FindObjectOfType<MainMenuScreenUI>(true);
            if (_menu == null) _mix = UnityEngine.Object.FindObjectOfType<MixedUpSplicingUI>(true);
        }
        if (_menu != null)
            return _menu._currentState switch
            {
                EMainMenuState.MainMenu when MenuIsFree(_menu) =>
                    new(SetupScreen.MainMenu, null, Array.Empty<ChallengeInfo>(), false, Array.Empty<GeneticTile>(), Array.Empty<ChallengeTile>(), FirstButtonTop(_menu)),
                EMainMenuState.DifficultySelector when _menu._difficultySelectorScreenUI is { } d && d != null =>
                    new(SetupScreen.Pressure, (int)d._selectedDifficulty, Array.Empty<ChallengeInfo>(), false, Array.Empty<GeneticTile>(), Array.Empty<ChallengeTile>()),
                EMainMenuState.Challenges or EMainMenuState.BonusChallenges when _menu._challengesSelectionScreenUI is { } c && c != null =>
                    new(SetupScreen.Challenges, null, Array.Empty<ChallengeInfo>(), false, Array.Empty<GeneticTile>(), ReadChallengeTiles(c)),
                _ => null,
            };
        if (_mix == null || !_mix.isActiveAndEnabled) return null;
        var tiles = new List<ChallengeTile>();
        if (_mix._availableChallangeBoxes != null)
            foreach (var b in _mix._availableChallangeBoxes) if (TileOf(b, null) is { } t) tiles.Add(t);
        return new(SetupScreen.Mix, null, Split(_mix._compositeChallengeBuiltSoFar), false, Array.Empty<GeneticTile>(), tiles);
    }

    /// <summary>Falso na tela "aperte qualquer botão" e com os Ajustes ou um aviso por cima do menu.</summary>
    static bool MenuIsFree(MainMenuScreenUI m) =>
        m.isActiveAndEnabled && !m._isWaitingOnInitialInteraction && !Il2CppWorld.UI.GenericPopupUI.IsShowing
        && !(m._settingsPanel is { } s && s != null && s.isActiveAndEnabled && (s._canvas == null || s._canvas.enabled))
        && !(m._leaveAReviewPopup is { } r && r != null && r.isActiveAndEnabled);

    /// <summary>"Continuar" só existe com uma partida salva e fica acima de "Nova partida".</summary>
    static float? FirstButtonTop(MainMenuScreenUI m)
    {
        foreach (var b in new[] { m._continueRunButton, m._startRunButton })
            if (b != null && b.gameObject.activeInHierarchy && ScreenRect(b) is { } r) return r.yMin;
        return null;
    }

    SetupView? ReadGenetics(GeneticsManagerUI? ui)
    {
        if (ui == null) return null;
        var splicing = ui._doubleGeneticSelectionScreenUI is { } two && two != null && two.isActiveAndEnabled;
        var boxes = splicing ? ui._doubleGeneticSelectionScreenUI._availableGenetics
            : ui._singleGeneticSelectionScreenUI != null ? ui._singleGeneticSelectionScreenUI._availableGenetics : null;
        var tiles = new List<GeneticTile>();
        if (boxes != null)
            foreach (var b in boxes)
                if (b != null && b.isActiveAndEnabled && !b.IsHiddenInCurrentBuild && VisibleRect(b) is { } r) tiles.Add(new(b.Genetic.ToString(), r));
        var challenges = CurrentChallenges();
        int? pressure = challenges.Count > 0 ? null : (int)RuntimeDataManager.RunData.Difficulty;
        return new(SetupScreen.Genetics, pressure, challenges, splicing, tiles, Array.Empty<ChallengeTile>());
    }

    List<ChallengeTile> ReadChallengeTiles(ChallengesSelectionScreenUI ui)
    {
        if (_boxes.Count == 0 || _boxes[0].box == null)
        {
            _boxes.Clear();
            if (ui._availableTiers != null)
                for (var i = 0; i < ui._availableTiers.Length; i++)
                    if (ui._availableTiers[i] != null)
                        foreach (var b in ui._availableTiers[i].GetComponentsInChildren<SelectableChallengesBoxUI>(true)) _boxes.Add((b, i + 1));
            if (ui._bonusChallengesUI != null)
                foreach (var b in ui._bonusChallengesUI.GetComponentsInChildren<SelectableChallengesBoxUI>(true)) _boxes.Add((b, null));
        }
        return _boxes.Select(x => TileOf(x.box, x.tier)).Where(t => t != null).Select(t => t!).ToList();
    }

    ChallengeTile? TileOf(SelectableChallengesBoxUI? b, int? tier) =>
        b != null && b.isActiveAndEnabled && !b.IsHiddenInCurrentBuild && InfoOf(b.Challenge) is { } info && VisibleRect(b) is { } r
            ? new(info, tier, b.IsBeaten, r) : null;

    /// <summary>Desafios da partida atual; vazio em partida de Pressão.</summary>
    IReadOnlyList<ChallengeInfo> CurrentChallenges()
    {
        if (RuntimeDataManager.Instance == null || RuntimeDataManager.RunData is not { } run) return Array.Empty<ChallengeInfo>();
        return Split(run.PrimaryChallenge | run.CompositeChallenges);
    }

    List<ChallengeInfo> Split(EChallenge flags) =>
        ChallengeIds.Where(c => (flags & c) == c).Select(InfoOf).Where(i => i != null).Select(i => i!).ToList();

    ChallengeInfo? InfoOf(EChallenge id)
    {
        if (_challenges.TryGetValue(id, out var known)) return known;
        var m = ChallengeRuntimeManager.Instance;
        if (m == null || m.UnlockRequirementsData == null || !m.UnlockRequirementsData.TryGetData(id, out var e) || e == null) return null;
        var banned = new HashSet<string>();
        if (e._bannedEvolutions != null) for (var i = 0; i < e._bannedEvolutions.Count; i++) banned.Add(e._bannedEvolutions[i].ToString());
        if (e._bannedSpecialisations != null) for (var i = 0; i < e._bannedSpecialisations.Count; i++) banned.Add(e._bannedSpecialisations[i].ToString());
        // Inofensivo não lista os ataques, mas tira os espaços de ataque ("Banido: Ataques").
        if (id == EChallenge.Harmless)
            foreach (var evo in EvoIds)
                if (_catalog.ContainsKey(evo.ToString()) && EEvolutionAbilityIdExt.IsAttack(evo) && !EEvolutionAbilityIdExt.IsUltimateAttack(evo)) banned.Add(evo.ToString());
        // Fatos da descrição do jogo que não existem como dado.
        var info = new ChallengeInfo(id.ToString(), e.Title ?? id.ToString(), banned,
            id == EChallenge.Waterworld ? "Passive_DorsalFin" : null, id is EChallenge.EvenOdds or EChallenge.OddMutations);
        return _catalog.Count == 0 ? info : _challenges[id] = info;
    }

    /// <summary>Retângulo na tela, ou nulo se estiver fora dela ou em uma página transparente.</summary>
    static Rect? VisibleRect(Component c)
    {
        if (ScreenRect(c) is not { } r || r.width < 1 || r.center.x < 0 || r.center.x > Screen.width || r.center.y < 0 || r.center.y > Screen.height) return null;
        foreach (var g in c.GetComponentsInParent<CanvasGroup>()) if (g.alpha < 0.5f) return null;
        return r;
    }
}
