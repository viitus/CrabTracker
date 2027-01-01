using CrabTracker.Core;
using Il2CppTMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CrabTracker.Mod;

/// <summary>Head: nome de uma conquista, com o contador à direita. HeadDone e HeadLost: já concluída ou perdida nesta partida.</summary>
enum LineKind { Head, HeadDone, HeadLost, Done, Missing, Lost, Locked, Info, Warning, Success, Option, Path }
record BoxLine(LineKind Kind, string Text, string Count = "");
/// <summary>Smaller: versão mais curta, usada quando esta não cabe no lugar.</summary>
record BoxContent(IReadOnlyList<BoxLine> Lines, BoxContent? Smaller = null);
/// <summary>Clash e Reason: se a conquista cabe na mesma partida das que já estão marcadas. Wrong: por que ela não sai agora, na partida em curso ou por falta de algo a liberar.</summary>
record ListRow(string? Id, string Title, string Description, string Where, string Count, bool Star, bool Unlocked, bool OnSteam,
    Clash Clash = Clash.None, string Reason = "", string? Wrong = null);
enum BadgeStyle { Good, Hint, Help, Hurt, Bad }
/// <summary>Onde o selo encosta: borda de baixo da carta, borda de cima da especialização ou topo de um quadro pequeno.</summary>
enum BadgePlace { CardBottom, CardTop, Tile }
/// <summary>Texts: do mais completo ao mais curto; aparece o primeiro que cabe.</summary>
record Badge(string Key, Rect Screen, BadgePlace Place, BadgeStyle Style, params string[] Texts)
{
    public string Text => Texts[0];
}
/// <summary>Left negativo conta a partir da borda direita da tela. Bottom: até onde a lista opcional pode descer. Tight: sem folga entre as linhas e a borda.
/// MustFit: some se nem a versão mais curta couber.</summary>
record BoxPlace(float Left, float Top, float Width, float Bottom = 270, bool Tight = false, bool MustFit = false);

/// <summary>
/// Desenha a caixa, a lista e os selos com os recursos do jogo. Não decide nada sobre a partida.
/// Medidas em unidades da interface do jogo: tela de 480 x 270, a partir do canto superior esquerdo.
/// </summary>
class TrackerWindow
{
    const int Rows = 7, RowStep = 20;
    const float ListW = 211, ListH = 240, Pad = 5, RowsY = 49, FilterY = 30, FilterH = 15;

    readonly GameSkin _skin;
    GameObject? _hudRoot, _listRoot, _box, _panel, _card, _chosen;
    readonly List<GameObject> _badgeObjects = new();
    bool _boxFits;
    string _boxKey = "", _badgeKey = "", _listKey = "", _cardKey = "", _chosenKey = "";
    int _scroll;
    /// <summary>Ponto da alça que o mouse segura; nulo quando não está arrastando.</summary>
    float? _grab;
    public Lang Lang { get; set; } = Lang.En;

    public TrackerWindow(GameSkin skin) => _skin = skin;

    static float K => Math.Min(Screen.width / 480f, Screen.height / 270f);
    static float W => Screen.width / K;
    static float H => Screen.height / K;
    public static float ToUnits(float pixels) => pixels / K;
    /// <summary>Área que a caixa pode ocupar nesse lugar, em pixels.</summary>
    public static Rect ScreenArea(BoxPlace p) => new((p.Left < 0 ? W + p.Left - p.Width : p.Left) * K, p.Top * K, p.Width * K, (p.Bottom - p.Top) * K);

    // ---------- caixa ----------
    public void ShowBox(BoxContent? c, BoxPlace place)
    {
        if (c == null) { if (_box != null) _box.SetActive(false); return; }
        var key = $"{_skin.Version}|{place}|{W}|{string.Join("|", c.Lines)}";
        if (_box != null && key == _boxKey) { _box.SetActive(_boxFits); return; }
        _boxKey = key;
        bool fits;
        while (!(fits = DrawBox(c, place)) && c.Smaller != null) c = c.Smaller;
        _boxFits = fits || !place.MustFit;
        _box!.SetActive(_boxFits);
    }

