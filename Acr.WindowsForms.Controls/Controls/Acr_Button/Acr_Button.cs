using Acr.WindowsForms.Controls.IconsSvg;
using Acr.WindowsForms.Controls.Themes;
using Svg;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing.Design;
using System.Drawing.Drawing2D;
using Timer = System.Windows.Forms.Timer;

namespace Acr.WindowsForms.Controls.Controls.Acr_Button;

public enum ButtonVariant { Primary, Secondary, Outline, Ghost, Danger }

[DefaultEvent("Click")]
public class Acr_Button : Button
{
    ButtonVariant _variant = ButtonVariant.Primary;
    IconKind _icon = IconKind.None;
    int _radius = -1;
    int _shadowSize = 0;
    string _svgIcon = "";
    int _iconSize = 18;
    bool _hover, _pressed;
    bool _hasCustomBack, _hasCustomFore;

    Bitmap? _iconBmp;
    string _iconKey = "";

    // NOVO: animação de cores
    readonly Timer _anim = new() { Interval = 15 };
    Color _cBg, _cFg, _cBorder;   // cores atuais (as que estão na tela)
    Color _tBg, _tFg, _tBorder;   // cores alvo (para onde estão indo)
    bool _colorsReady;

    // NOVO: loading
    bool _loading;
    string _loadingText = "";
    readonly Timer _spin = new() { Interval = 16 };
    readonly Stopwatch _spinWatch = new();

