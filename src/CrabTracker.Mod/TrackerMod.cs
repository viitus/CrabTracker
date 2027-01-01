using CrabTracker.Core;
using CrabTracker.Mod;
using MelonLoader;
using MelonLoader.Utils;
using UnityEngine;
using UnityEngine.InputSystem;

[assembly: MelonInfo(typeof(TrackerMod), "CrabTracker", "0.9.5", "CrabTracker")]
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
    PairAdvisor? _pairAdvisor;
    SetupView? _setup;
    Lang _lang = Lang.En;
    string _locale = "";
    float _rereadNames = float.MaxValue;

    bool _listOpen;
    /// <summary>AllRows: a lista inteira. Rows: o que aparece, conforme o botão "só as válidas".</summary>
    List<ListRow> _allRows = new(), _rows = new();
    float _nextRefresh = 10f;
    /// <summary>Durante o jogo, só os objetivos; na escolha de evolução, também as condições e o que ajuda.</summary>
    BoxContent? _content, _fullContent;
    RunState? _run;
    /// <summary>As conquistas marcadas, na ordem em que foram escolhidas.</summary>
    List<Track> _tracks = new();
    bool _drawn;
    string _lastRunLog = "", _lastBadgeLog = "", _lastSetupLog = "", _lastBoxLog = "", _lastTrackLog = "";

    public override void OnInitializeMelon()
    {
        _skin = new(LoggerInstance.Msg);
        _game.LiveFailed = LoggerInstance.Error;
        _ui = new(_skin);
        _settings = Settings.Load(SettingsPath);
        _recipes = RecipeStore.Load(Path.Combine(Dir, "recipes.json"), LoggerInstance.Warning)
            .GroupBy(r => r.AchievementId).ToDictionary(g => g.Key, g => g.First());
        LoggerInstance.Msg($"CrabTracker carregado: {_recipes.Count} receitas, acompanhando {(Selected.Count == 0 ? "nada" : string.Join(", ", Selected))}");
    }

    List<string> Selected => _settings.SelectedAchievementIds;

    /// <summary>Open: ainda pode sair (nesta partida, se houver uma). Sem isso, os selos só confundem. Wrong: por que o modo em curso não serve.</summary>
    record Track(AchievementInfo A, Recipe R, bool Open, string? Wrong);

    /// <summary>
    /// Receita da conquista, com os modos em que o jogo diz que ela vale. Pode ter peças, exigências antes
    /// da partida ou as duas; conquista sem receita ganha uma vazia, porque o modo importa para todas.
    /// </summary>
    Recipe RecipeOf(AchievementInfo a) =>
        (_recipes.TryGetValue(a.Id, out var r) ? r : new(a.Id, a.Title, a.Description, Array.Empty<Part>())) with { Modes = a.Modes };

    void ReadTracks()
    {
        _tracks = new();
        foreach (var id in Selected)
        {
            if (_game.ReadAchievement(id) is { } a) _tracks.Add(TrackOf(a));
        }
        var log = string.Join(", ", _tracks.Select(t => $"{t.A.Id} (vale em {t.A.Modes})"));
        if (log != _lastTrackLog) LoggerInstance.Msg("Acompanhando: " + (log == "" ? "nada" : log));
        _lastTrackLog = log;
    }

    /// <summary>Só depois de o catálogo carregar.</summary>
    Track TrackOf(AchievementInfo a)
    {
        var r = RecipeOf(a);
        var wrong = _run == null ? null : _setupAdvisor!.WrongNow(r, GameReader.CurrentMode, GameReader.CurrentPressure, _run);
        return new(a, r, !a.Unlocked && wrong == null && !(_run != null && _advisor!.IsLost(r, _run)), wrong);
    }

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
            Guard("estado", RefreshState, () => { _content = _fullContent = _chosenCard = null; _run = null; _tracks = new(); });
        }
        Guard("preparo", () => _setup = _advisor != null && Selected.Count > 0 && !_listOpen ? _game.ReadSetup() : null, () => _setup = null);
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
    /// <summary>Nos pontos de interesse o lado direito fica livre até embaixo.</summary>
    BoxPlace PoiBox => ChoiceBox with { Bottom = 250 };
    /// <summary>Na pausa, entre o botão de relato e os dados da partida.</summary>
    BoxPlace PauseBox => ChoiceBox with { Top = Math.Max(_settings.BoxTop, 40), Bottom = 184 };

    void DrawBox()
    {
        if (_listOpen || !_skin.Ready()) { _ui.ShowBox(null, RunBox); return; }
        if (_setup == null)
        {
            var screen = _run == null ? RunScreen.Full : _game.ReadRunScreen();
            var free = screen switch
            {
                RunScreen.Evolution => ChoiceBox,
                RunScreen.Specialization => SpecializationBox,
                RunScreen.Poi => PoiBox,
                RunScreen.Paused => PauseBox,
                _ => RunBox,
            };
            if (screen is RunScreen.Full or RunScreen.Playing) { _ui.ShowBox(screen == RunScreen.Full ? null : _content, free); return; }
            // As dicas do jogo abrem no mesmo canto: a caixa curta desce para baixo delas, se couber.
            if (_game.TooltipsBottom(TrackerWindow.ScreenArea(free)) is { } bottom)
                _ui.ShowBox(_content, RunBox with { Top = (float)Math.Ceiling(TrackerWindow.ToUnits(bottom)) + 3, Bottom = free.Bottom, MustFit = true });
            else _ui.ShowBox(_fullContent, free);
            return;
        }
        // Áreas livres de cada tela, em unidades da interface do jogo.
        var place = _setup.Screen switch
        {
            // Acima dos botões e à esquerda do logotipo.
            SetupScreen.MainMenu => new BoxPlace(4, 4, 150, _setup.FreeUntil is { } y ? (float)Math.Floor(TrackerWindow.ToUnits(y)) - 1 : 60),
            SetupScreen.Pressure => new BoxPlace(-12, 46, 104, 230),
            // Os vistos dos quadros de cima começam logo abaixo.
            SetupScreen.Challenges => new BoxPlace(3, 1, 164, Tight: true),
            SetupScreen.Mix => new BoxPlace(149, 98, 182, 190),
            _ => new BoxPlace(-4, 4, 84, 200),
        };
        _ui.ShowBox(DescribeSetup(_setup), place);
    }

    BoxContent? DescribeSetup(SetupView v)
    {
        if (_tracks.Count == 0) return null;
        var several = _tracks.Count > 1;
        BoxContent content;
        // Entre a borda e os quadros dos desafios só cabe uma linha além do nome.
        if (several && v.Screen == SetupScreen.Challenges) content = SetupInOneLine(v);
        else if (!several) content = new(SetupLines(_tracks[0], v, true), v.Screen == SetupScreen.MainMenu ? new(SetupLines(_tracks[0], v, false)) : null);
        else content = new(_tracks.SelectMany(t => SetupLines(t, v, true)).ToList(),
            new(_tracks.SelectMany(t => SetupLines(t, v, false)).ToList(), new(_tracks.Select(Summary).Concat(WorstFit(v) is { } w ? new[] { w.Line with { Text = $"{w.Title}: {w.Line.Text}" } } : Array.Empty<BoxLine>()).ToList())));
        var log = $"{v.Screen}: {string.Join(" | ", content.Lines.Select(l => l.Text))}"
            + (v.GeneticTiles.Count > 0 ? $" (opções: {string.Join(", ", v.GeneticTiles.Select(t => t.Id))})" : "");
        if (log != _lastSetupLog) LoggerInstance.Msg("Preparo " + log);
        _lastSetupLog = log;
        return content;
    }

    string Completed => _lang.T("Conquista concluída!", "Achievement completed!");

    /// <summary>O número do objetivo: ao vivo quando o jogo o guarda; senão, o progresso da própria conquista. Vazio se não há nenhum.</summary>
    string Progress(AchievementInfo a, Recipe? r = null)
    {
        if (a.Unlocked) return "";
        if (_game.ReadLive(a.Id, _lang) is { } live) return live;
        if (r?.Affinity != null && _game.ReadAffinity(r.Affinity) is { } points) return $"{points}/{r.AffinityGoal}";
        return a.Needed > 1 ? $"{a.Progress}/{a.Needed}" : "";
    }

    /// <param name="full">Falso: só a exigência e os avisos sobre a opção na tela.</param>
    List<BoxLine> SetupLines(Track t, SetupView v, bool full)
    {
        var (a, r, _, _) = t;
        var several = _tracks.Count > 1;
        var menu = v.Screen == SetupScreen.MainMenu;
        var lines = new List<BoxLine> { new(LineKind.Head, a.Title, menu ? Progress(a, r) : "") };
        // Já concluída: as exigências de antes da partida não interessam mais.
        if (a.Unlocked && several) return new() { Summary(t) };
        if (a.Unlocked && !menu) return new() { lines[0], new(LineKind.Success, Completed) };
        if (!several && (menu || r is { Parts.Count: 0, Setup: null })) lines.Add(new(LineKind.Info, a.Description));
        var fits = Fits(r, v).Where(f => f.Advice.Fit != Fit.None).ToList();
        // Com várias, a exigência dá lugar ao aviso sobre a opção que está na tela.
        if (!several || full || fits.Count == 0) lines.Add(new(LineKind.Info, _setupAdvisor!.Requirement(r)));
        foreach (var f in fits) AddFit(lines, f.Name, f.Advice);
        if (a.Unlocked) lines.Add(new(LineKind.Success, Completed));
        else if (menu && full) AddCompletion(lines, a.Id);
        if (v.Screen == SetupScreen.Challenges && lines.Count > 2) lines.RemoveRange(1, lines.Count - 2);
        return lines;
    }

    /// <summary>O que está escolhido ou sob o mouse, e se serve para a conquista.</summary>
    IEnumerable<(string Name, FitAdvice Advice)> Fits(Recipe r, SetupView v)
    {
        var advisor = _setupAdvisor!;
        if (v.Pressure is { } p) yield return (_lang.T("Pressão ", "Pressure ") + p, advisor.ForPressure(r, p));
        foreach (var c in v.Challenges) yield return (c.Name, advisor.ForChallenge(r, c));
        var mouse = MousePosition();
        if (v.ChallengeTiles.FirstOrDefault(t => t.Screen.Contains(mouse)) is { } ct) yield return (ct.Info.Name, advisor.ForChallenge(r, ct.Info, ct.Tier, ct.Beaten));
        if (v.GeneticTiles.FirstOrDefault(t => t.Screen.Contains(mouse)) is { } gt) yield return (_game.GeneticName(gt.Id), advisor.ForGenetic(r, gt.Id, v.Splicing));
    }

    /// <summary>Com várias na tela de desafios: o aviso mais grave sobre o quadro sob o mouse ou, sem aviso, os nomes.</summary>
    BoxContent SetupInOneLine(SetupView v)
    {
        if (WorstFit(v) is { } w) return new(new[] { new(LineKind.Head, w.Title), w.Line });
        var head = new BoxLine(LineKind.Head, _lang.T($"{_tracks.Count} conquistas", $"{_tracks.Count} achievements"));
        return new(new[] { head, new(LineKind.Info, string.Join(", ", _tracks.Select(t => t.A.Title))) }, new(new[] { head }));
    }

    /// <summary>O aviso mais grave entre as conquistas que ainda podem sair, e de qual delas ele é.</summary>
    (string Title, BoxLine Line)? WorstFit(SetupView v)
    {
        var open = _tracks.Where(t => t.Open).Select(t =>
        {
            var fits = Fits(t.R, v).ToList();
            return (t.A.Title, Fit: Several.Worst(fits.Select(f => f.Advice.Fit).ToList()) is { } w ? fits[w.Index] : ("", new FitAdvice(Fit.None, "")));
        }).ToList();
        if (Several.Worst(open.Select(x => x.Fit.Item2.Fit).ToList()) is not { } worst) return null;
        var (title, (name, advice)) = open[worst.Index];
        var line = new List<BoxLine>();
        AddFit(line, name, advice);
        return (title + Plus(worst.Others), line[0]);
    }

    static string Plus(int others) => others > 0 ? $" +{others}" : "";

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

    static (bool Pressed, bool Held) LeftButton(Mouse m) => (m.leftButton.wasPressedThisFrame, m.leftButton.isPressed);

    void HandleList()
    {
        var kb = Keyboard.current;
        if (kb != null && kb[Key.F8].wasPressedThisFrame) ToggleList();
        if (!_listOpen || Mouse.current is not { } m) return;
        var mouse = MousePosition();
        _ui.Scroll(m.scroll.ReadValue().y, _rows.Count);
        var (pressed, held) = LeftButton(m);
        // Enquanto arrasta a barra, o mouse não aponta para nenhuma linha.
        if (_ui.Drag(pressed, held, _rows.Count, mouse)) mouse = new(-1, -1);
        if (pressed && _ui.OverFilter(mouse))
        {
            _settings.OnlyValid = !_settings.OnlyValid;
            _settings.Save(SettingsPath);
            FilterRows();
            _ui.OpenList(FirstSelectedRow);
        }
        else if (pressed && _ui.RowIndexAt(_rows.Count, mouse) is >= 0 and var i) Toggle(_rows[i]);
        _ui.ShowList(_rows, Selected, mouse, _settings.OnlyValid, _allRows.Count(Valid));
        ShowCard(_ui.RowIndexAt(_rows.Count, mouse) is >= 0 and var h ? _rows[h].Id : null);
    }

    int FirstSelectedRow => _rows.FindIndex(r => r.Id != null && Selected.Contains(r.Id));

    /// <summary>Ainda não feita, possível agora e sem conflito com as marcadas.</summary>
    static bool Valid(ListRow r) => r.Id != null && !r.Unlocked && r.Wrong == null && r.Clash != Clash.Conflict;

    /// <summary>As marcadas ficam sempre à vista, para poderem ser desmarcadas.</summary>
    void FilterRows() => _rows = _settings.OnlyValid ? _allRows.Where(r => r.Id == null || Selected.Contains(r.Id) || Valid(r)).ToList() : _allRows;

    /// <summary>A conquista cujo card está pronto; nulo refaz o conteúdo.</summary>
    string? _cardId;
    /// <summary>Card: a conquista sob o mouse. ChosenCard: as marcadas.</summary>
    BoxContent? _card, _chosenCard;

    /// <summary>Card completo da conquista sob o mouse na lista. Nulo: o mouse não está em nenhuma.</summary>
    void ShowCard(string? id)
    {
        if (id != null && id != _cardId)
        {
            _card = _advisor != null && _game.ReadAchievement(id) is { } a ? new(DescribeInList(TrackOf(a), _advisor)) : null;
            _cardId = id;
        }
        _ui.ShowCards(_chosenCard, id == null ? null : _card);
    }

    /// <summary>Fora de partida entra também a exigência de pressão, desafio ou genética; numa já concluída não há peças a conferir.</summary>
    List<BoxLine> DescribeInList(Track t, Advisor advisor)
    {
        if (_run != null) return Describe(t, advisor, true);
        var requirement = new BoxLine(LineKind.Info, _setupAdvisor!.Requirement(t.R));
        if (t.A.Unlocked) return new() { new(LineKind.Head, t.A.Title), new(LineKind.Info, t.A.Description), requirement, new(LineKind.Success, Completed) };
        var lines = Describe(t, advisor, true);
        if (t.R.Setup != null) lines.Insert(1, requirement);
        return lines;
    }

    /// <summary>Marca ou desmarca; "Nenhuma" desmarca tudo. O que não cabe junto não entra.</summary>
    void Toggle(ListRow row)
    {
        if (row.Id == null) Selected.Clear();
        else if (!Selected.Remove(row.Id) && row.Clash != Clash.Conflict) Selected.Add(row.Id);
        _settings.Save(SettingsPath);
        _nextRefresh = 0;
        MarkClashes();
    }

    void ToggleList()
    {
        if (_listOpen) { _listOpen = false; _ui.CloseList(); return; }
        if (!_skin.Ready() || _game.ReadAchievements() is not { } all) return;
        _allRows = new() { new(null, _lang.T("Nenhuma", "None"), _lang.T("Não acompanhar nenhuma conquista.", "Don't track any achievement."), "", "", false, false, false) };
        _allRows.AddRange(all.OrderBy(a => a.Unlocked).ThenByDescending(a => _recipes.ContainsKey(a.Id))
            .Select(a => new ListRow(a.Id, a.Title, a.Description, _setupAdvisor?.Where(new(a.Id, "", "", Array.Empty<Part>()) { Modes = a.Modes }) ?? "",
                Progress(a), _recipes.ContainsKey(a.Id), a.Unlocked, a.OnSteam)));
        MarkClashes();
        _listOpen = true;
        _ui.OpenList(FirstSelectedRow);
    }

    /// <summary>Por que a conquista não sai mais na partida em curso; nulo fora de partida, se ela ainda pode sair ou se já saiu.</summary>
    string? WrongInRun(string id)
    {
        if (_run == null || _advisor == null || _game.ReadAchievement(id) is not { Unlocked: false } a) return null;
        var t = TrackOf(a);
        return t.Wrong ?? (t.Open ? null : _lang.T("Não dá mais nesta partida: falta uma peça que não pode mais vir", "No longer possible this run: a piece can't show up anymore"));
    }

    /// <summary>Marca na lista o que não vale na partida em curso, o que depende de algo ainda não liberado e o que não cabe junto das escolhidas. Uma já concluída não disputa a partida.</summary>
    void MarkClashes()
    {
        var chosen = Selected.Select(_game.ReadAchievement).Where(a => a is { Unlocked: false }).Select(a => (a!.Title, Recipe: RecipeOf(a))).ToList();
        var unlocks = _game.ReadUnlocks();
        for (var i = 0; i < _allRows.Count; i++)
        {
            var row = _allRows[i] with { Clash = Clash.None, Reason = "", Wrong = null };
            if (row is { Id: { } x, Unlocked: false })
                row = row with { Wrong = WrongInRun(x) ?? (_game.ReadAchievement(x) is { } info ? _setupAdvisor?.NotYet(RecipeOf(info), unlocks) : null) };
            if (row.Id is { } id)
            {
                if (!row.Unlocked && _pairAdvisor is { } pairs && _game.ReadAchievement(id) is { } a)
                    foreach (var (title, other) in chosen)
                        if (pairs.Between(RecipeOf(a), other) is var c && c.Level > row.Clash)
                            row = row with { Clash = c.Level, Reason = (c.Level == Clash.Conflict ? _lang.T("Conflita com ", "Conflicts with ") : _lang.T("Atenção com ", "Watch out with ")) + $"{title}: {c.Reason}" };
                if (row.Clash != Clash.Conflict && Selected.Count >= Several.Limit && !Selected.Contains(id))
                    row = row with { Clash = Clash.Conflict, Reason = _lang.T($"Já há {Several.Limit} marcadas: desmarque uma para trocar.", $"{Several.Limit} already tracked: remove one to swap.") };
            }
            _allRows[i] = row;
        }
        FilterRows();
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
            _pairAdvisor = new(_game.Catalog, _lang);
            LoggerInstance.Msg($"Catálogo: {_game.Catalog.Count} evoluções");
        }
        _run = _game.ReadRun();
        _cardId = null;
        LogRun();

        ReadTracks();
        _content = _tracks.Count switch
        {
            0 => null,
            1 => Describe(_tracks[0], _advisor, false) is var l ? new(l, new(l.Take(1).ToList())) : null,
            _ => new(_tracks.Select(Summary).ToList()),
        };
        _fullContent = _tracks.Count switch
        {
            0 => null,
            1 => new(Describe(_tracks[0], _advisor, true)),
            _ => DescribeSeveral(_advisor),
        };
        _chosenCard = _tracks.Count == 1 ? new(DescribeInList(_tracks[0], _advisor)) : _fullContent;
        var log = _run == null || _fullContent == null ? "" : string.Join(" | ", _fullContent.Lines.Where(l => l.Kind != LineKind.Option).Select(l => l.Count == "" ? l.Text : $"{l.Text} [{l.Count}]"));
        // Os contadores mudam a toda hora: quando só o número mudou, basta uma linha de vez em quando.
        var now = Time.realtimeSinceStartup;
        if (log == _lastBoxLog || log != "" && WithoutNumbers(log) == WithoutNumbers(_lastBoxLog) && now < _nextBoxLog) return;
        if (log != "") LoggerInstance.Msg("Card completo: " + log);
        _lastBoxLog = log;
        _nextBoxLog = now + 20;
    }

    static string WithoutNumbers(string s) => string.Concat(s.Where(c => !char.IsDigit(c)));
    float _nextBoxLog;

    /// <summary>Uma linha: o nome e o contador, ou o que aconteceu com a conquista.</summary>
    BoxLine Summary(Track t) =>
        t.A.Unlocked ? new(LineKind.HeadDone, t.A.Title, _lang.T("concluída", "done"))
        : t.Wrong != null ? new(LineKind.HeadLost, t.A.Title, _lang.T("não vale", "not valid"))
        : !t.Open ? new(LineKind.HeadLost, t.A.Title, _lang.T("perdida", "lost"))
        : new(LineKind.Head, t.A.Title, Progress(t.A, t.R) is var p && (p != "" || _run == null) ? p : Objectives(t, _advisor!)[0].Count);

    /// <summary>Várias na escolha de evolução: os objetivos de cada uma e, no fim, o que ajuda sem atrapalhar as outras.</summary>
    BoxContent DescribeSeveral(Advisor advisor)
    {
        var run = _run ?? EmptyRun;
        var open = _tracks.Where(t => t.Open).ToList();
        var options = new List<BoxLine>();
        AddOptions(options, Several.Suggestions(advisor, open.Select(t => t.R).ToList(), run));
        BoxContent Join(Func<Track, IEnumerable<BoxLine>> describe, BoxContent? smaller, bool extras = true) => new(_tracks.SelectMany(describe).Concat(extras ? options : new()).ToList(), smaller);
        IEnumerable<BoxLine> Only(Track t, bool path) => t.Open ? Objectives(t, advisor, path) : new() { Summary(t) };
        IEnumerable<BoxLine> Goals(Track t, bool notes)
        {
            if (!t.Open) return new[] { Summary(t) };
            var lines = Objectives(t, advisor, true);
            if (notes && _run == null && t.R.Setup != null) lines.Insert(1, new(LineKind.Info, _setupAdvisor!.Requirement(t.R)));
            if (notes) AddNotes(lines, t);
            AddHarm(lines, advisor, t.R, run);
            return lines;
        }
        // Quando falta espaço, saem primeiro as dicas e os opcionais; o que evitar e o caminho ficam o máximo possível.
        return Join(t => Goals(t, true), Join(t => Goals(t, false), Join(t => Goals(t, false),
            Join(t => Only(t, true), Join(t => Only(t, false), Join(t => new[] { Summary(t) }, null)), extras: false), extras: false)));
    }

    /// <param name="full">Falso: só os objetivos e avisos urgentes. Verdadeiro: também condições, dicas e o que ajuda.</param>
    List<BoxLine> Describe(Track t, Advisor advisor, bool full)
    {
        if (t.A.Unlocked && !full) return new() { new(LineKind.Head, t.A.Title), new(LineKind.Success, Completed) };
        var lines = Objectives(t, advisor, full);
        // As condições só interessam enquanto a conquista ainda pode sair nesta partida.
        if (full && t.Open) AddDetails(lines, t, advisor, _run ?? EmptyRun);
        return lines;
    }

    /// <summary>Nome, contador e o que falta cumprir.</summary>
    /// <param name="path">Mostra também o que pegar antes de cada peça que ainda não pode aparecer.</param>
    List<BoxLine> Objectives(Track t, Advisor advisor, bool path = false)
    {
        var (a, recipe, _, wrong) = t;
        var lines = new List<BoxLine>();
        var run = _run ?? EmptyRun;
        if (a.Unlocked) lines.Add(new(LineKind.Success, Completed));
        else if (wrong != null) lines.Add(new(LineKind.Warning, wrong));

        string count;
        var progress = Progress(a, recipe);
        if (recipe.Parts.Count == 0)
        {
            lines.Add(new(LineKind.Info, a.Description));
            count = progress;
        }
        else
        {
            var status = recipe.Parts.Select(p => (part: p, st: advisor.StatusOf(recipe, run, p))).ToList();
            foreach (var (part, st) in status)
            {
                lines.Add(PartLine(part, st, run));
                if (path && t.Open && advisor.Path(recipe, run, part) is { Count: > 0 } before) lines.Add(new(LineKind.Path, Advisor.Describe(before, _game.NameOf, _lang)));
            }
            // Ter a evolução raramente basta: o objetivo entra na lista como mais um item a cumprir.
            var goal = Completion.Of(a.Id) is not { PartsAreAll: true };
            if (goal) lines.Add(new(a.Unlocked ? LineKind.Done : LineKind.Missing, a.Description + (progress == "" ? "" : $" ({progress})")));
            if (advisor.IsLost(recipe, run)) lines.Add(new(LineKind.Warning, _lang.T("Não dá mais nesta partida", "No longer possible this run")));
            count = $"{status.Count(x => x.st == PartStatus.Done) + (goal && a.Unlocked ? 1 : 0)}/{status.Count + (goal ? 1 : 0)}";
        }
        lines.Insert(0, new(LineKind.Head, a.Title, count));
        return lines;
    }

    void AddDetails(List<BoxLine> lines, Track t, Advisor advisor, RunState run)
    {
        AddNotes(lines, t);
        AddHarm(lines, advisor, t.R, run);
        if (advisor.Owned(t.R, run, Verdict.Helps) is { Count: > 0 } good) lines.Add(new(LineKind.Success, _lang.T("Já ajudam: ", "Already helping: ") + Short(good)));
        AddOptions(lines, advisor.Suggestions(t.R, run));
    }

    void AddNotes(List<BoxLine> lines, Track t)
    {
        AddCompletion(lines, t.A.Id);
        if (_lang.Of(t.R.Tip, t.R.TipEn) is { } tip) lines.Add(new(LineKind.Info, tip));
    }

    void AddHarm(List<BoxLine> lines, Advisor advisor, Recipe r, RunState run)
    {
        if (r.Parts.Count > 0 && advisor.Blockers(r, run) is { Count: > 0 } avoid) lines.Add(new(LineKind.Warning, _lang.T("Evite: ", "Avoid: ") + Short(avoid)));
        if (advisor.Owned(r, run, Verdict.Hurts) is { Count: > 0 } bad) lines.Add(new(LineKind.Warning, _lang.T("Atrapalham: ", "Hurting: ") + Short(bad)));
    }

    void AddOptions(List<BoxLine> lines, IReadOnlyList<Part> more)
    {
        if (more.Count == 0) return;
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
        var open = _tracks.Where(t => t.Open).ToList();
        if (open.Count == 0) { }
        else if (!_listOpen && _setup != null && _setupAdvisor is { } setup && _skin.Ready())
        {
            void AddTile(string key, Rect screen, Func<Recipe, FitAdvice> fit)
            {
                var all = open.Select(t => fit(t.R).Fit).ToList();
                if (Several.Worst(all) is { } w) badges.Add(TileBadge(key, screen, all[w.Index]));
            }
            foreach (var t in _setup.ChallengeTiles) AddTile(t.Info.Id, t.Screen, r => setup.ForChallenge(r, t.Info, t.Tier, t.Beaten));
            foreach (var t in _setup.GeneticTiles) AddTile(t.Id, t.Screen, r => setup.ForGenetic(r, t.Id, _setup.Splicing));
        }
        else if (!_listOpen && _advisor != null && _run != null && _skin.Ready())
        {
            var cards = _game.ReadCards();
            foreach (var c in cards)
            {
                var all = open.Select(t => c.EvolutionId == "" ? new(Verdict.None, null) : c.SpecializationId == null
                    ? _advisor.ForEvolution(t.R, _run, c.EvolutionId, c.Rarity)
                    : _advisor.ForSpecialization(t.R, _run, c.EvolutionId, c.SpecializationId)).ToList();
                var recommended = all.Any(x => x.Verdict is Verdict.Needed or Verdict.Prerequisite or Verdict.Helps);
                for (var i = 0; i < open.Count; i++)
                    if (Stubborn.Wanted(open[i].R)) all[i] = new(Stubborn.For(c.Stubborn, cards.Any(x => x.Stubborn), recommended), null);
                if (Several.Worst(all.Select(x => x.Verdict).ToList()) is { } w)
                    badges.Add(CardBadge(c, open[w.Index], all[w.Index], open.Where((_, i) => all[i].Verdict == all[w.Index].Verdict).Select(t => t.A.Title).ToList()));
            }
        }
        _ui.ShowBadges(badges);
        var log = string.Join("; ", badges.Select(b => $"{b.Key} = {b.Text}"));
        if (log != _lastBadgeLog && log != "") LoggerInstance.Msg("Selos: " + log);
        _lastBadgeLog = log;
    }

    Badge CardBadge(CardView c, Track t, Advice advice, IReadOnlyList<string> titles)
    {
        var target = advice.AffectedEvolutionId is { } id ? _game.NameOf(id) : "";
        // Outra especialização da mesma evolução: o que se perde é a especialização, não a evolução.
        if (c.SpecializationId != null && advice.AffectedEvolutionId == c.EvolutionId
            && t.R.Parts.FirstOrDefault(p => p.EvolutionId == c.EvolutionId)?.SpecializationId is { } wanted) target = _game.SpecName(wanted);
        // Com várias conquistas, importa saber de qual delas é o aviso.
        var several = _tracks.Count > 1;
        var suffix = several ? ": " : "";
        var (style, word) = advice.Verdict switch
        {
            Verdict.Needed => (BadgeStyle.Good, _lang.T("NECESSÁRIA", "NEEDED") + suffix),
            Verdict.Prerequisite => (BadgeStyle.Hint, _lang.T("PRÉ-REQUISITO: ", "PREREQUISITE: ")),
            Verdict.Helps => (BadgeStyle.Help, _lang.T("AJUDA", "HELPS") + suffix),
            Verdict.Hurts => (BadgeStyle.Hurt, _lang.T("ATRAPALHA", "HURTS") + suffix),
            _ => (BadgeStyle.Bad, _lang.T("BLOQUEIA", "BLOCKS") + (several ? ": " : " ")),
        };
        var texts = several ? Several.Names(titles).Select(n => word + n).ToArray()
            : new[] { advice.Verdict is Verdict.Prerequisite or Verdict.Blocks ? word + target : word };
        return new($"{c.EvolutionId}[{c.SpecializationId}]", c.Screen, c.SpecializationId == null ? BadgePlace.CardBottom : BadgePlace.CardTop, style, texts);
    }

    Badge TileBadge(string key, Rect screen, Fit fit)
    {
        var (style, text) = fit switch
        {
            Fit.Required => (BadgeStyle.Good, _lang.T("NECESSÁRIO", "NEEDED")),
            Fit.Helps => (BadgeStyle.Help, _lang.T("AJUDA", "HELPS")),
            Fit.Hurts => (BadgeStyle.Hurt, _lang.T("ATRAPALHA", "HURTS")),
            _ => (BadgeStyle.Bad, _lang.T("IMPOSSÍVEL", "IMPOSSIBLE")),
        };
        return new(key, screen, BadgePlace.Tile, style, text);
    }

    void LogRun()
    {
        var text = _run == null ? "sem partida" : $"{_run.Levels.Count} evoluções: " +
            string.Join(", ", _run.Levels.Select(l => $"{l.Key}={l.Value}" + (_run.Specializations.TryGetValue(l.Key, out var s) ? $"[{s}]" : ""))) + (_run.Genetics is { Count: > 0 } g ? $" | genéticas: {string.Join(", ", g)}" : "")
            + (_run.StubbornMisses > 0 ? $" | sem a escolha de Teimoso: {_run.StubbornMisses}" : "");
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
