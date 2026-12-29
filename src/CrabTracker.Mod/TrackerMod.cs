using CrabTracker.Core;
using CrabTracker.Mod;
using MelonLoader;
using MelonLoader.Utils;
using UnityEngine;
using UnityEngine.InputSystem;

[assembly: MelonInfo(typeof(TrackerMod), "CrabTracker", "0.8.2", "CrabTracker")]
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
    /// <summary>Durante o jogo, só os objetivos; na escolha de evolução, também as condições e o que ajuda.</summary>
    BoxContent? _content, _fullContent;
    RunState? _run;
    /// <summary>A conquista ainda pode sair (nesta partida, se houver uma). Sem isso, os selos só confundem.</summary>
    bool _open;
    bool _drawn;
    string _lastRunLog = "", _lastBadgeLog = "", _lastSetupLog = "", _lastBoxLog = "";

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
            Guard("estado", RefreshState, () => { _content = _fullContent = null; _run = null; });
        }
        Guard("preparo", () => _setup = _advisor != null && _settings.SelectedAchievementId != null && !_listOpen ? _game.ReadSetup() : null, () => _setup = null);
        // Sem nada a mostrar, desenha mais uma vez: é o que tira da tela o que estava lá.
        var active = _run != null || _content != null || _setup != null || _listOpen;
        if (!active && !_drawn) return;
        _drawn = active;
        Guard("caixa", DrawBox, () => _ui.ShowBox(null, RunBox));
        Guard("cartas", RefreshBadges, () => _ui.ShowBadges(Array.Empty<Badge>()));
    }

    BoxPlace RunBox => new(-_settings.BoxRight, _settings.BoxTop, 96);
    /// <summary>Entre as cartas e a borda da tela, acima dos botões de melhorar e rerrolar.</summary>
    BoxPlace ChoiceBox => RunBox with { Width = 112, Bottom = 173 };
    /// <summary>Na especialização não há esses botões: o limite é o de pular.</summary>
    BoxPlace SpecializationBox => ChoiceBox with { Bottom = 220 };

    void DrawBox()
    {
        if (_listOpen || !_skin.Ready()) { _ui.ShowBox(null, RunBox); return; }
        if (_setup == null)
        {
            var choosing = GameReader.IsChoosing;
            var content = _run != null && _game.BoxFits() ? choosing ? _fullContent : _content : null;
            _ui.ShowBox(content, !choosing ? RunBox : GameReader.IsChoosingSpecialization ? SpecializationBox : ChoiceBox);
            return;
        }
        // Áreas livres de cada tela, em unidades da interface do jogo.
        var place = _setup.Screen switch
        {
            // Acima dos botões, mesmo com "Continuar" na tela, e à esquerda do logotipo.
            SetupScreen.MainMenu => new BoxPlace(4, 4, 150),
            SetupScreen.Pressure => new BoxPlace(-12, 46, 104),
            // Os vistos dos quadros de cima começam logo abaixo.
            SetupScreen.Challenges => new BoxPlace(3, 1, 164, Tight: true),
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
        // Já concluída: as exigências de antes da partida não interessam mais.
        if (a.Unlocked && !menu) return new(a.Title, "", new BoxLine[] { new(LineKind.Success, _lang.T("Conquista concluída!", "Achievement completed!")) });
        if (menu || !_recipes.TryGetValue(id, out var known) || known is { Parts.Count: 0, Setup: null }) lines.Add(new(LineKind.Info, a.Description));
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
        else if (menu) AddCompletion(lines, id);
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
        _rows = new() { new(null, _lang.T("Nenhuma", "None"), _lang.T("Não acompanhar nenhuma conquista.", "Don't track any achievement."), "", "", false, false, false) };
        _rows.AddRange(all.OrderBy(a => a.Unlocked).ThenByDescending(a => _recipes.ContainsKey(a.Id))
            .Select(a => new ListRow(a.Id, a.Title, a.Description, _setupAdvisor?.Where(new(a.Id, "", "", Array.Empty<Part>()) { Modes = a.Modes }) ?? "",
                a.Needed > 1 && !a.Unlocked ? $"{a.Progress}/{a.Needed}" : "", _recipes.ContainsKey(a.Id), a.Unlocked, a.OnSteam)));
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

        var a = _settings.SelectedAchievementId is { } id ? _game.ReadAchievement(id) : null;
        _open = a is { Unlocked: false } && !(_run != null && Tracked is { } t
            && (_setupAdvisor?.WrongMode(t, GameReader.CurrentMode, GameReader.CurrentPressure) != null || _advisor.IsLost(t, _run)));
        _content = a == null ? null : Describe(a, _advisor, false);
        _fullContent = a == null ? null : Describe(a, _advisor, true);
        var log = _run == null || _fullContent == null ? "" : string.Join(" | ", _fullContent.Lines.Where(l => l.Kind != LineKind.Option).Select(l => l.Text));
        if (log != _lastBoxLog && log != "") LoggerInstance.Msg("Card completo: " + log);
        _lastBoxLog = log;
    }

    /// <param name="full">Falso: só os objetivos e avisos urgentes. Verdadeiro: também condições, dicas e o que ajuda.</param>
    BoxContent Describe(AchievementInfo a, Advisor advisor, bool full)
    {
        var lines = new List<BoxLine>();
        if (a.Unlocked && !full) return new(a.Title, "", new BoxLine[] { new(LineKind.Success, _lang.T("Conquista concluída!", "Achievement completed!")) });
        var run = _run ?? EmptyRun;
        var recipe = Current ?? new Recipe(a.Id, a.Title, a.Description, Array.Empty<Part>());
        // As condições só interessam enquanto a conquista ainda pode sair nesta partida.
        var open = !a.Unlocked;
        if (a.Unlocked) lines.Add(new(LineKind.Success, _lang.T("Conquista concluída!", "Achievement completed!")));
        else if (_run != null && Tracked is { } t && _setupAdvisor?.WrongMode(t, GameReader.CurrentMode, GameReader.CurrentPressure) is { } wrong)
        {
            lines.Add(new(LineKind.Warning, wrong));
            open = false;
        }

        string count;
        var progress = a.Needed > 1 && !a.Unlocked ? $"{a.Progress}/{a.Needed}" : "";
        if (recipe.Parts.Count == 0)
        {
            lines.Add(new(LineKind.Info, a.Description));
            count = recipe.Affinity != null && _game.ReadAffinity(recipe.Affinity) is { } points ? $"{points}/{recipe.AffinityGoal}" : progress;
        }
        else
        {
            var status = recipe.Parts.Select(p => (part: p, st: advisor.StatusOf(recipe, run, p))).ToList();
            lines.AddRange(status.Select(x => PartLine(x.part, x.st, run)));
            // Ter a evolução raramente basta: o objetivo entra na lista como mais um item a cumprir.
            var goal = Completion.Of(a.Id) is not { PartsAreAll: true };
            if (goal) lines.Add(new(a.Unlocked ? LineKind.Done : LineKind.Missing, a.Description + (progress == "" ? "" : $" ({progress})")));
            if (advisor.IsLost(recipe, run))
            {
                lines.Add(new(LineKind.Warning, _lang.T("Não dá mais nesta partida", "No longer possible this run")));
                open = false;
            }
            count = $"{status.Count(x => x.st == PartStatus.Done) + (goal && a.Unlocked ? 1 : 0)}/{status.Count + (goal ? 1 : 0)}";
        }
        if (full && open) AddDetails(lines, a.Id, advisor, recipe, run);
        return new(a.Title, count, lines);
    }

    void AddDetails(List<BoxLine> lines, string id, Advisor advisor, Recipe r, RunState run)
    {
        AddCompletion(lines, id);
        if (_lang.Of(r.Tip, r.TipEn) is { } tip) lines.Add(new(LineKind.Info, tip));
        if (r.Parts.Count > 0 && advisor.Blockers(r, run) is { Count: > 0 } avoid) lines.Add(new(LineKind.Warning, _lang.T("Evite: ", "Avoid: ") + Short(avoid)));
        if (advisor.Owned(r, run, Verdict.Hurts) is { Count: > 0 } bad) lines.Add(new(LineKind.Warning, _lang.T("Atrapalham: ", "Hurting: ") + Short(bad)));
        if (advisor.Owned(r, run, Verdict.Helps) is { Count: > 0 } good) lines.Add(new(LineKind.Success, _lang.T("Já ajudam: ", "Already helping: ") + Short(good)));
        if (advisor.Suggestions(r, run) is not { Count: > 0 } more) return;
        lines.Add(new(LineKind.Info, _lang.T("Também ajudam (opcional):", "Also help (optional):")));
        lines.AddRange(more.Select(p => new BoxLine(LineKind.Option, _game.NameOf(p.EvolutionId) + (p.SpecializationId is { } s ? ": " + _game.SpecName(s) : ""))));
    }

    /// <summary>O que falta além do que a descrição diz: a dúvida que ela deixa e se é preciso vencer.</summary>
    void AddCompletion(List<BoxLine> lines, string id)
    {
        if (Completion.Of(id) is not { } c) return;
        if (_lang.Of(c.Note, c.NoteEn) is { } note) lines.Add(new(LineKind.Info, note));
        if (c.When(_lang) is { } when) lines.Add(new(LineKind.Info, when));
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
        if (!_open) { }
        else if (!_listOpen && _setup != null && _setupAdvisor is { } setup && Tracked is { } goal && _skin.Ready())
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
                    Verdict.Hurts => (BadgeStyle.Hurt, _lang.T("ATRAPALHA", "HURTS")),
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
            Fit.Hurts => (BadgeStyle.Hurt, _lang.T("ATRAPALHA", "HURTS")),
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