    /// <summary>Falso se o conteúdo passou do limite do lugar.</summary>
    bool DrawBox(BoxContent c, BoxPlace place) => Draw(c, place, HudRoot(), ref _box);

    bool Draw(BoxContent c, BoxPlace place, Transform parent, ref GameObject? box)
    {
        Destroy(ref box);
        var img = NewImage(parent, "Caixa", "tooltip_box_taller", place.Left < 0 ? W + place.Left - place.Width : place.Left, place.Top, place.Width, 20);
        box = img.gameObject;
        var root = box.transform;
        var inner = place.Width - 2 * Pad;
        float y = Pad;
        bool fits = true, anyOption = false;
        for (var i = 0; i < c.Lines.Count; i++)
        {
            var l = c.Lines[i];
            if (l.Kind is LineKind.Head or LineKind.HeadDone or LineKind.HeadLost)
            {
                // Uma folga separa os objetivos de uma conquista do nome da seguinte.
                if (i > 0 && c.Lines[i - 1].Kind > LineKind.HeadLost) y += 2;
                DrawHead(root, l, y - 1, inner);
                y += place.Tight ? 8 : 10;
                continue;
            }
            var (icon, color) = l.Kind switch
            {
                LineKind.Done => ("check_icon", GameSkin.Good),
                LineKind.Missing => ("locked_box", GameSkin.Ink),
                LineKind.Lost => ("x_on_top_box", GameSkin.Bad),
                LineKind.Locked => ("mini_lock_icon", GameSkin.Soft),
                LineKind.Option => ("star_icon_big", GameSkin.Ink),
                LineKind.Warning => (null, GameSkin.Bad),
                LineKind.Success => (null, GameSkin.Good),
                LineKind.Path => (null, GameSkin.Soft),
                _ => ((string?)null, GameSkin.Ink),
            };
            // O caminho fica recuado, alinhado com o nome da peça a que pertence.
            var x = icon == null && l.Kind != LineKind.Path ? Pad : Pad + 8;
            var t = NewText(root, l.Text, 7, color, x, y, place.Width - Pad - x, 8, wrap: true);
            if (l.Kind == LineKind.Lost) t.fontStyle = FontStyles.Strikethrough;
            var h = Math.Max(8, (float)Math.Ceiling(t.GetPreferredValues(t.text, place.Width - Pad - x, 0).y));
            t.rectTransform.sizeDelta = new(place.Width - Pad - x, h);
            // A lista opcional vem por último: o que não cabe vira "e mais N".
            var reserve = i < c.Lines.Count - 1 ? 8 : 0;
            if (l.Kind == LineKind.Option && place.Top + y + h + reserve + Pad + 1 > place.Bottom)
            {
                fits = anyOption;
                t.text = Lang.T($"e mais {c.Lines.Count - i}", $"and {c.Lines.Count - i} more");
                t.color = GameSkin.Soft;
                t.rectTransform.sizeDelta = new(place.Width - Pad - x, 8);
                y += 8;
                break;
            }
            if (icon != null) NewIcon(root, icon, Pad, y + 1, 6);
            anyOption |= l.Kind == LineKind.Option;
            y += h;
        }
        var height = y + Pad + (place.Tight ? 0 : 1);
        img.rectTransform.sizeDelta = new(place.Width, height);
        return fits && place.Top + height <= place.Bottom;
    }

