using Acr.WindowsForms.Controls.IconsSvg;
using Acr.WindowsForms.Controls.Themes;
using SkiaSharp;
using SkiaSharp.Views.Desktop;
using Svg.Skia;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing.Design;
using System.Drawing.Drawing2D;       // prévia do designer (GDI+)
using Timer = System.Windows.Forms.Timer;

namespace Acr.WindowsForms.Controls.Controls.Acr_Button;

[DefaultEvent("Click")]
public class Acr_ButtonSk : SKControl, IButtonControl
{
    ButtonVariant _variant = ButtonVariant.Primary;
    IconKind _icon = IconKind.None;
    string _svgIcon = "";
    int _iconSize = 18, _radius = -1, _shadowSize = 0;
    bool _ripple = true, _hover, _pressed, _loading;
    string _loadingText = "";
    bool _hasCustomBack, _hasCustomFore;

    // relógio único para todas as animações (baseado em tempo, não em "ticks")
    readonly Stopwatch _clock = Stopwatch.StartNew();
    readonly Timer _timer = new() { Interval = 15 };

    // transição de cores: de onde veio, para onde vai, onde está agora
    (SKColor bg, SKColor fg, SKColor border) _from, _to, _cur;
    long _colorStart;
    bool _colorsReady;
    const int ColorMs = 140;

    // ripple
    bool _rippleOn;
    SKPoint _rippleAt;
    long _rippleStart;
    const int RippleMs = 500;

    // ícone (SVG parseado uma vez) e fonte
    SKSvg? _svg;
    string _svgKey = "";
    SKTypeface? _tf;
    SKFont? _font;

    public Acr_ButtonSk()
    {
        SetStyle(ControlStyles.Selectable | ControlStyles.StandardClick |
                 ControlStyles.StandardDoubleClick, true);
        TabStop = true;
        Cursor = Cursors.Hand;
        Size = new Size(120, 38);
        Font = new Font("Segoe UI", 9.5f);

        _timer.Tick += OnTick;
        Theme.Changed += OnThemeChanged;
    }

    // DesignMode sozinho falha em controles aninhados; este teste cobre os dois casos
    bool InDesigner => DesignMode || LicenseManager.UsageMode == LicenseUsageMode.Designtime;

    // ---------- Propriedades (mesmas do ThemedButton) ----------

    [Category("Tema"), DefaultValue(ButtonVariant.Primary)]
    public ButtonVariant Variant
    {
        get => _variant;
        set { _variant = value; Retarget(false); }
    }

    [Category("Tema"), DefaultValue(-1), Description("Raio da borda. -1 usa o valor do tema.")]
    public int BorderRadius
    {
        get => _radius;
        set { _radius = value; Invalidate(); }
    }

    [Category("Tema"), DefaultValue(0), Description("Espaço/blur da sombra (0 = sem sombra). Use 6 a 10 e um botão maior.")]
    public int ShadowSize
    {
        get => _shadowSize;
        set { _shadowSize = Math.Max(0, value); Invalidate(); }
    }

    [Category("Tema"), DefaultValue(IconKind.None)]
    public IconKind Icon
    {
        get => _icon;
        set { _icon = value; Invalidate(); }
    }

    [Category("Tema"), DefaultValue("")]
    [Editor("System.ComponentModel.Design.MultilineStringEditor, System.Design", typeof(UITypeEditor))]
    public string SvgIcon
    {
        get => _svgIcon;
        set { _svgIcon = value ?? ""; Invalidate(); }
    }

    [Category("Tema"), DefaultValue(18)]
    public int IconSize
    {
        get => _iconSize;
        set { _iconSize = Math.Max(8, value); Invalidate(); }
    }

    [Category("Tema"), DefaultValue(true), Description("Efeito de onda ao clicar (estilo Material/Flutter).")]
    public bool RippleEnabled
    {
        get => _ripple;
        set => _ripple = value;
    }

    [Category("Tema"), DefaultValue(false)]
    public bool IsLoading
    {
        get => _loading;
        set
        {
            if (_loading == value) return;
            _loading = value;
            Cursor = value ? Cursors.Default : Cursors.Hand;
            Retarget(true);
        }
    }

    [Category("Tema"), DefaultValue("")]
    public string LoadingText
    {
        get => _loadingText;
        set { _loadingText = value ?? ""; Invalidate(); }
    }

