using CrabTracker.Core;
using CrabTracker.Mod;
using MelonLoader;
using MelonLoader.Utils;
using UnityEngine;
using UnityEngine.InputSystem;

[assembly: MelonInfo(typeof(TrackerMod), "CrabTracker", "0.7.0", "CrabTracker")]
[assembly: MelonGame("Odd Dreams Digital", "Everything is Crab")]

namespace CrabTracker.Mod;

public class TrackerMod : MelonMod
{
    static readonly string Dir = Path.Combine(MelonEnvironment.UserDataDirectory, "CrabTracker");
    static readonly string SettingsPath = Path.Combine(Dir, "config.json");
    static readonly RunState EmptyRun = new(new Dictionary<string, int>(), new Dictionary<string, string>(), new HashSet<string>());

    readonly HashSet<string> _logged = new();
    readonly GameReader _game = new();
    GameSkin _skin = null!;
    TrackerWindow _ui = null!;
    IReadOnlyDictionary<string, Recipe> _recipes = new Dictionary<string, Recipe>();
    Settings _settings = new();
    Advisor? _advisor;
    SetupAdvisor? _setupAdvisor;
    SetupView? _setup;
    Lang _lang = Lang.En;
    string _locale = "";
    float _rereadNames = float.MaxValue;

    bool _listOpen;
    List<ListRow> _rows = new();
    float _nextRefresh = 10f;
    BoxContent? _content;
    RunState? _run;
    string _lastRunLog = "", _lastBadgeLog = "", _lastSetupLog = "";

    public override void OnInitializeMelon()
    {
        _skin = new(LoggerInstance.Msg);
        _ui = new(_skin);
        _settings = Settings.Load(SettingsPath);
        _recipes = RecipeStore.Load(Path.Combine(Dir, "recipes.json"), LoggerInstance.Warning)
            .GroupBy(r => r.AchievementId).ToDictionary(g => g.Key, g => g.First());
        LoggerInstance.Msg($"CrabTracker carregado: {_recipes.Count} receitas, acompanhando {_settings.SelectedAchievementId ?? "nada"}");
    }

    /// <summary>
    /// Receita da conquista acompanhada, com os modos em que o jogo diz que ela vale. Pode ter peças, exigências antes
    /// da partida ou as duas; conquista sem receita ganha uma vazia, porque o modo importa para todas.
    /// </summary>
    Recipe? Tracked
    {
        get
        {
            if (_settings.SelectedAchievementId is not { } id) return null;
            if (_tracked?.AchievementId == id) return _tracked;
            if (_game.ReadAchievement(id) is not { } a) return null;
            LoggerInstance.Msg($"Acompanhando {id}: vale em {a.Modes}");
            return _tracked = (_recipes.TryGetValue(id, out var r) ? r : new(id, a.Title, a.Description, Array.Empty<Part>())) with { Modes = a.Modes };
        }
    }
    Recipe? _tracked;
    Recipe? Current => Tracked is { HasGuidance: true } r ? r : null;

    public override void OnSceneWasLoaded(int buildIndex, string sceneName)
    {
        _skin.SearchNow();
        _game.ForgetScreens();
        _setup = null;
    }

    public override void OnUpdate()
    {
        Guard("lista", HandleList, () => { _listOpen = false; _ui.CloseList(); });
        if (Time.realtimeSinceStartup >= _nextRefresh)
        {
            _nextRefresh = Time.realtimeSinceStartup + 0.5f;
            Guard("estado", RefreshState, () => { _content = null; _run = null; });
        }
        Guard("preparo", () => _setup = _advisor != null && _settings.SelectedAchievementId != null && !_listOpen ? _game.ReadSetup() : null, () => _setup = null);
        if (_run == null && _content == null && _setup == null && !_listOpen) return;
        Guard("caixa", DrawBox, () => _ui.ShowBox(null, RunBox));
        Guard("cartas", RefreshBadges, () => _ui.ShowBadges(Array.Empty<Badge>()));
    }

    BoxPlace RunBox => new(-_settings.BoxRight, _settings.BoxTop, 96);

    void DrawBox()
    {
        if (_listOpen || !_skin.Ready()) { _ui.ShowBox(null, RunBox); return; }
        if (_setup == null) { _ui.ShowBox(_run != null && _game.BoxFits() ? _content : null, RunBox); return; }
        // Áreas livres de cada tela, em unidades da interface do jogo.
        var place = _setup.Screen switch
        {
            // Acima dos botões, mesmo com "Continuar" na tela, e à esquerda do logotipo.
            SetupScreen.MainMenu => new BoxPlace(4, 4, 150),
            SetupScreen.Pressure => new BoxPlace(-12, 46, 104),
            SetupScreen.Challenges => new BoxPlace(3, 2, 164),
            SetupScreen.Mix => new BoxPlace(149, 98, 182),
            _ => new BoxPlace(-4, 4, 84),
        };
        _ui.ShowBox(DescribeSetup(_setup), place);
    }