    void DrawHead(Transform root, BoxLine l, float y, float inner)
    {
        var state = l.Kind switch { LineKind.HeadDone => GameSkin.Good, LineKind.HeadLost => GameSkin.Bad, _ => (Color?)null };
        var countW = 0f;
        if (l.Count != "")
        {
            // Largura medida: "1/3" e "48862/50000" ocupam espaços bem diferentes.
            var n = NewText(root, l.Count, 8, state ?? GameSkin.Soft, Pad, y, inner, 10, align: TextAlignmentOptions.TopRight);
            countW = Math.Min(inner / 2, (float)Math.Ceiling(n.GetPreferredValues(n.text).x) + 1);
            Place(n.rectTransform, root, Pad + inner - countW, y, countW, 10);
            countW += 2;
        }
        NewText(root, l.Text, 8, state ?? GameSkin.Ink, Pad, y, inner - countW, 10, bold: true);
    }

    // ---------- selos ----------
    public void ShowBadges(IReadOnlyList<Badge> badges)
    {
        var key = $"{_skin.Version}|" + string.Join("|", badges.Select(b => $"{b.Key}{b.Style}{b.Text}"));
        if (key != _badgeKey || _badgeObjects.Any(o => o == null))
        {
            _badgeKey = key;
            foreach (var o in _badgeObjects) if (o != null) Object.Destroy(o);
            _badgeObjects.Clear();
            foreach (var b in badges) _badgeObjects.Add(NewBadge(b));
        }
        for (var i = 0; i < badges.Count; i++)
        {
            var rt = _badgeObjects[i].GetComponent<RectTransform>();
            var card = badges[i].Screen;
            var (dx, top) = badges[i].Place switch
            {
                BadgePlace.CardBottom => (16f, card.yMax / K - 8),
                BadgePlace.CardTop => (18f, card.yMin / K - 1),
                _ => (0f, card.yMin / K - 3),
            };
            rt.anchoredPosition = new((float)Math.Round(card.center.x / K + dx - rt.sizeDelta.x / 2), -(float)Math.Round(top));
        }
    }

    GameObject NewBadge(Badge b)
    {
        var (sprite, icon) = b.Style switch
        {
            BadgeStyle.Good => ("etiquette_rarity_box_common", (string?)"check_icon"),
            BadgeStyle.Hint => ("etiquette_rarity_box_legendary", "star_icon_big"),
            BadgeStyle.Help => ("etiquette_rarity_box_rare", null),
            BadgeStyle.Hurt => ("etiquette_rarity_box_legendary", null),
            _ => ("etiquette_rarity_box_boss", "x_on_top_box"),
        };
        // Nos quadros pequenos não cabe ícone: só a palavra.
        var tile = b.Place == BadgePlace.Tile;
        float size = tile ? 6 : 8, h = tile ? 8 : 10, x = tile ? 3 : icon == null ? 4 : 12;
        var img = NewImage(HudRoot(), "Selo", sprite, 0, 0, 40, h);
        // Laranja claro: a etiqueta laranja do jogo já é a de BLOQUEIA e IMPOSSÍVEL.
        if (b.Style == BadgeStyle.Hurt) img.color *= GameSkin.HurtTint;
        var t = NewText(img.transform, b.Text, size, GameSkin.Ink, x, 0, 100, h, align: TextAlignmentOptions.Left);
        // A carta de evolução tem 194 de largura e a de especialização, 175; a etiqueta fica deslocada do centro.
        float Width(string s) => (float)Math.Ceiling(t.GetPreferredValues(s).x);
        float max = (b.Place == BadgePlace.CardBottom ? 154 : 130) - x;
        t.text = b.Texts.FirstOrDefault(s => Width(s) <= max) ?? b.Texts[^1];
        var w = Math.Min(max, Width(t.text));
        t.rectTransform.sizeDelta = new(w + 1, h);
        img.rectTransform.sizeDelta = new(x + w + 4, h);
        if (!tile && icon != null) NewIcon(img.transform, icon, 2, 1, 8);
        return img.gameObject;
    }

    // ---------- lista ----------
    public void OpenList(int selectedIndex)
    {
        _scroll = Math.Max(0, selectedIndex - Rows / 2);
        _listKey = "";
        _grab = null;
        ListRoot().SetActive(true);
    }