    public Acr_Button()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw, true);

        FlatStyle = FlatStyle.Flat;
        Cursor = Cursors.Hand;
        Size = new Size(120, 38);
        Font = new Font("Segoe UI", 9.5f);

        _anim.Tick += OnAnimTick;
        _spin.Tick += (_, _) => Invalidate();

        Theme.Changed += OnThemeChanged;
    }

    // ---------- Propriedades ----------
    [Category("Tema")]
    public override Color BackColor
    {
        get => base.BackColor;
        set
        {
            _hasCustomBack = value != Color.Empty;
            base.BackColor = value;
            UpdateTarget(false);
        }
    }

    [Category("Tema")]
    public override Color ForeColor
    {
        get => base.ForeColor;
        set
        {
            _hasCustomFore = value != Color.Empty;
            base.ForeColor = value;
            UpdateTarget(false);
        }
    }
    [Category("Tema"), DefaultValue(ButtonVariant.Primary)]
    public ButtonVariant Variant
    {
        get => _variant;
        set { _variant = value; UpdateTarget(false); }
    }

    [Category("Tema"), DefaultValue(-1), Description("Raio da borda. -1 usa o valor do tema.")]
    public int BorderRadius
    {
        get => _radius;
        set { _radius = value; Invalidate(); }
    }

    [Category("Tema"), DefaultValue(0), Description("Tamanho da sombra em pixels (0 = sem sombra).")]
    public int ShadowSize
    {
        get => _shadowSize;
        set { _shadowSize = Math.Max(0, value); Invalidate(); }
    }

    [Category("Tema"), DefaultValue(IconKind.None), Description("Ícone pronto do pacote.")]
    public IconKind Icon
    {
        get => _icon;
        set { _icon = value; ResetIconCache(); Invalidate(); }
    }

    [Category("Tema"), DefaultValue("")]
    [Description("SVG próprio. Tem prioridade sobre Icon. Use currentColor.")]
    [Editor("System.ComponentModel.Design.MultilineStringEditor, System.Design", typeof(UITypeEditor))]
    public string SvgIcon
    {
        get => _svgIcon;
        set { _svgIcon = value ?? ""; ResetIconCache(); Invalidate(); }
    }

    [Category("Tema"), DefaultValue(18)]
    public int IconSize
    {
        get => _iconSize;
        set { _iconSize = Math.Max(8, value); ResetIconCache(); Invalidate(); }
    }

    // NOVO
    [Category("Tema"), DefaultValue(false), Description("Mostra spinner e ignora cliques.")]
    public bool IsLoading
    {
        get => _loading;
        set
        {
            if (_loading == value) return;
            _loading = value;

            if (value) _spinWatch.Restart();
            _spin.Enabled = value && Visible;
            Cursor = value ? Cursors.Default : Cursors.Hand;

            UpdateTarget(true);
        }
    }

    // NOVO
    [Category("Tema"), DefaultValue(""), Description("Texto exibido durante o loading (ex.: Salvando...). Vazio mantém o texto normal.")]
    public string LoadingText
    {
        get => _loadingText;
        set { _loadingText = value ?? ""; Invalidate(); }
    }

    string EffectiveSvg => !string.IsNullOrWhiteSpace(_svgIcon) ? _svgIcon : Icons.Get(_icon);

    string DisplayText =>
        _loading && !string.IsNullOrEmpty(_loadingText) ? _loadingText : Text;

    // NOVO: atalho para o caso mais comum (chamada assíncrona)
    public async Task RunAsync(Func<Task> action)
    {
        if (_loading) return;
        IsLoading = true;
        try { await action(); }
        finally { IsLoading = false; }
    }

    // ---------- Eventos ----------

    // Faz o designer salvar a cor só se você realmente definiu
    bool ShouldSerializeBackColor() => _hasCustomBack;
    bool ShouldSerializeForeColor() => _hasCustomFore;

    // "Reset" no designer (ou no código) volta para as cores do tema
    public override void ResetBackColor() { _hasCustomBack = false; base.ResetBackColor(); UpdateTarget(false); }
    public override void ResetForeColor() { _hasCustomFore = false; base.ResetForeColor(); UpdateTarget(false); }

    // NOVO: durante o loading o clique é descartado (evita duplo envio)
    protected override void OnClick(EventArgs e)
    {
        if (_loading) return;
        base.OnClick(e);
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; UpdateTarget(true); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; _pressed = false; UpdateTarget(true); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _pressed = true; UpdateTarget(true); } base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; UpdateTarget(true); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { UpdateTarget(false); base.OnEnabledChanged(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    // NOVO: não gasta CPU com spinner de botão escondido
    protected override void OnVisibleChanged(EventArgs e)
    {
        _spin.Enabled = _loading && Visible;
        base.OnVisibleChanged(e);
    }

    void OnThemeChanged(object? s, EventArgs e)
    {
        ResetIconCache();
        UpdateTarget(false);   // troca de tema é instantânea, sem animar
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Theme.Changed -= OnThemeChanged;
            _anim.Dispose();
            _spin.Dispose();
            _iconBmp?.Dispose();
        }
        base.Dispose(disposing);
    }

    // ---------- Animação de cores ----------

    void UpdateTarget(bool animate)
    {
        (_tBg, _tFg, _tBorder) = GetColors();

        if (!animate || !_colorsReady || DesignMode)
            SnapColors();
        else if (!_anim.Enabled)
            _anim.Start();

        Invalidate();
    }

    void SnapColors()
    {
        _cBg = _tBg; _cFg = _tFg; _cBorder = _tBorder;
        _colorsReady = true;
        _anim.Stop();
    }

    void OnAnimTick(object? s, EventArgs e)
    {
        const float speed = 0.3f;
        _cBg = Lerp(_cBg, _tBg, speed);
        _cFg = Lerp(_cFg, _tFg, speed);
        _cBorder = Lerp(_cBorder, _tBorder, speed);

        if (Near(_cBg, _tBg) && Near(_cFg, _tFg) && Near(_cBorder, _tBorder))
            SnapColors();   // chegou: para o timer

        Invalidate();
    }

    static Color Lerp(Color a, Color b, float t)
    {
        // Transparente não tem "cor": pega o RGB do outro lado
        // para a transição não passar por um branco estranho.
        if (a.A == 0) a = Color.FromArgb(0, b);
        if (b.A == 0) b = Color.FromArgb(0, a);

        static int L(int x, int y, float t) => (int)Math.Round(x + (y - x) * t);
        return Color.FromArgb(L(a.A, b.A, t), L(a.R, b.R, t), L(a.G, b.G, t), L(a.B, b.B, t));
    }

    static bool Near(Color a, Color b)
    {
        if (a.A <= 2 && b.A <= 2) return true;   // os dois invisíveis
        return Math.Abs(a.A - b.A) <= 2 && Math.Abs(a.R - b.R) <= 2 &&
               Math.Abs(a.G - b.G) <= 2 && Math.Abs(a.B - b.B) <= 2;
    }

    // ---------- Pintura ----------

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? Theme.Colors.Background);

        if (!_colorsReady)   // primeira pintura
        {
            (_tBg, _tFg, _tBorder) = GetColors();
            SnapColors();
        }

        int radius = _radius >= 0 ? _radius : Theme.BorderRadius;
        int s = _shadowSize;
        var body = new Rectangle(s, s, Width - 1 - s * 2, Height - 1 - s * 2);

        if (s > 0 && Enabled && Variant != ButtonVariant.Ghost)
            DrawShadow(g, body, radius);

        using (var path = RoundedRect(body, radius))
        {
            if (_cBg.A > 0)
                using (var br = new SolidBrush(_cBg)) g.FillPath(br, path);

            if (_cBorder.A > 0)
                using (var pen = new Pen(_cBorder, 1f)) g.DrawPath(pen, path);

            if (Focused && ShowFocusCues)
                using (var pen = new Pen(Theme.Colors.Primary, 2f))
                {
                    var r = body; r.Inflate(-2, -2);
                    using var fp = RoundedRect(r, Math.Max(0, radius - 2));
                    g.DrawPath(pen, fp);
                }
        }

        DrawContent(g, body, _cFg);
    }

    void DrawContent(Graphics g, Rectangle body, Color fg)
    {
        float scale = DeviceDpi / 96f;
        int iconPx = (int)(_iconSize * scale);
        int gap = (int)(8 * scale);

        var icon = _loading ? null : GetIcon(fg, iconPx);
        bool hasSlot = _loading || icon != null;   // espaço do ícone/spinner

        string text = DisplayText;
        bool hasText = !string.IsNullOrEmpty(text);
        Size textSize = hasText
            ? TextRenderer.MeasureText(g, text, Font, Size.Empty, TextFormatFlags.NoPadding)
            : Size.Empty;

        int total = textSize.Width + (hasSlot ? iconPx : 0) + (hasSlot && hasText ? gap : 0);
        int x = body.X + (body.Width - total) / 2;
        int y = body.Y + (body.Height - iconPx) / 2;

        if (_loading)
        {
            DrawSpinner(g, new Rectangle(x, y, iconPx, iconPx), fg);
            x += iconPx + (hasText ? gap : 0);
        }
        else if (icon != null)
        {
            g.DrawImage(icon, x, y, iconPx, iconPx);
            x += iconPx + (hasText ? gap : 0);
        }

        if (hasText)
        {
            var textRect = new Rectangle(x, body.Y, textSize.Width + 2, body.Height);
            TextRenderer.DrawText(g, text, Font, textRect, fg,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding);
        }
    }

    // NOVO: arco girando sobre um anel de fundo suave
    void DrawSpinner(Graphics g, Rectangle r, Color color)
    {
        float angle = (_spinWatch.ElapsedMilliseconds % 900) / 900f * 360f;
        float thick = Math.Max(2f, r.Width / 8f);
        var rect = new RectangleF(r.X + thick / 2, r.Y + thick / 2, r.Width - thick, r.Height - thick);

        using var track = new Pen(Color.FromArgb(60, color), thick);
        g.DrawEllipse(track, rect);

        using var arc = new Pen(color, thick) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawArc(arc, rect, angle, 90);
    }

    (Color bg, Color fg, Color border) GetColors()
    {
        var p = Theme.Colors;

        if (!Enabled)
            return (p.DisabledBg, p.DisabledText, Color.Transparent);

        bool hover = _hover && !_loading;
        bool pressed = _pressed && !_loading;

        var (bg, fg, border) = VariantColors(p, hover, pressed);

        if (_hasCustomBack)
        {
            var c = base.BackColor;
            // hover/pressed são derivados da sua cor (um pouco mais claro/escuro)
            bg = pressed ? Shift(c, 0.20f) : hover ? Shift(c, 0.10f) : c;

            // se você não definiu a cor do texto, escolhe preto/branco para ficar legível
            if (!_hasCustomFore)
                fg = Luminance(c) > 0.6f ? Color.FromArgb(17, 17, 17) : Color.White;
        }

        if (_hasCustomFore)
        {
            fg = base.ForeColor;
            if (_variant == ButtonVariant.Outline) border = fg;
        }

        return (bg, fg, border);
    }

    (Color bg, Color fg, Color border) VariantColors(Palette p, bool hover, bool pressed)
    {
        switch (_variant)
        {
            case ButtonVariant.Danger:
                return (pressed ? p.DangerPressed : hover ? p.DangerHover : p.Danger,
                        p.OnPrimary, Color.Transparent);

            case ButtonVariant.Secondary:
                return (pressed ? p.Border : hover ? p.SurfaceHover : p.Surface,
                        p.Text, p.Border);

            case ButtonVariant.Outline:
                var fill = pressed ? Color.FromArgb(40, p.Primary)
                         : hover ? Color.FromArgb(20, p.Primary)
                         : Color.Transparent;
                return (fill, p.Primary, p.Primary);

            case ButtonVariant.Ghost:
                return (pressed ? p.Border : hover ? p.SurfaceHover : Color.Transparent,
                        p.Text, Color.Transparent);

            default: // Primary
                return (pressed ? p.PrimaryPressed : hover ? p.PrimaryHover : p.Primary,
                        p.OnPrimary, Color.Transparent);
        }
    }

    // ---- helpers de cor ----

    static float Luminance(Color c) => (0.299f * c.R + 0.587f * c.G + 0.114f * c.B) / 255f;

    // Escurece cores claras e clareia cores escuras (efeito de hover/pressed)
    static Color Shift(Color c, float amount)
    {
        var target = Luminance(c) > 0.5f ? Color.Black : Color.White;
        return Color.FromArgb(c.A,
            (int)(c.R + (target.R - c.R) * amount),
            (int)(c.G + (target.G - c.G) * amount),
            (int)(c.B + (target.B - c.B) * amount));
    }

    // ---------- Sombra ----------

    void DrawShadow(Graphics g, Rectangle body, int radius)
    {
        int maxAlpha = Theme.IsDark ? 70 : 40;
        int layerAlpha = Math.Max(2, maxAlpha / _shadowSize);

        for (int i = _shadowSize; i >= 1; i--)
        {
            var r = body;
            r.Inflate(i, i);
            r.Offset(0, 1);
            using var path = RoundedRect(r, radius + i);
            using var br = new SolidBrush(Color.FromArgb(layerAlpha, 0, 0, 0));
            g.FillPath(br, path);
        }
    }

    // ---------- Ícone SVG ----------

    Bitmap? GetIcon(Color color, int px)
    {
        var svg = EffectiveSvg;
        if (string.IsNullOrWhiteSpace(svg)) return null;

        string hex = $"#{color.R:X2}{color.G:X2}{color.B:X2}";
        string key = $"{hex}|{px}";

        if (_iconBmp != null && _iconKey == key) return _iconBmp;

        _iconBmp?.Dispose();
        _iconBmp = null;

        try
        {
            var doc = SvgDocument.FromSvg<SvgDocument>(svg.Replace("currentColor", hex));
            //_iconBmp = doc.Draw(px, px);
            _iconKey = key;
        }
        catch { }
        return _iconBmp;
    }

    void ResetIconCache()
    {
        _iconBmp?.Dispose();
        _iconBmp = null;
        _iconKey = "";
    }

    static GraphicsPath RoundedRect(Rectangle r, int radius)
    {
        var path = new GraphicsPath();
        if (radius <= 0) { path.AddRectangle(r); return path; }

        int d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

}
