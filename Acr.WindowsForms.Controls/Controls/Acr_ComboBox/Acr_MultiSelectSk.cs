using System.Collections;
using System.Collections.ObjectModel;
using System.ComponentModel;
using Acr.WindowsForms.Controls.Themes;
using SkiaSharp;
using SkiaSharp.Views.Desktop;

namespace Acr.WindowsForms.Controls.Controls.Acr_Combobox;

/// <summary>
/// Seletor múltiplo desenhado com SkiaSharp. Campo resumido + lista suspensa própria,
/// com cores vindas de <see cref="Theme"/> (Light/Dark) e escala automática por DPI.
/// Requer o pacote NuGet SkiaSharp.Views.WindowsForms.
/// </summary>
[DefaultEvent(nameof(SelectionChanged))]
[DefaultProperty(nameof(Placeholder))]
public sealed class Acr_MultiSelectSk : SKControl, IMessageFilter
{
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_LBUTTONDOWN = 0x0201;
    private const int WM_RBUTTONDOWN = 0x0204;
    private const int WM_MBUTTONDOWN = 0x0207;
    private const int WM_NCLBUTTONDOWN = 0x00A1;
    private const int WM_NCRBUTTONDOWN = 0x00A4;

    private readonly ItemCollection _items;
    private readonly HashSet<object> _checked = [];
    private readonly DropDownPanel _popup;
    private readonly ToolStripControlHost _host;
    private readonly ToolStripDropDown _dropDown;

    private SKTypeface? _typeface;
    private SKFont? _skFont;
    private Form? _form;

    private object? _dataSource;
    private string _displayMember = string.Empty;
    private string _valueMember = string.Empty;
    private string _placeholder = "Selecione uma ou mais opções";
    private string _popupTitle = "OPÇÕES";
    private int _itemHeight = 38;
    private int _cornerRadius = -1; // -1 = usa Theme.BorderRadius
    private int _maxDropDownItems = 7;
    private bool _filterInstalled;
    private bool _loading;
    private bool _hovered;