    public void CloseList() { ShowCards(null, null); if (_listRoot != null) _listRoot.SetActive(false); }

    /// <summary>Dos dois lados da lista, na mesma altura dela.</summary>
    static BoxPlace CardPlace => new(PanelX + ListW + 6, PanelY, 112, PanelY + ListH);
    static BoxPlace ChosenPlace => CardPlace with { Left = PanelX - 6 - 112 };

    /// <summary>À esquerda, as conquistas marcadas; à direita, a que está sob o mouse. Nulo tira da tela.</summary>
    public void ShowCards(BoxContent? chosen, BoxContent? hovered)
    {
        ShowCard(chosen, ChosenPlace, ref _chosen, ref _chosenKey);
        ShowCard(hovered, CardPlace, ref _card, ref _cardKey);
    }

    void ShowCard(BoxContent? c, BoxPlace place, ref GameObject? card, ref string lastKey)
    {
        if (c == null) { Destroy(ref card); return; }
        var key = $"{_skin.Version}|{place}|{string.Join("|", c.Lines)}";
        if (card != null && key == lastKey) return;
        lastKey = key;
        while (!Draw(c, place, ListRoot().transform, ref card) && c.Smaller != null) c = c.Smaller;
    }

    public void Scroll(float delta, int count)
    {
        if (delta != 0) _scroll -= Math.Sign(delta) * 2;
        _scroll = Math.Clamp(_scroll, 0, Math.Max(0, count - Rows));
    }

    const float BarX = 193, BarY = RowsY;
    static ScrollBar Bar(int count) => new(Rows * RowStep - 2, Rows, count);

    /// <summary>Arrasta a barra de rolagem. Verdadeiro enquanto o mouse a segura, mesmo que ele saia de cima dela.</summary>
    public bool Drag(bool pressed, bool held, int count, Vector2 mousePx)
    {
        float x = mousePx.x / K - PanelX - BarX, y = mousePx.y / K - PanelY - BarY;
        if (!held || count <= Rows) _grab = null;
        // Um pouco mais larga que o desenho, para ser fácil de pegar.
        else if (pressed && x >= -2 && x <= 13 && y >= 0 && y <= Bar(count).Track) _grab = Bar(count).GrabAt(y, _scroll);
        if (_grab is not { } grab) return false;
        _scroll = Bar(count).ScrollAt(y - grab);
        return true;
    }