    BoxContent? DescribeSetup(SetupView v)
    {
        if (_settings.SelectedAchievementId is not { } id || _game.ReadAchievement(id) is not { } a) return null;
        var lines = new List<BoxLine>();
        var menu = v.Screen == SetupScreen.MainMenu;
        if (menu || !_recipes.ContainsKey(id)) lines.Add(new(LineKind.Info, a.Description));
        if (Tracked is { } r)
        {
            var advisor = _setupAdvisor!;
            lines.Add(new(LineKind.Info, advisor.Requirement(r)));
            if (v.Pressure is { } p) AddFit(lines, _lang.T("Pressão ", "Pressure ") + p, advisor.ForPressure(r, p));
            foreach (var c in v.Challenges) AddFit(lines, c.Name, advisor.ForChallenge(r, c));
            var mouse = MousePosition();
            if (v.ChallengeTiles.FirstOrDefault(t => t.Screen.Contains(mouse)) is { } ct) AddFit(lines, ct.Info.Name, advisor.ForChallenge(r, ct.Info, ct.Tier, ct.Beaten));
            if (v.GeneticTiles.FirstOrDefault(t => t.Screen.Contains(mouse)) is { } gt) AddFit(lines, _game.GeneticName(gt.Id), advisor.ForGenetic(r, gt.Id, v.Splicing));
        }
        if (a.Unlocked) lines.Add(new(LineKind.Success, _lang.T("Conquista concluída!", "Achievement completed!")));
        // Entre a borda e os quadros dos desafios só cabe uma linha: vale a mais específica, que é a última.
        if (v.Screen == SetupScreen.Challenges && lines.Count > 1) lines.RemoveRange(0, lines.Count - 1);
        var log = $"{v.Screen}: {string.Join(" | ", lines.Select(l => l.Text))}"
            + (v.GeneticTiles.Count > 0 ? $" (opções: {string.Join(", ", v.GeneticTiles.Select(t => t.Id))})" : "");
        if (log != _lastSetupLog) LoggerInstance.Msg("Preparo " + log);
        _lastSetupLog = log;
        return new(a.Title, menu && a.Needed > 1 && !a.Unlocked ? $"{a.Progress}/{a.Needed}" : "", lines);
    }

    static void AddFit(List<BoxLine> lines, string what, FitAdvice f)
    {
        if (f.Fit != Fit.None) lines.Add(new(f.Fit is Fit.Hurts or Fit.Impossible ? LineKind.Warning : LineKind.Success, $"{what}: {f.Reason}"));
    }

    static Vector2 MousePosition()
    {
        if (Mouse.current is not { } m) return new(-1, -1);
        var p = m.position.ReadValue();
        return new(p.x, Screen.height - p.y);
    }

    void HandleList()
    {
        var kb = Keyboard.current;
        if (kb != null && kb[Key.F8].wasPressedThisFrame) ToggleList();
        if (!_listOpen || Mouse.current is not { } m) return;
        var mouse = MousePosition();
        _ui.Scroll(m.scroll.ReadValue().y, _rows.Count);
        if (m.leftButton.wasPressedThisFrame && _ui.RowIndexAt(_rows.Count, mouse) is >= 0 and var i)
        {
            _settings.SelectedAchievementId = _rows[i].Id;
            _settings.Save(SettingsPath);
            _nextRefresh = 0;
            ToggleList();
            return;
        }
        _ui.ShowList(_rows, _settings.SelectedAchievementId, mouse);
    }

    void ToggleList()
    {
        if (_listOpen) { _listOpen = false; _ui.CloseList(); return; }
        if (!_skin.Ready() || _game.ReadAchievements() is not { } all) return;
        _rows = new() { new(null, _lang.T("Nenhuma", "None"), _lang.T("Não acompanhar nenhuma conquista.", "Don't track any achievement."), "", "", false, false) };
        _rows.AddRange(all.OrderBy(a => a.Unlocked).ThenByDescending(a => _recipes.ContainsKey(a.Id))
            .Select(a => new ListRow(a.Id, a.Title, a.Description, _setupAdvisor?.Where(new(a.Id, "", "", Array.Empty<Part>()) { Modes = a.Modes }) ?? "",
                a.Needed > 1 && !a.Unlocked ? $"{a.Progress}/{a.Needed}" : "", _recipes.ContainsKey(a.Id), a.Unlocked)));
        _listOpen = true;
        _ui.OpenList(_rows.FindIndex(r => r.Id == _settings.SelectedAchievementId));
    }