    public Acr_MultiSelectSk()
    {
        // O canvas do SKControl tem o tamanho do controle em pixels; a escala de DPI é feita por nós.
        SetStyle(ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
        TabStop = true;
        Cursor = Cursors.Hand;
        Font = new Font("Segoe UI", 9.5f);
        Size = new Size(260, 42);
        MinimumSize = new Size(120, 38);

        _items = new ItemCollection(this);
        _popup = new DropDownPanel(this);
        _host = new ToolStripControlHost(_popup)
        {
            AutoSize = false,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        _dropDown = new ToolStripDropDown
        {
            AutoClose = false,
            AutoSize = false,
            Padding = Padding.Empty,
            Margin = Padding.Empty,
            DropShadowEnabled = true,
            Renderer = new FlatRenderer()
        };
        _dropDown.Items.Add(_host);
        _dropDown.Opened += (_, _) => Invalidate();
        _dropDown.Closed += (_, _) =>
        {
            RemoveMessageFilter();
            UnhookForm();
            Invalidate();
        };

        Theme.Changed += OnThemeChanged;
    }

    /// <summary>Disparado quando a seleção marcada muda.</summary>
    public event EventHandler? SelectionChanged;

    // ───────────────────────── API pública ─────────────────────────

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public IList<object> Items => _items;

    [DefaultValue(null)]
    [AttributeProvider(typeof(IListSource))]
    public object? DataSource
    {
        get => _dataSource;
        set
        {
            var hadSelection = _checked.Count > 0;
            _dataSource = value;
            _checked.Clear();

            _loading = true;
            try
            {
                _items.Clear();
                var source = value is IListSource ls ? ls.GetList() : value;
                if (source is IEnumerable list and not string)
                    foreach (var item in list)
                        if (item is not null) _items.Add(item);
            }
            finally { _loading = false; }

            Invalidate();
            _popup.Invalidate();
            if (hadSelection) SelectionChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    [DefaultValue("")]
    public string DisplayMember
    {
        get => _displayMember;
        set { _displayMember = value ?? string.Empty; Invalidate(); _popup.Invalidate(); }
    }

    [DefaultValue("")]
    public string ValueMember
    {
        get => _valueMember;
        set => _valueMember = value ?? string.Empty;
    }

    [Browsable(false)]
    public IReadOnlyList<object?> SelectedValues =>
        _items.Where(_checked.Contains).Select(GetValue).ToArray();

    [Browsable(false)]
    public IReadOnlyList<object> SelectedItems => _items.Where(_checked.Contains).ToArray();

    [Browsable(false)]
    public bool IsDroppedDown => _dropDown.Visible;

    [DefaultValue("Selecione uma ou mais opções")]
    public string Placeholder
    {
        get => _placeholder;
        set { _placeholder = value ?? string.Empty; Invalidate(); }
    }

    [DefaultValue("OPÇÕES")]
    public string PopupTitle
    {
        get => _popupTitle;
        set { _popupTitle = value ?? string.Empty; _popup.Invalidate(); }
    }

    [DefaultValue(38)]
    public int ItemHeight
    {
        get => _itemHeight;
        set { _itemHeight = Math.Max(24, value); _popup.Invalidate(); }
    }

    [DefaultValue(7)]
    public int MaxDropDownItems
    {
        get => _maxDropDownItems;
        set => _maxDropDownItems = Math.Max(1, value);
    }

    /// <summary>Raio dos cantos do campo. -1 usa <see cref="Theme.BorderRadius"/>.</summary>
    [DefaultValue(-1)]
    public int CornerRadius
    {
        get => _cornerRadius;
        set { _cornerRadius = Math.Max(-1, value); Invalidate(); }
    }

    public void ClearSelection()
    {
        if (_checked.Count == 0) return;
        _checked.Clear();
        RaiseSelectionChanged();
    }

    public void SetSelectedValues(IEnumerable<object?> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var wanted = new HashSet<object?>(values);
        var next = _items.Where(i => wanted.Contains(GetValue(i))).ToHashSet();
        if (next.SetEquals(_checked)) return;
        _checked.Clear();
        _checked.UnionWith(next);
        RaiseSelectionChanged();
    }

    public void OpenDropDown()
    {
        if (!Enabled || !IsHandleCreated || _dropDown.Visible) return;

        var scale = Scale;
        var rows = Math.Clamp(_items.Count, 1, _maxDropDownItems);
        var widthPx = Math.Max(Width, (int)Math.Round(220 * scale));
        var heightPx = (int)Math.Ceiling((DropDownPanel.HeaderH + DropDownPanel.FooterH + rows * _itemHeight) * scale);

        _popup.Size = new Size(widthPx, heightPx);
        _host.Size = _popup.Size;
        _dropDown.Size = _popup.Size;
        _popup.Reset();

        // Abre para cima se não couber embaixo; empurra para a esquerda se passar da tela.
        var work = Screen.FromControl(this).WorkingArea;
        var below = PointToScreen(new Point(0, Height));
        var above = PointToScreen(Point.Empty);
        var openUp = below.Y + heightPx > work.Bottom && above.Y - heightPx >= work.Top;
        var x = Math.Min(0, work.Right - (below.X + widthPx));
        var location = new Point(x, openUp ? -heightPx : Height);

        HookForm();
        InstallMessageFilter();
        _dropDown.Show(this, location);
    }

    public void CloseDropDown()
    {
        if (_dropDown.Visible) _dropDown.Close();
    }

    // ───────────────────────── Pintura do campo ─────────────────────────

    private float Scale => DeviceDpi / 96f;
    private int EffectiveRadius => _cornerRadius >= 0 ? _cornerRadius : Theme.BorderRadius;

    private bool InDesigner =>
        DesignMode || LicenseManager.UsageMode == LicenseUsageMode.Designtime;

    // No designer o Skia nativo costuma não carregar (processo separado), então desenhamos
    // uma prévia simples em GDI+. Em tempo de execução vale sempre a pintura Skia.
    protected override void OnPaint(PaintEventArgs e)
    {
        if (!InDesigner) { base.OnPaint(e); return; }

        var pal = Theme.Colors;
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

        var parentBack = Parent?.BackColor ?? Color.Empty;
        g.Clear(parentBack.A == 0 ? pal.Background : parentBack);

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        var d = Math.Max(1, Math.Min(EffectiveRadius * 2, Math.Min(rect.Width, rect.Height)));
        using var path = new System.Drawing.Drawing2D.GraphicsPath();
        path.AddArc(rect.X, rect.Y, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();

        using (var fill = new SolidBrush(pal.Surface)) g.FillPath(fill, path);
        using (var pen = new Pen(pal.Border)) g.DrawPath(pen, path);

        TextRenderer.DrawText(g, _placeholder, Font,
            new Rectangle(14, 1, Math.Max(0, Width - 54), Height - 2), pal.TextMuted,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

        var cx = Width - 20;
        var cy = Height / 2;
        using var chevron = new Pen(pal.TextMuted, 1.7f) { LineJoin = System.Drawing.Drawing2D.LineJoin.Round };
        g.DrawLines(chevron, [new Point(cx - 4, cy - 2), new Point(cx, cy), new Point(cx + 4, cy - 2)]);
    }

    protected override void OnPaintSurface(SKPaintSurfaceEventArgs e)
    {
        var canvas = e.Surface.Canvas;
        var pal = Theme.Colors;
        var scale = Scale;
        float w = Width / scale, h = Height / scale;

        var parentBack = Parent?.BackColor ?? Color.Empty;
        canvas.Clear(Sk(parentBack.A == 0 ? pal.Background : parentBack));
        canvas.Scale(scale);

        var active = Focused || IsDroppedDown;
        var stroke = active ? 1.6f : 1f;
        var inset = stroke / 2f;
        var rect = new SKRect(inset, inset, w - inset, h - inset);
        var radius = EffectiveRadius;

        using var paint = new SKPaint { IsAntialias = true };

        paint.Style = SKPaintStyle.Fill;
        paint.Color = Sk(Enabled ? pal.Surface : pal.DisabledBg);
        canvas.DrawRoundRect(rect, radius, radius, paint);

        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = stroke;
        paint.Color = Sk(active ? pal.Primary : _hovered ? Mix(pal.Border, pal.TextMuted, .5f) : pal.Border);
        canvas.DrawRoundRect(rect, radius, radius, paint);

        // Texto resumido
        var font = TextFont;
        var hasSelection = _checked.Count > 0;
        var textColor = !Enabled ? pal.DisabledText : hasSelection ? pal.Text : pal.TextMuted;
        var text = Ellipsize(SummaryText, font, w - 14 - 36);
        paint.Style = SKPaintStyle.Fill;
        paint.Color = Sk(textColor);
        canvas.DrawText(text, 14, Baseline(font, 0, h), font, paint);

        // Chevron (aponta para cima quando aberto)
        var d = IsDroppedDown ? -1f : 1f;
        float cx = w - 20, cy = h / 2f;
        using var chevron = new SKPath();
        chevron.MoveTo(cx - 4, cy - 2 * d);
        chevron.LineTo(cx, cy);
        chevron.LineTo(cx + 4, cy - 2 * d);
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = 1.7f;
        paint.StrokeCap = SKStrokeCap.Round;
        paint.StrokeJoin = SKStrokeJoin.Round;
        paint.Color = Sk(!Enabled ? pal.DisabledText : active ? pal.Primary : pal.TextMuted);
        canvas.DrawPath(chevron, paint);
    }

    private string SummaryText => _checked.Count switch
    {
        0 => _placeholder,
        1 => GetText(_items.First(_checked.Contains)),
        var n => $"{n} opções selecionadas"
    };

    private string CountText => _checked.Count switch
    {
        0 => "Nenhuma opção selecionada",
        1 => "1 opção selecionada",
        var n => $"{n} opções selecionadas"
    };

    // ───────────────────────── Eventos do controle ─────────────────────────

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hovered = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hovered = false; Invalidate(); }
    protected override void OnEnter(EventArgs e) { base.OnEnter(e); Invalidate(); }
    protected override void OnLeave(EventArgs e) { base.OnLeave(e); Invalidate(); }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        if (!Enabled) CloseDropDown();
        Invalidate();
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (!Visible) CloseDropDown();
    }

    protected override void OnFontChanged(EventArgs e)
    {
        ReleaseFont();
        base.OnFontChanged(e);
        Invalidate();
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button != MouseButtons.Left) return;
        if (IsDroppedDown) CloseDropDown(); else OpenDropDown();
    }

    protected override bool IsInputKey(Keys keyData) =>
        keyData is Keys.Down or Keys.Up || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (IsDroppedDown) return; // com a lista aberta, o filtro de mensagens cuida das teclas
        if (e.KeyCode is Keys.Space or Keys.Down or Keys.F4)
        {
            OpenDropDown();
            e.Handled = e.SuppressKeyPress = true;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Theme.Changed -= OnThemeChanged; // evento estático: sem isso o controle nunca é coletado
            RemoveMessageFilter();
            UnhookForm();
            _dropDown.Dispose(); // descarta o host e o painel junto
            ReleaseFont();
        }
        base.Dispose(disposing);
    }

    private void OnThemeChanged(object? sender, EventArgs e)
    {
        if (IsDisposed) return;
        if (InvokeRequired) { BeginInvoke(new Action(RefreshTheme)); return; }
        RefreshTheme();
    }

    private void RefreshTheme()
    {
        if (IsDisposed) return;
        Invalidate();
        _popup.Invalidate();
    }

    // ───────────────────────── Filtro de mensagens ─────────────────────────

    bool IMessageFilter.PreFilterMessage(ref Message m)
    {
        if (!_dropDown.Visible) return false;

        switch (m.Msg)
        {
            case WM_KEYDOWN:
                return HandleDropDownKey((Keys)(int)m.WParam);

            case WM_LBUTTONDOWN or WM_RBUTTONDOWN or WM_MBUTTONDOWN or WM_NCLBUTTONDOWN or WM_NCRBUTTONDOWN:
                {
                    var pt = MousePosition;
                    var insideOwner = RectangleToScreen(ClientRectangle).Contains(pt);
                    if (!insideOwner && !_dropDown.Bounds.Contains(pt)) CloseDropDown();
                    return false; // o clique segue para o controle clicado
                }
        }
        return false;
    }

    private bool HandleDropDownKey(Keys key)
    {
        switch (key)
        {
            case Keys.Escape:
            case Keys.Enter:
                CloseDropDown();
                return true;
            case Keys.Tab:
                CloseDropDown();
                return false; // deixa o Tab navegar normalmente
            case Keys.Down: _popup.MoveCursor(1); return true;
            case Keys.Up: _popup.MoveCursor(-1); return true;
            case Keys.PageDown: _popup.MoveCursor(_popup.PageSize); return true;
            case Keys.PageUp: _popup.MoveCursor(-_popup.PageSize); return true;
            case Keys.Home: _popup.MoveCursorTo(0); return true;
            case Keys.End: _popup.MoveCursorTo(_items.Count - 1); return true;
            case Keys.Space: _popup.ToggleCursor(); return true;
        }
        return false;
    }

    private void InstallMessageFilter()
    {
        if (_filterInstalled) return;
        Application.AddMessageFilter(this);
        _filterInstalled = true;
    }

    private void RemoveMessageFilter()
    {
        if (!_filterInstalled) return;
        Application.RemoveMessageFilter(this);
        _filterInstalled = false;
    }

    // Fecha a lista se o formulário perder o foco, for movido ou redimensionado.
    private void HookForm()
    {
        UnhookForm();
        _form = FindForm();
        if (_form is null) return;
        _form.Deactivate += CloseOnFormEvent;
        _form.LocationChanged += CloseOnFormEvent;
        _form.SizeChanged += CloseOnFormEvent;
    }

    private void UnhookForm()
    {
        if (_form is null) return;
        _form.Deactivate -= CloseOnFormEvent;
        _form.LocationChanged -= CloseOnFormEvent;
        _form.SizeChanged -= CloseOnFormEvent;
        _form = null;
    }

    private void CloseOnFormEvent(object? sender, EventArgs e) => CloseDropDown();

    // ───────────────────────── Dados ─────────────────────────

    private void ToggleIndex(int index)
    {
        if (index < 0 || index >= _items.Count) return;
        var item = _items[index];
        if (!_checked.Remove(item)) _checked.Add(item);
        RaiseSelectionChanged();
    }

    private void RaiseSelectionChanged()
    {
        Invalidate();
        _popup.Invalidate();
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    private void ItemsChanged(bool prune)
    {
        if (_loading) return;
        var removed = prune && _checked.RemoveWhere(o => !_items.Contains(o)) > 0;
        Invalidate();
        _popup.Invalidate();
        if (removed) SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    private string GetText(object item)
    {
        if (_displayMember.Length > 0)
        {
            var prop = TypeDescriptor.GetProperties(item).Find(_displayMember, ignoreCase: true);
            if (prop is not null) return prop.GetValue(item)?.ToString() ?? string.Empty;
        }
        return item.ToString() ?? string.Empty;
    }

    private object? GetValue(object item)
    {
        if (_valueMember.Length == 0) return item;
        return TypeDescriptor.GetProperties(item).Find(_valueMember, ignoreCase: true)?.GetValue(item);
    }

    // ───────────────────────── Fontes e helpers Skia ─────────────────────────

    private SKFont TextFont => _skFont ??= BuildFont();

    private SKFont BuildFont()
    {
        _typeface = CreateTypeface(Font.Name, Font.Bold);
        return new SKFont(_typeface, Font.SizeInPoints * 96f / 72f)
        {
            Edging = SKFontEdging.Antialias,
            Subpixel = true
        };
    }

    private void ReleaseFont()
    {
        _skFont?.Dispose();
        _skFont = null;
        DisposeTypeface(_typeface);
        _typeface = null;
    }

    private static SKTypeface CreateTypeface(string family, bool bold) =>
        SKTypeface.FromFamilyName(family,
            bold ? SKFontStyleWeight.Bold : SKFontStyleWeight.Normal,
            SKFontStyleWidth.Normal, SKFontStyleSlant.Upright) ?? SKTypeface.Default;

    private static void DisposeTypeface(SKTypeface? tf)
    {
        if (tf is not null && !ReferenceEquals(tf, SKTypeface.Default)) tf.Dispose();
    }

    private static SKColor Sk(Color c, byte? alpha = null) => new(c.R, c.G, c.B, alpha ?? c.A);

    private static Color Mix(Color a, Color b, float t) => Color.FromArgb(
        (int)(a.R + (b.R - a.R) * t),
        (int)(a.G + (b.G - a.G) * t),
        (int)(a.B + (b.B - a.B) * t));

    /// <summary>Baseline para centralizar verticalmente o texto em [top, top+height].</summary>
    private static float Baseline(SKFont font, float top, float height)
    {
        var m = font.Metrics;
        return top + height / 2f - (m.Ascent + m.Descent) / 2f;
    }

    private static string Ellipsize(string text, SKFont font, float maxWidth)
    {
        if (string.IsNullOrEmpty(text) || maxWidth <= 0) return string.Empty;
        if (font.MeasureText(text) <= maxWidth) return text;

        const string dots = "…";
        int lo = 0, hi = text.Length;
        while (lo < hi)
        {
            var mid = (lo + hi + 1) / 2;
            if (font.MeasureText(string.Concat(text.AsSpan(0, mid), dots)) <= maxWidth) lo = mid;
            else hi = mid - 1;
        }
        return lo == 0 ? dots : string.Concat(text.AsSpan(0, lo), dots);
    }

    // ───────────────────────── Tipos auxiliares ─────────────────────────

    private sealed class ItemCollection : Collection<object>
    {
        private readonly Acr_MultiSelectSk _owner;
        public ItemCollection(Acr_MultiSelectSk owner) => _owner = owner;

        protected override void InsertItem(int index, object item) { base.InsertItem(index, item); _owner.ItemsChanged(false); }
        protected override void SetItem(int index, object item) { base.SetItem(index, item); _owner.ItemsChanged(true); }
        protected override void RemoveItem(int index) { base.RemoveItem(index); _owner.ItemsChanged(true); }
        protected override void ClearItems() { base.ClearItems(); _owner.ItemsChanged(true); }
    }

    /// <summary>Remove a borda/sombra padrão do ToolStripDropDown; o painel desenha a própria borda.</summary>
    private sealed class FlatRenderer : ToolStripProfessionalRenderer
    {
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) { }
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) =>
            e.Graphics.Clear(Theme.Colors.Surface);
    }

    /// <summary>Conteúdo da lista suspensa: cabeçalho, itens com rolagem e rodapé, tudo em Skia.</summary>
    private sealed class DropDownPanel : SKControl
    {
        public const float HeaderH = 38f;
        public const float FooterH = 34f;
        private const float ClearW = 62f;
        private const float ScrollZone = 14f;

        private readonly Acr_MultiSelectSk _o;
        // Criadas só na primeira pintura (EnsureFonts), para o construtor não tocar no Skia nativo.
        private SKTypeface _regular = null!;
        private SKTypeface _semi = null!;
        private SKFont _titleFont = null!;
        private SKFont _smallFont = null!;

        private float _scroll;
        private int _cursor = -1;
        private bool _overClear;
        private bool _overThumb;
        private bool _dragging;
        private float _dragY;
        private float _dragScroll;

        public DropDownPanel(Acr_MultiSelectSk owner)
        {
            _o = owner;
            SetStyle(ControlStyles.Selectable, false); // não rouba o foco do campo
        }

        private void EnsureFonts()
        {
            if (_titleFont is not null) return;
            _regular = CreateTypeface("Segoe UI", false);
            _semi = SKTypeface.FromFamilyName("Segoe UI", SKFontStyleWeight.SemiBold,
                        SKFontStyleWidth.Normal, SKFontStyleSlant.Upright) ?? SKTypeface.Default;
            _titleFont = new SKFont(_semi, 11f) { Edging = SKFontEdging.Antialias, Subpixel = true };
            _smallFont = new SKFont(_regular, 11.3f) { Edging = SKFontEdging.Antialias, Subpixel = true };
        }

        private static float S(Control c) => c.DeviceDpi / 96f;
        private float Sc => S(this);
        private float W => Width / Sc;
        private float H => Height / Sc;
        private float Ih => _o._itemHeight;
        private float ViewH => Math.Max(0, H - HeaderH - FooterH);
        private float ContentH => _o._items.Count * Ih;
        private float MaxScroll => Math.Max(0, ContentH - ViewH);
        public int PageSize => Math.Max(1, (int)(ViewH / Ih));

        public void Reset()
        {
            _scroll = 0;
            _cursor = -1;
            _dragging = false;
            _overClear = _overThumb = false;
            for (var i = 0; i < _o._items.Count; i++)
            {
                if (!_o._checked.Contains(_o._items[i])) continue;
                _cursor = i;
                EnsureVisible(i);
                break;
            }
            Invalidate();
        }

        // ── Teclado (chamado pelo filtro de mensagens do campo) ──

        public void MoveCursor(int delta)
        {
            var n = _o._items.Count;
            if (n == 0) return;
            _cursor = _cursor < 0 ? (delta > 0 ? 0 : n - 1) : Math.Clamp(_cursor + delta, 0, n - 1);
            EnsureVisible(_cursor);
            Invalidate();
        }

        public void MoveCursorTo(int index)
        {
            if (_o._items.Count == 0) return;
            _cursor = Math.Clamp(index, 0, _o._items.Count - 1);
            EnsureVisible(_cursor);
            Invalidate();
        }

        public void ToggleCursor()
        {
            if (_cursor >= 0) _o.ToggleIndex(_cursor);
        }

        private void EnsureVisible(int index)
        {
            if (index < 0) return;
            var top = index * Ih;
            var bottom = top + Ih;
            if (top < _scroll) _scroll = top;
            else if (bottom > _scroll + ViewH) _scroll = bottom - ViewH;
            _scroll = Math.Clamp(_scroll, 0, MaxScroll);
        }

        // ── Mouse ──

        private int ItemAt(float y)
        {
            if (y < HeaderH || y >= H - FooterH) return -1;
            var i = (int)((y - HeaderH + _scroll) / Ih);
            return i >= 0 && i < _o._items.Count ? i : -1;
        }

        private float ThumbHeight => Math.Max(24f, ViewH * ViewH / Math.Max(1f, ContentH));

        private SKRect ThumbRect()
        {
            if (MaxScroll <= 0) return SKRect.Empty;
            var th = ThumbHeight;
            var top = HeaderH + (ViewH - th) * (_scroll / MaxScroll);
            return new SKRect(W - 9, top, W - 4, top + th);
        }

        private void UpdateHover(float x, float y)
        {
            var inScrollZone = MaxScroll > 0 && x >= W - ScrollZone;
            var idx = inScrollZone ? -1 : ItemAt(y);
            var clear = y >= 0 && y < HeaderH && x >= W - ClearW - 4 && _o._checked.Count > 0;
            var thumb = MaxScroll > 0 && ThumbRect().Contains(x, y);

            if (idx != _cursor || clear != _overClear || thumb != _overThumb)
            {
                _cursor = idx;
                _overClear = clear;
                _overThumb = thumb;
                Invalidate();
            }
            Cursor = clear || idx >= 0 ? Cursors.Hand : Cursors.Default;
        }

        private void RefreshHover()
        {
            var p = PointToClient(MousePosition);
            UpdateHover(p.X / Sc, p.Y / Sc);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var x = e.X / Sc;
            var y = e.Y / Sc;
            if (_dragging)
            {
                var track = ViewH - ThumbHeight;
                if (track > 0)
                {
                    _scroll = Math.Clamp(_dragScroll + (y - _dragY) * MaxScroll / track, 0, MaxScroll);
                    Invalidate();
                }
                return;
            }
            UpdateHover(x, y);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            var x = e.X / Sc;
            var y = e.Y / Sc;

            if (y < HeaderH)
            {
                if (x >= W - ClearW - 4) _o.ClearSelection();
                return;
            }

            var inList = y < H - FooterH;
            if (inList && MaxScroll > 0 && x >= W - ScrollZone)
            {
                var thumb = ThumbRect();
                if (thumb.Contains(x, y))
                {
                    _dragging = true;
                    _dragY = y;
                    _dragScroll = _scroll;
                }
                else
                {
                    _scroll = Math.Clamp(_scroll + (y < thumb.Top ? -ViewH : ViewH), 0, MaxScroll);
                    Invalidate();
                }
                return;
            }

            var idx = ItemAt(y);
            if (idx >= 0)
            {
                _cursor = idx;
                _o.ToggleIndex(idx);
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _dragging = false;
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_dragging) return;
            _cursor = -1;
            _overClear = _overThumb = false;
            Invalidate();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (MaxScroll <= 0) return;
            _scroll = Math.Clamp(_scroll - e.Delta / 120f * Ih * 2, 0, MaxScroll);
            RefreshHover();
            Invalidate();
        }

        // ── Pintura ──

        protected override void OnPaintSurface(SKPaintSurfaceEventArgs e)
        {
            EnsureFonts();
            var canvas = e.Surface.Canvas;
            var pal = Theme.Colors;
            canvas.Clear(Sk(pal.Surface));
            canvas.Scale(Sc);
            float w = W, h = H;

            using var paint = new SKPaint { IsAntialias = true };

            DrawItems(canvas, paint, pal, w, h);
            DrawHeader(canvas, paint, pal, w);
            DrawFooter(canvas, paint, pal, w, h);

            // Borda externa
            paint.Style = SKPaintStyle.Stroke;
            paint.StrokeWidth = 1f;
            paint.Color = Sk(pal.Border);
            canvas.DrawRect(0.5f, 0.5f, w - 1, h - 1, paint);
        }

        private void DrawHeader(SKCanvas canvas, SKPaint paint, Palette pal, float w)
        {
            paint.Style = SKPaintStyle.Fill;
            paint.Color = Sk(pal.TextMuted);
            canvas.DrawText(_o._popupTitle, 14, Baseline(_titleFont, 0, HeaderH), _titleFont, paint);

            var enabled = _o._checked.Count > 0;
            const string clear = "Limpar";
            var tw = _smallFont.MeasureText(clear);
            paint.Color = Sk(!enabled ? pal.DisabledText : _overClear ? pal.PrimaryHover : pal.Primary);
            canvas.DrawText(clear, w - 14 - tw, Baseline(_smallFont, 0, HeaderH), _smallFont, paint);

            paint.Style = SKPaintStyle.Stroke;
            paint.StrokeWidth = 1f;
            paint.Color = Sk(pal.Border);
            canvas.DrawLine(0, HeaderH - 0.5f, w, HeaderH - 0.5f, paint);
        }

        private void DrawFooter(SKCanvas canvas, SKPaint paint, Palette pal, float w, float h)
        {
            var top = h - FooterH;
            paint.Style = SKPaintStyle.Fill;
            paint.Color = Sk(pal.Background);
            canvas.DrawRect(0, top, w, FooterH, paint);

            paint.Style = SKPaintStyle.Stroke;
            paint.StrokeWidth = 1f;
            paint.Color = Sk(pal.Border);
            canvas.DrawLine(0, top + 0.5f, w, top + 0.5f, paint);

            paint.Style = SKPaintStyle.Fill;
            paint.Color = Sk(pal.TextMuted);
            canvas.DrawText(_o.CountText, 14, Baseline(_smallFont, top, FooterH), _smallFont, paint);
        }

        private void DrawItems(SKCanvas canvas, SKPaint paint, Palette pal, float w, float h)
        {
            canvas.Save();
            canvas.ClipRect(new SKRect(0, HeaderH, w, h - FooterH));

            var items = _o._items;
            var font = _o.TextFont;

            if (items.Count == 0)
            {
                paint.Style = SKPaintStyle.Fill;
                paint.Color = Sk(pal.TextMuted);
                canvas.DrawText("Nenhuma opção disponível", 14, Baseline(font, HeaderH, Ih), font, paint);
            }
            else
            {
                var first = Math.Max(0, (int)(_scroll / Ih));
                var last = Math.Min(items.Count - 1, (int)((_scroll + ViewH) / Ih));
                var textRight = w - (MaxScroll > 0 ? ScrollZone : 12f);

                for (var i = first; i <= last; i++)
                {
                    var item = items[i];
                    var top = HeaderH + i * Ih - _scroll;
                    var isChecked = _o._checked.Contains(item);

                    paint.Style = SKPaintStyle.Fill;
                    if (i == _cursor)
                    {
                        paint.Color = Sk(pal.SurfaceHover);
                        canvas.DrawRect(0, top, w, Ih, paint);
                    }
                    if (isChecked)
                    {
                        paint.Color = Sk(pal.Primary, 34); // tom translúcido: funciona em Light e Dark
                        canvas.DrawRect(0, top, w, Ih, paint);
                    }

                    DrawCheckBox(canvas, paint, pal, 13, top + (Ih - 17) / 2f, isChecked);

                    var text = Ellipsize(_o.GetText(item), font, textRight - 41);
                    paint.Style = SKPaintStyle.Fill;
                    paint.Color = Sk(pal.Text);
                    canvas.DrawText(text, 41, Baseline(font, top, Ih), font, paint);
                }

                DrawScrollbar(canvas, paint, pal);
            }

            canvas.Restore();
        }

        private static void DrawCheckBox(SKCanvas canvas, SKPaint paint, Palette pal, float x, float y, bool isChecked)
        {
            var box = new SKRect(x, y, x + 17, y + 17);

            paint.Style = SKPaintStyle.Fill;
            paint.Color = Sk(isChecked ? pal.Primary : pal.Surface);
            canvas.DrawRoundRect(box, 4, 4, paint);

            paint.Style = SKPaintStyle.Stroke;
            paint.StrokeWidth = 1.2f;
            paint.Color = Sk(isChecked ? pal.Primary : Mix(pal.Border, pal.TextMuted, .4f));
            canvas.DrawRoundRect(new SKRect(box.Left + .6f, box.Top + .6f, box.Right - .6f, box.Bottom - .6f), 4, 4, paint);

            if (!isChecked) return;
            using var tick = new SKPath();
            tick.MoveTo(x + 4, y + 9);
            tick.LineTo(x + 7, y + 12);
            tick.LineTo(x + 13, y + 5);
            paint.StrokeWidth = 1.7f;
            paint.StrokeCap = SKStrokeCap.Round;
            paint.StrokeJoin = SKStrokeJoin.Round;
            paint.Color = Sk(pal.OnPrimary);
            canvas.DrawPath(tick, paint);
            paint.StrokeCap = SKStrokeCap.Butt;
        }

        private void DrawScrollbar(SKCanvas canvas, SKPaint paint, Palette pal)
        {
            if (MaxScroll <= 0) return;
            paint.Style = SKPaintStyle.Fill;
            paint.Color = Sk(pal.TextMuted, (byte)(_dragging || _overThumb ? 170 : 100));
            canvas.DrawRoundRect(ThumbRect(), 2.5f, 2.5f, paint);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _titleFont?.Dispose();
                _smallFont?.Dispose();
                DisposeTypeface(_regular);
                DisposeTypeface(_semi);
            }
            base.Dispose(disposing);
        }
    }
}