    /// <param name="valid">Quantas conquistas dá para fazer e marcar agora.</param>
    public void ShowList(IReadOnlyList<ListRow> rows, IReadOnlyList<string> selected, Vector2 mousePx, bool onlyValid, int valid)
    {
        var hover = RowIndexAt(rows.Count, mousePx);
        var overFilter = OverFilter(mousePx);
        var key = $"{_skin.Version}|{Lang}|{_scroll}|{hover}|{overFilter}|{onlyValid}|{valid}|{rows.Count}|{string.Join(",", selected)}|{Screen.width}x{Screen.height}";
        if (_panel != null && key == _listKey) return;
        _listKey = key;
        Destroy(ref _panel);

        var panel = NewImage(ListRoot().transform, "Painel", "settings_main_box", PanelX, PanelY, ListW, ListH);
        _panel = panel.gameObject;
        var p = panel.transform;
        NewText(p, Lang.T($"Conquistas acompanhadas: {selected.Count}/{Several.Limit}", $"Tracked achievements: {selected.Count}/{Several.Limit}"), 14, GameSkin.Ink, 10, 8, ListW - 20, 18, bold: true, align: TextAlignmentOptions.Center);
        NewImage(p, "Filtro", onlyValid ? "boxes" : overFilter ? "boxes_hovered" : "boxes_empty", 10, FilterY, 191, FilterH);
        NewIcon(p, onlyValid ? "check_icon" : "locked_box", 14, FilterY + 3, 9);
        NewText(p, Lang.T("Mostrar só as válidas", "Show only valid ones"), 10, GameSkin.Ink, 27, FilterY, 130, FilterH, align: TextAlignmentOptions.Left);
        NewText(p, valid.ToString(), 10, GameSkin.Value, 157, FilterY, 40, FilterH, align: TextAlignmentOptions.Right);
        for (var i = 0; i < Rows && i + _scroll < rows.Count; i++)
        {
            var index = i + _scroll;
            var row = rows[index];
            var y = RowsY + i * RowStep;
            var chosen = row.Id == null ? selected.Count == 0 : selected.Contains(row.Id);
            var bg = chosen ? "boxes" : index == hover ? "boxes_hovered" : "boxes_empty";
            var line = NewImage(p, "Linha", bg, 10, y, 180, 18);
            // Não cabe na mesma partida das marcadas, ou não vale na que está em curso: fica apagada.
            var blocked = !chosen && (row.Clash == Clash.Conflict || row.Wrong != null);
            if (blocked) line.color *= GameSkin.BlockedTint;
            if (row.Unlocked) NewIcon(p, "check_icon", 13, y + 4, 10);
            else if (row.Star) NewIcon(p, "star_icon_big", 13, y + 4, 10);
            NewText(p, row.Title, 12, blocked ? GameSkin.Faded : row.Unlocked ? GameSkin.Value : GameSkin.Ink, 27, y, row.OnSteam ? 93 : 110, 18, align: TextAlignmentOptions.Left);
            if (row.OnSteam) NewIcon(p, GameSkin.Trophy, 122, y + 4, 11);
            NewText(p, row.Count, 12, GameSkin.Value, 138, y, 48, 18, align: TextAlignmentOptions.Right);
        }
        if (rows.Count > Rows)
        {
            var bar = Bar(rows.Count);
            NewImage(p, "Trilho", "slider_bar_box", BarX, BarY, 10, bar.Track);
            NewImage(p, "Alca", "slider_bar", BarX + 1, BarY + bar.TopOf(_scroll), 8, bar.Handle);
        }
        // Nenhuma válida e nenhuma marcada: sobra só a linha "Nenhuma", e sem explicação pareceria defeito.
        if (onlyValid && rows.Count <= 1)
            NewText(p, Lang.T("Nenhuma conquista que falta pode ser feita agora.", "None of your missing achievements can be done right now."), 10, GameSkin.Soft, 20, RowsY + 2 * RowStep, 160, 40, wrap: true, align: TextAlignmentOptions.Top);
        var shown = overFilter ? null : hover >= 0 ? rows[hover] : rows.FirstOrDefault(r => r.Id == selected.FirstOrDefault());
        NewText(p, overFilter ? Lang.T("Esconde as já feitas, as que conflitam com as marcadas e as que não dá para fazer agora.", "Hides the ones already done, in conflict with the tracked ones or not possible right now.") : shown?.Description ?? "", 9, GameSkin.Soft, 12, 189, ListW - 24, 28, wrap: true);
        // O conflito vem primeiro porque impede marcar; a que só não vale agora ainda pode ser marcada para a próxima.
        var why = shown is { Clash: Clash.Conflict } ? shown.Reason
            : shown?.Wrong is { } wrong ? wrong + (selected.Contains(shown.Id!) ? "." : Lang.T(". Dá para marcar mesmo assim.", ". You can still track it."))
            : shown?.Reason ?? "";
        if (why != "")
        {
            NewText(p, why, 8, GameSkin.Bad, 12, 217, ListW - 24, 18, wrap: true);
            return;
        }
        NewText(p, shown?.Where ?? "", 8, GameSkin.Value, 12, 217, ListW - 24, 9);
        NewText(p, Lang.T("Clique marca ou desmarca, F8 fecha. Estrela: tem avisos. Troféu: na Steam.", "Click to add or remove, F8 closes. Star: has advice. Trophy: on Steam."), 7, GameSkin.Ink, 12, 226, ListW - 24, 9);
    }