    /// <summary>Trocar o idioma no menu do jogo troca também os textos do mod e os nomes guardados.</summary>
    void FollowGameLanguage()
    {
        if (GameReader.GameLocale is var locale && locale != _locale)
        {
            _locale = locale;
            _lang = _ui.Lang = GameReader.GameLanguage;
            _advisor = null;
            // O jogo pode ainda estar carregando os textos novos: lê os nomes de novo logo depois.
            _rereadNames = Time.realtimeSinceStartup + 3f;
            LoggerInstance.Msg("Idioma do jogo: " + locale);
        }
        else if (Time.realtimeSinceStartup >= _rereadNames) { _rereadNames = float.MaxValue; _advisor = null; }
    }

    void RefreshState()
    {
        FollowGameLanguage();
        if (_advisor == null)
        {
            if (!_game.TryLoadCatalog()) return;
            _advisor = new(_game.Catalog);
            _setupAdvisor = new(_game.Catalog, _game.GeneticName, _lang);
            LoggerInstance.Msg($"Catálogo: {_game.Catalog.Count} evoluções");
        }
        _run = _game.ReadRun();
        LogRun();

        _content = _settings.SelectedAchievementId is { } id && _game.ReadAchievement(id) is { } a ? Describe(a, _advisor) : null;
    }

    BoxContent Describe(AchievementInfo a, Advisor advisor)
    {
        var lines = new List<BoxLine>();
        if (a.Unlocked) lines.Add(new(LineKind.Success, _lang.T("Conquista concluída!", "Achievement completed!")));
        else if (_run != null && Tracked is { } t && _setupAdvisor?.WrongMode(t, GameReader.CurrentMode, GameReader.CurrentPressure) is { } wrong)
            lines.Add(new(LineKind.Warning, wrong));
        if (Current is not { } recipe)
        {
            lines.Add(new(LineKind.Info, a.Description));
            return new(a.Title, a.Needed > 1 && !a.Unlocked ? $"{a.Progress}/{a.Needed}" : "", lines);
        }
        var run = _run ?? EmptyRun;
        if (recipe.Parts.Count == 0) return DescribeHelpers(a, advisor, recipe, run, lines);
        var status = recipe.Parts.Select(p => (part: p, st: advisor.StatusOf(recipe, run, p))).ToList();
        lines.AddRange(status.Select(x => PartLine(x.part, x.st, run)));
        if (advisor.IsLost(recipe, run)) lines.Add(new(LineKind.Warning, _lang.T("Não dá mais nesta partida", "No longer possible this run")));
        else if (advisor.Blockers(recipe, run) is { Count: > 0 } avoid)
            lines.Add(new(LineKind.Warning, _lang.T("Evite: ", "Avoid: ") + string.Join(", ", avoid.Select(_game.NameOf).OrderBy(x => x))));
        return new(a.Title, $"{status.Count(x => x.st == PartStatus.Done)}/{status.Count}", lines);
    }

    /// <summary>Conquistas sem peça obrigatória: o objetivo, o que a partida já tem a favor e o que joga contra.</summary>
    BoxContent DescribeHelpers(AchievementInfo a, Advisor advisor, Recipe r, RunState run, List<BoxLine> lines)
    {
        lines.Add(new(LineKind.Info, a.Description));
        if (_lang.Of(r.Tip, r.TipEn) is { } tip) lines.Add(new(LineKind.Info, tip));
        if (advisor.Owned(r, run, Verdict.Helps) is { Count: > 0 } good) lines.Add(new(LineKind.Success, _lang.T("Ajudam: ", "Helping: ") + Short(good)));
        if (advisor.Owned(r, run, Verdict.Hurts) is { Count: > 0 } bad) lines.Add(new(LineKind.Warning, _lang.T("Atrapalham: ", "Hurting: ") + Short(bad)));
        var count = r.Affinity != null && _game.ReadAffinity(r.Affinity) is { } points ? $"{points}/{r.AffinityGoal}"
            : a.Needed > 1 && !a.Unlocked ? $"{a.Progress}/{a.Needed}" : "";
        return new(a.Title, count, lines);
    }

    string Short(IReadOnlyList<string> ids)
    {
        var names = ids.Select(_game.NameOf).OrderBy(x => x).ToList();
        return names.Count <= 5 ? string.Join(", ", names) : string.Join(", ", names.Take(4)) + _lang.T(" e mais ", " and ") + (names.Count - 4) + _lang.T("", " more");
    }