    // O Control base esconde o Text no designer; isto o traz de volta
    [Browsable(true), EditorBrowsable(EditorBrowsableState.Always)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [Category("Appearance")]
    public override string Text
    {
        get => base.Text;
        set { base.Text = value; Invalidate(); }
    }

    [Category("Tema")]
    public override Color BackColor
    {
        get => base.BackColor;
        set { _hasCustomBack = value != Color.Empty; base.BackColor = value; Retarget(false); }
    }

    [Category("Tema")]
    public override Color ForeColor
    {
        get => base.ForeColor;
        set { _hasCustomFore = value != Color.Empty; base.ForeColor = value; Retarget(false); }
    }

    bool ShouldSerializeBackColor() => _hasCustomBack;
    bool ShouldSerializeForeColor() => _hasCustomFore;
    public override void ResetBackColor() { _hasCustomBack = false; base.ResetBackColor(); Retarget(false); }
    public override void ResetForeColor() { _hasCustomFore = false; base.ResetForeColor(); Retarget(false); }

    string EffectiveSvg => !string.IsNullOrWhiteSpace(_svgIcon) ? _svgIcon : Icons.Get(_icon);
    string DisplayText => _loading && !string.IsNullOrEmpty(_loadingText) ? _loadingText : Text;

    public async Task RunAsync(Func<Task> action)
    {
        if (_loading) return;
        IsLoading = true;
        try { await action(); }
        finally { IsLoading = false; }
    }

    // ---------- IButtonControl (AcceptButton / DialogResult) ----------

    [Category("Behavior"), DefaultValue(DialogResult.None)]
    public DialogResult DialogResult { get; set; }
    public void NotifyDefault(bool value) { }
    public void PerformClick() { if (Enabled && !_loading) OnClick(EventArgs.Empty); }

    // ---------- Eventos ----------

    protected override void OnClick(EventArgs e)
    {
        if (_loading) return;
        base.OnClick(e);
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Retarget(true); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; _pressed = false; Retarget(true); base.OnMouseLeave(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Retarget(true); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { Retarget(false); base.OnEnabledChanged(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
    protected override void OnFontChanged(EventArgs e) { ResetFont(); Invalidate(); base.OnFontChanged(e); }
    protected override void OnDpiChangedAfterParent(EventArgs e) { ResetFont(); Invalidate(); base.OnDpiChangedAfterParent(e); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left && Enabled && !_loading)
        {
            _pressed = true;
            if (_ripple) StartRipple(new SKPoint(e.X, e.Y));
            Retarget(true);
        }
        base.OnMouseDown(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Space && !_pressed && Enabled && !_loading)
        {
            _pressed = true;
            if (_ripple) StartRipple(new SKPoint(Width / 2f, Height / 2f));
            Retarget(true);
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Space && _pressed)
        {
            _pressed = false;
            Retarget(true);
            PerformClick();
            e.Handled = true;
        }
        base.OnKeyUp(e);
    }

    void OnThemeChanged(object? s, EventArgs e) => Retarget(false);

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Theme.Changed -= OnThemeChanged;
            _timer.Dispose();
            _svg?.Dispose();
            ResetFont();
        }
        base.Dispose(disposing);
    }

    // ---------- Animação (um timer só, para cores + ripple + spinner) ----------

    void Retarget(bool animate)
    {
        var next = GetColors();

        if (!animate || !_colorsReady || InDesigner)
        {
            _from = _cur = _to = next;
            _colorsReady = true;
        }
        else
        {
            _from = _cur;
            _to = next;
            _colorStart = _clock.ElapsedMilliseconds;
        }

        EnsureTimer();
        Invalidate();
    }

    bool NeedsTick => _cur != _to || _rippleOn || _loading;

    void EnsureTimer()
    {
        if (!_timer.Enabled && NeedsTick && !InDesigner) _timer.Start();
    }

    void OnTick(object? s, EventArgs e)
    {
        long now = _clock.ElapsedMilliseconds;

        if (_cur != _to)
        {
            float t = Math.Min(1f, (now - _colorStart) / (float)ColorMs);
            float k = 1f - (float)Math.Pow(1f - t, 3);   // ease-out cúbico
            _cur = (Lerp(_from.bg, _to.bg, k),
                    Lerp(_from.fg, _to.fg, k),
                    Lerp(_from.border, _to.border, k));
        }

        if (_rippleOn && now - _rippleStart >= RippleMs) _rippleOn = false;

        Invalidate();
        if (!NeedsTick) _timer.Stop();   // nada acontecendo: timer dorme
    }

    void StartRipple(SKPoint at)
    {
        _rippleAt = at;
        _rippleStart = _clock.ElapsedMilliseconds;
        _rippleOn = true;
        EnsureTimer();
    }

    static SKColor Lerp(SKColor a, SKColor b, float t)
    {
        if (t >= 1f) return b;
        if (a.Alpha == 0) a = b.WithAlpha(0);   // transparente não tem cor: evita passar por branco
        if (b.Alpha == 0) b = a.WithAlpha(0);

        static byte L(byte x, byte y, float t) => (byte)Math.Round(x + (y - x) * t);
        return new SKColor(L(a.Red, b.Red, t), L(a.Green, b.Green, t),
                           L(a.Blue, b.Blue, t), L(a.Alpha, b.Alpha, t));
    }

    // ---------- Designer: desenha com Skia numa imagem (ou GDI+ simples se falhar) ----------

    protected override void OnPaint(PaintEventArgs e)
    {
        if (!InDesigner) { base.OnPaint(e); return; }

        try
        {
            if (Width <= 0 || Height <= 0) return;
            using var bmp = new SKBitmap(Width, Height, SKColorType.Bgra8888, SKAlphaType.Premul);
            using (var canvas = new SKCanvas(bmp))
                Render(canvas);
            using var img = bmp.ToBitmap();
            e.Graphics.DrawImage(img, 0, 0);
        }
        catch (Exception ex)
        {
            Debug.WriteLine("SkiaButton (designer): " + ex.Message);
            PaintDesignTime(e.Graphics);   // plano B: só fundo, borda e texto
        }
    }

    void PaintDesignTime(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? Theme.Colors.Background);

        var (bg, fg, border) = GetColors();
        int radius = _radius >= 0 ? _radius : Theme.BorderRadius;

        using var path = RoundedRectGdi(new Rectangle(0, 0, Width - 1, Height - 1), radius);
        using (var br = new SolidBrush(FromSk(bg))) g.FillPath(br, path);
        if (border.Alpha > 0)
            using (var pen = new Pen(FromSk(border))) g.DrawPath(pen, path);

        TextRenderer.DrawText(g, DisplayText, Font, ClientRectangle, FromSk(fg),
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }

    static Color FromSk(SKColor c) => Color.FromArgb(c.Alpha, c.Red, c.Green, c.Blue);

    static GraphicsPath RoundedRectGdi(Rectangle r, int radius)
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

    // ---------- Pintura (Skia) ----------

    // Em execução, o Skia chama este método. Ele só repassa o canvas para o Render.
    protected override void OnPaintSurface(SKPaintSurfaceEventArgs e) => Render(e.Surface.Canvas);

    void Render(SKCanvas canvas)
    {
        float dpi = DeviceDpi / 96f;

        if (!_colorsReady) { _from = _cur = _to = GetColors(); _colorsReady = true; }

        canvas.Clear(Sk(Parent?.BackColor ?? Theme.Colors.Background));

        float radius = (_radius >= 0 ? _radius : Theme.BorderRadius) * dpi;
        float s = _shadowSize * dpi;
        var body = new SKRect(s + 0.5f, s + 0.5f, Width - s - 0.5f, Height - s - 0.5f);
        using var rr = new SKRoundRect(body, radius, radius);

        // Sombra com blur de verdade (recortada para não aparecer "dentro" do botão)
        if (s > 0 && Enabled && _variant != ButtonVariant.Ghost)
        {
            canvas.Save();
            canvas.ClipRoundRect(rr, SKClipOperation.Difference, true);
            using var blur = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, s / 3f);   // cabe no espaço reservado
            using var sh = new SKPaint
            {
                IsAntialias = true,
                Color = new SKColor(0, 0, 0, (byte)(Theme.IsDark ? 150 : 90)),      // bem visível
                MaskFilter = blur
            };
            canvas.Translate(0, s / 3f);
            canvas.DrawRoundRect(rr, sh);
            canvas.Restore();
        }

        using (var fill = new SKPaint { IsAntialias = true, Color = _cur.bg })
            canvas.DrawRoundRect(rr, fill);

        if (_cur.border.Alpha > 0)
            using (var stroke = new SKPaint
            {
                IsAntialias = true,
                Style = SKPaintStyle.Stroke,
                StrokeWidth = Math.Max(1f, dpi),
                Color = _cur.border
            })
                canvas.DrawRoundRect(rr, stroke);

        if (_rippleOn) DrawRipple(canvas, rr, body);

        if (Focused && ShowFocusCues)
        {
            float d = 2 * dpi;
            var inner = new SKRect(body.Left + d, body.Top + d, body.Right - d, body.Bottom - d);
            float rr2 = Math.Max(0, radius - d);
            using var ring = new SKRoundRect(inner, rr2, rr2);
            using var rp = new SKPaint
            {
                IsAntialias = true,
                Style = SKPaintStyle.Stroke,
                StrokeWidth = 2 * dpi,
                Color = Sk(Theme.Colors.Primary)
            };
            canvas.DrawRoundRect(ring, rp);
        }

        DrawContent(canvas, body, dpi);
    }

    void DrawRipple(SKCanvas canvas, SKRoundRect rr, SKRect body)
    {
        float t = Math.Min(1f, (_clock.ElapsedMilliseconds - _rippleStart) / (float)RippleMs);
        float ease = 1f - (float)Math.Pow(1f - t, 3);
        byte alpha = (byte)(255 * 0.25f * (1f - t));

        float dx = Math.Max(Math.Abs(_rippleAt.X - body.Left), Math.Abs(_rippleAt.X - body.Right));
        float dy = Math.Max(Math.Abs(_rippleAt.Y - body.Top), Math.Abs(_rippleAt.Y - body.Bottom));
        float maxR = (float)Math.Sqrt(dx * dx + dy * dy);

        canvas.Save();
        canvas.ClipRoundRect(rr, SKClipOperation.Intersect, true);   // onda fica dentro do botão
        using var p = new SKPaint { IsAntialias = true, Color = _cur.fg.WithAlpha(alpha) };
        canvas.DrawCircle(_rippleAt, maxR * ease, p);
        canvas.Restore();
    }

    void DrawContent(SKCanvas canvas, SKRect body, float dpi)
    {
        var fg = _cur.fg;
        float iconPx = _iconSize * dpi;
        float gap = 8 * dpi;

        var pic = _loading ? null : GetIconPicture();
        bool hasSlot = _loading || pic != null;

        string text = DisplayText;
        bool hasText = !string.IsNullOrEmpty(text);
        var font = GetFont();
        float textW = hasText ? font.MeasureText(text) : 0;

        float total = textW + (hasSlot ? iconPx : 0) + (hasSlot && hasText ? gap : 0);
        float x = (float)Math.Round(body.MidX - total / 2f);
        float iconY = body.MidY - iconPx / 2f;

        if (_loading)
        {
            DrawSpinner(canvas, x, iconY, iconPx, fg);
            x += iconPx + (hasText ? gap : 0);
        }
        else if (pic != null)
        {
            DrawIcon(canvas, pic, x, iconY, iconPx, fg);
            x += iconPx + (hasText ? gap : 0);
        }

        if (hasText)
        {
            var m = font.Metrics;
            float baseline = body.MidY - (m.Ascent + m.Descent) / 2f;   // centraliza na vertical
            using var tp = new SKPaint { IsAntialias = true, Color = fg };
            canvas.DrawText(text, x, baseline, font, tp);
        }
    }

    // O SVG é parseado UMA vez em preto; a cor final é aplicada na hora de desenhar
    // com um filtro de cor. Por isso o ícone anima de cor junto com o botão.
    void DrawIcon(SKCanvas canvas, SKPicture pic, float x, float y, float size, SKColor color)
    {
        var cull = pic.CullRect;
        float cw = cull.Width > 0 ? cull.Width : 24f;
        float ch = cull.Height > 0 ? cull.Height : 24f;

        using var filter = SKColorFilter.CreateBlendMode(color, SKBlendMode.SrcIn);
        using var layer = new SKPaint { ColorFilter = filter };

        canvas.SaveLayer(layer);
        canvas.Translate(x, y);
        canvas.Scale(size / cw, size / ch);
        canvas.Translate(-cull.Left, -cull.Top);
        canvas.DrawPicture(pic);
        canvas.Restore();
    }

    void DrawSpinner(SKCanvas canvas, float x, float y, float size, SKColor color)
    {
        float angle = (_clock.ElapsedMilliseconds % 900) / 900f * 360f;
        float thick = Math.Max(2f, size / 8f);
        var r = new SKRect(x + thick / 2, y + thick / 2, x + size - thick / 2, y + size - thick / 2);

        using var track = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = thick,
            Color = color.WithAlpha(60)
        };
        canvas.DrawOval(r, track);

        using var arc = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = thick,
            StrokeCap = SKStrokeCap.Round,
            Color = color
        };
        canvas.DrawArc(r, angle, 90, false, arc);
    }

    // ---------- Cores (mesma lógica do ThemedButton) ----------

    (SKColor bg, SKColor fg, SKColor border) GetColors()
    {
        var p = Theme.Colors;

        if (!Enabled)
            return (Sk(p.DisabledBg), Sk(p.DisabledText), Sk(Color.Transparent));

        bool hover = _hover && !_loading;
        bool pressed = _pressed && !_loading;

        var (bg, fg, border) = VariantColors(p, hover, pressed);

        if (_hasCustomBack)
        {
            var c = base.BackColor;
            bg = pressed ? Shift(c, 0.20f) : hover ? Shift(c, 0.10f) : c;
            if (!_hasCustomFore)
                fg = Luminance(c) > 0.6f ? Color.FromArgb(17, 17, 17) : Color.White;
        }

        if (_hasCustomFore)
        {
            fg = base.ForeColor;
            if (_variant == ButtonVariant.Outline) border = fg;
        }

        return (Sk(bg), Sk(fg), Sk(border));
    }

    (Color bg, Color fg, Color border) VariantColors(Palette p, bool hover, bool pressed)
    {
        switch (_variant)
        {
            case ButtonVariant.Danger:
                return (pressed ? p.DangerPressed : hover ? p.DangerHover : p.Danger,
                        p.OnPrimary, Color.Transparent);
            case ButtonVariant.Secondary:
                return (pressed ? p.Border : hover ? p.SurfaceHover : p.Surface, p.Text, p.Border);
            case ButtonVariant.Outline:
                var fill = pressed ? Color.FromArgb(40, p.Primary)
                         : hover ? Color.FromArgb(20, p.Primary) : Color.Transparent;
                return (fill, p.Primary, p.Primary);
            case ButtonVariant.Ghost:
                return (pressed ? p.Border : hover ? p.SurfaceHover : Color.Transparent,
                        p.Text, Color.Transparent);
            default:
                return (pressed ? p.PrimaryPressed : hover ? p.PrimaryHover : p.Primary,
                        p.OnPrimary, Color.Transparent);
        }
    }

    static SKColor Sk(Color c) => new SKColor(c.R, c.G, c.B, c.A);
    static float Luminance(Color c) => (0.299f * c.R + 0.587f * c.G + 0.114f * c.B) / 255f;

    static Color Shift(Color c, float amount)
    {
        var target = Luminance(c) > 0.5f ? Color.Black : Color.White;
        return Color.FromArgb(c.A,
            (int)(c.R + (target.R - c.R) * amount),
            (int)(c.G + (target.G - c.G) * amount),
            (int)(c.B + (target.B - c.B) * amount));
    }

    // ---------- Ícone e fonte (cache) ----------

    SKPicture? GetIconPicture()
    {
        var svg = EffectiveSvg;
        if (string.IsNullOrWhiteSpace(svg)) return null;
        if (_svgKey == svg) return _svg?.Picture;   // mesmo SVG: reaproveita (ou lembra que falhou)

        _svg?.Dispose();
        _svg = null;
        _svgKey = svg;
        try
        {
            var src = svg.Replace("currentColor", "#000000");
            if (!src.Contains(" width="))
                src = src.Replace("<svg ", "<svg width=\"24\" height=\"24\" ");   // tamanho explícito

            var sk = new SKSvg();
            sk.FromSvg(src);
            if (sk.Picture == null) Debug.WriteLine("SkiaButton: o SVG não gerou imagem.");
            _svg = sk;
        }
        catch (Exception ex)
        {
            Debug.WriteLine("SkiaButton: falha ao ler o SVG - " + ex);
        }
        return _svg?.Picture;
    }

    SKFont GetFont()
    {
        if (_font != null) return _font;
        _tf = SKTypeface.FromFamilyName(Font.FontFamily.Name,
                Font.Bold ? SKFontStyle.Bold : SKFontStyle.Normal);
        _font = new SKFont(_tf, Font.SizeInPoints * DeviceDpi / 72f)
        {
            Subpixel = true,
            Edging = SKFontEdging.Antialias
        };
        return _font;
    }

    void ResetFont()
    {
        _font?.Dispose(); _font = null;
        _tf?.Dispose(); _tf = null;
    }
}