    public bool OverFilter(Vector2 mousePx)
    {
        float x = mousePx.x / K - PanelX - 10, y = mousePx.y / K - PanelY - FilterY;
        return x >= 0 && x <= 191 && y >= 0 && y <= FilterH;
    }

    /// <summary>Linha sob o mouse (pixels, origem no topo), ou -1.</summary>
    public int RowIndexAt(int count, Vector2 mousePx)
    {
        float x = mousePx.x / K - PanelX - 10, y = mousePx.y / K - PanelY - RowsY;
        if (x < 0 || x > 180 || y < 0) return -1;
        var i = (int)(y / RowStep);
        return i < Rows && y % RowStep <= 18 && i + _scroll < count ? i + _scroll : -1;
    }

    static float PanelX => (float)Math.Round((W - ListW) / 2);
    static float PanelY => (float)Math.Round((H - ListH) / 2);

    // ---------- montagem ----------
    Transform HudRoot()
    {
        if (_hudRoot == null) _hudRoot = NewCanvas("CrabTrackerHud", 500);
        return _hudRoot.transform;
    }

    /// <summary>O fundo escuro também segura os cliques, para não acionar botões do jogo atrás da lista.</summary>
    GameObject ListRoot()
    {
        if (_listRoot != null) return _listRoot;
        _listRoot = NewCanvas("CrabTrackerLista", 32000);
        _listRoot.AddComponent<GraphicRaycaster>();
        var go = new GameObject("Fundo");
        go.transform.SetParent(_listRoot.transform, false);
        var img = go.AddComponent<Image>();
        img.color = new(0, 0, 0, 0.8f);
        var rt = img.rectTransform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        return _listRoot;
    }

    static GameObject NewCanvas(string name, int order)
    {
        var go = new GameObject(name);
        Object.DontDestroyOnLoad(go);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = order;
        canvas.pixelPerfect = true;
        // Texto TMP precisa destes canais no canvas.
        canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new(480, 270);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        return go;
    }

    static RectTransform Place(RectTransform rt, Transform parent, float x, float y, float w, float h)
    {
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new(0, 1);
        rt.anchoredPosition = new(x, -y);
        rt.sizeDelta = new(w, h);
        return rt;
    }

    Image NewImage(Transform parent, string name, string sprite, float x, float y, float w, float h)
    {
        var img = new GameObject(name).AddComponent<Image>();
        Place(img.rectTransform, parent, x, y, w, h);
        img.raycastTarget = false;
        var s = _skin.Sprite(sprite);
        img.sprite = s;
        img.color = s == null ? GameSkin.Fallback(sprite) : Color.white;
        if (s != null && s.border != Vector4.zero) img.type = Image.Type.Sliced;
        return img;
    }

    void NewIcon(Transform parent, string sprite, float x, float y, float size)
    {
        var img = NewImage(parent, sprite, sprite, x, y, size, size);
        img.type = Image.Type.Simple;
        img.preserveAspect = true;
    }

    TextMeshProUGUI NewText(Transform parent, string text, float size, Color color, float x, float y, float w, float h,
        bool bold = false, bool wrap = false, TextAlignmentOptions align = TextAlignmentOptions.TopLeft)
    {
        var t = new GameObject("Texto").AddComponent<TextMeshProUGUI>();
        Place(t.rectTransform, parent, x, y, w, h);
        t.font = _skin.Font;
        t.text = GameText.Clean(text);
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.raycastTarget = false;
        t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        t.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Truncate;
        if (!wrap) { t.enableAutoSizing = true; t.fontSizeMin = Math.Min(6, size); t.fontSizeMax = size; }
        return t;
    }

    static void Destroy(ref GameObject? o)
    {
        if (o != null) { o.SetActive(false); Object.Destroy(o); }
        o = null;
    }
}