    BoxLine PartLine(Part p, PartStatus st, RunState run)
    {
        var name = _game.NameOf(p.EvolutionId);
        if (p.SpecializationId != null)
        {
            var need = _game.SpecLevel(p.EvolutionId);
            if (st == PartStatus.Missing && run.Levels.TryGetValue(p.EvolutionId, out var lv) && lv < need) name += $" {lv}/{need}";
            name += ": " + _game.SpecName(p.SpecializationId);
        }
        return st switch
        {
            PartStatus.Done => new(LineKind.Done, name),
            PartStatus.Lost => new(LineKind.Lost, name),
            PartStatus.Locked => new(LineKind.Locked, name + _lang.T(" (Ainda não desbloqueada)", " (Not unlocked yet)")),
            _ => new(LineKind.Missing, name),
        };
    }

    void RefreshBadges()
    {
        var badges = new List<Badge>();
        if (!_listOpen && _setup != null && _setupAdvisor is { } setup && Tracked is { } goal && _skin.Ready())
        {
            foreach (var t in _setup.ChallengeTiles) AddTile(badges, t.Info.Id, t.Screen, setup.ForChallenge(goal, t.Info, t.Tier, t.Beaten));
            foreach (var t in _setup.GeneticTiles) AddTile(badges, t.Id, t.Screen, setup.ForGenetic(goal, t.Id, _setup.Splicing));
        }
        else if (!_listOpen && _advisor != null && _run != null && Current is { } r && _skin.Ready())
            foreach (var c in _game.ReadCards())
            {
                var advice = c.SpecializationId == null
                    ? _advisor.ForEvolution(r, _run, c.EvolutionId, c.Rarity)
                    : _advisor.ForSpecialization(r, _run, c.EvolutionId, c.SpecializationId);
                var target = advice.AffectedEvolutionId is { } t ? _game.NameOf(t) : "";
                // Outra especialização da mesma evolução: o que se perde é a especialização, não a evolução.
                if (c.SpecializationId != null && advice.AffectedEvolutionId == c.EvolutionId
                    && r.Parts.FirstOrDefault(p => p.EvolutionId == c.EvolutionId)?.SpecializationId is { } wanted) target = _game.SpecName(wanted);
                if (advice.Verdict == Verdict.None) continue;
                var (style, text) = advice.Verdict switch
                {
                    Verdict.Needed => (BadgeStyle.Good, _lang.T("NECESSÁRIA", "NEEDED")),
                    Verdict.Prerequisite => (BadgeStyle.Hint, _lang.T("PRÉ-REQUISITO: ", "PREREQUISITE: ") + target),
                    Verdict.Helps => (BadgeStyle.Help, _lang.T("AJUDA", "HELPS")),
                    Verdict.Hurts => (BadgeStyle.Hint, _lang.T("ATRAPALHA", "HURTS")),
                    _ => (BadgeStyle.Bad, _lang.T("BLOQUEIA ", "BLOCKS ") + target),
                };
                badges.Add(new($"{c.EvolutionId}[{c.SpecializationId}]", c.Screen, c.SpecializationId == null ? BadgePlace.CardBottom : BadgePlace.CardTop, style, text));
            }
        _ui.ShowBadges(badges);
        var log = string.Join("; ", badges.Select(b => $"{b.Key} = {b.Text}"));
        if (log != _lastBadgeLog && log != "") LoggerInstance.Msg("Selos: " + log);
        _lastBadgeLog = log;
    }

    void AddTile(List<Badge> badges, string key, Rect screen, FitAdvice f)
    {
        if (f.Fit == Fit.None) return;
        var (style, text) = f.Fit switch
        {
            Fit.Required => (BadgeStyle.Good, _lang.T("NECESSÁRIO", "NEEDED")),
            Fit.Helps => (BadgeStyle.Help, _lang.T("AJUDA", "HELPS")),
            Fit.Hurts => (BadgeStyle.Hint, _lang.T("ATRAPALHA", "HURTS")),
            _ => (BadgeStyle.Bad, _lang.T("IMPOSSÍVEL", "IMPOSSIBLE")),
        };
        badges.Add(new(key, screen, BadgePlace.Tile, style, text));
    }

    void LogRun()
    {
        var text = _run == null ? "sem partida" : $"{_run.Levels.Count} evoluções: " +
            string.Join(", ", _run.Levels.Select(l => $"{l.Key}={l.Value}" + (_run.Specializations.TryGetValue(l.Key, out var s) ? $"[{s}]" : "")));
        if (text == _lastRunLog) return;
        _lastRunLog = text;
        LoggerInstance.Msg("Partida: " + text);
    }

    /// <summary>Uma falha nunca chega ao jogo: a parte afetada some da tela e o erro é registrado uma única vez.</summary>
    void Guard(string where, Action action, Action hide)
    {
        try { action(); }
        catch (Exception e)
        {
            if (_logged.Add(where + e.GetType().Name + e.TargetSite?.Name)) LoggerInstance.Error($"[{where}] {e}");
            try { hide(); } catch { /* já registrado acima */ }
        }
    }
}
