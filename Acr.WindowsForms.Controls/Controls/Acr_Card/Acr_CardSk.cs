using Acr.WindowsForms.Controls.Themes;
using SkiaSharp;
using SkiaSharp.Views.Desktop;
using Svg.Skia;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing.Drawing2D;       // prévia do designer (GDI+)
using System.Windows.Forms.Design;
using Timer = System.Windows.Forms.Timer;

namespace Acr.WindowsForms.Controls.Controls.Acr_Card;

public enum CardAccentPosition { None, Left, Top }

/// <summary>
/// Card/Panel em Skia: fundo, borda, cantos arredondados, sombra, faixa de destaque,
/// cabeçalho (ícone SVG + título + subtítulo + divisor) e elevação no hover.
/// Aceita controles filhos (use Dock/TableLayout ou posicione abaixo do cabeçalho).
/// </summary>
[DefaultProperty("Title")]
[Designer(typeof(ParentControlDesigner))]
public class Acr_CardSk : SKControl
{
    // ---- estado das propriedades ----
    string _title = "", _subtitle = "", _svgIcon = "";
    int _iconSize = 20, _headerHeight = 48, _radius = -1, _borderWidth = 1, _shadowSize = 8, _accentWidth = 4;
    bool _showDivider = true, _hoverable;
    Color _cardColor = Color.Empty, _borderColor = Color.Empty, _shadowColor = Color.Empty, _accentColor = Color.Empty,
          _titleColor = Color.Empty, _subtitleColor = Color.Empty, _iconColor = Color.Empty, _dividerColor = Color.Empty;
    CardAccentPosition _accentPos = CardAccentPosition.None;

    // ---- hover (mesmo padrão do botão: relógio único baseado em tempo) ----
    readonly Stopwatch _clock = Stopwatch.StartNew();
    readonly Timer _timer = new() { Interval = 15 };
    float _hoverT;
    long _lastTick;
    const float HoverMs = 160f;

    // ---- cache de ícone e fontes ----
    SKSvg? _svg;
    string _svgKey = "";
    SKTypeface? _tfBold, _tfReg;
    SKFont? _titleFont, _subFont;
    string _fontKey = "";

    public Acr_CardSk()
    {
        Size = new Size(320, 180);
        Font = new Font("Segoe UI", 9.5f);

        _timer.Tick += OnTick;
        Theme.Changed += OnThemeChanged;
        ApplyTheme();
    }

    protected override Padding DefaultPadding => new(12);

    // =====================================================================
    //  PROPRIEDADES
    // =====================================================================

    [Category("Acr Card"), DefaultValue("")]
    public string Title { get => _title; set => Set(ref _title, value ?? "", true); }

    [Category("Acr Card"), DefaultValue("")]
    public string Subtitle { get => _subtitle; set => Set(ref _subtitle, value ?? "", true); }

    /// <summary>Markup SVG do ícone do cabeçalho (pintado com IconColor, ou Primary do tema).</summary>
    [Category("Acr Card"), DefaultValue("")]
    public string SvgIcon { get => _svgIcon; set => Set(ref _svgIcon, value ?? "", true); }

    [Category("Acr Card"), DefaultValue(20)]
    public int IconSize { get => _iconSize; set => Set(ref _iconSize, Math.Max(8, value)); }

    [Category("Acr Card"), DefaultValue(48)]
    public int HeaderHeight { get => _headerHeight; set => Set(ref _headerHeight, Math.Max(24, value), true); }

    [Category("Acr Card"), DefaultValue(true)]
    public bool ShowDivider { get => _showDivider; set => Set(ref _showDivider, value); }

    /// <summary>-1 = usa Theme.BorderRadius.</summary>
    [Category("Acr Card"), DefaultValue(-1)]
    public int Radius { get => _radius; set => Set(ref _radius, value); }

    [Category("Acr Card"), DefaultValue(1)]
    public int BorderWidth { get => _borderWidth; set => Set(ref _borderWidth, Math.Max(0, value), true); }

    [Category("Acr Card"), DefaultValue(typeof(Color), "")]
    public Color BorderColor { get => _borderColor; set => Set(ref _borderColor, value); }

    /// <summary>Color.Empty = usa Palette.Surface do tema.</summary>
    [Category("Acr Card"), DefaultValue(typeof(Color), "")]
    public Color CardColor
    {
        get => _cardColor;
        set { if (_cardColor == value) return; _cardColor = value; ApplyTheme(); }
    }

    /// <summary>Tamanho da sombra em px (0 = sem sombra). O espaço da sombra fica reservado dentro do controle.</summary>
    [Category("Acr Card"), DefaultValue(8)]
    public int ShadowSize { get => _shadowSize; set => Set(ref _shadowSize, Math.Max(0, value), true); }

    [Category("Acr Card"), DefaultValue(typeof(Color), "")]
    public Color ShadowColor { get => _shadowColor; set => Set(ref _shadowColor, value); }

    [Category("Acr Card"), DefaultValue(CardAccentPosition.None)]
    public CardAccentPosition AccentPosition { get => _accentPos; set => Set(ref _accentPos, value); }

    [Category("Acr Card"), DefaultValue(4)]
    public int AccentWidth { get => _accentWidth; set => Set(ref _accentWidth, Math.Max(1, value)); }

    /// <summary>Color.Empty = usa Palette.Primary.</summary>
    [Category("Acr Card"), DefaultValue(typeof(Color), "")]
    public Color AccentColor { get => _accentColor; set => Set(ref _accentColor, value); }

    /// <summary>Color.Empty = usa Palette.Text do tema.</summary>
    [Category("Acr Card"), DefaultValue(typeof(Color), "")]
    public Color TitleColor { get => _titleColor; set => Set(ref _titleColor, value); }

    /// <summary>Color.Empty = usa Palette.TextMuted do tema.</summary>
    [Category("Acr Card"), DefaultValue(typeof(Color), "")]
    public Color SubtitleColor { get => _subtitleColor; set => Set(ref _subtitleColor, value); }

    /// <summary>Color.Empty = usa Palette.Primary do tema.</summary>
    [Category("Acr Card"), DefaultValue(typeof(Color), "")]
    public Color IconColor { get => _iconColor; set => Set(ref _iconColor, value); }

    /// <summary>Cor da linha entre cabeçalho e conteúdo. Color.Empty = usa Palette.Border.</summary>
    [Category("Acr Card"), DefaultValue(typeof(Color), "")]
    public Color DividerColor { get => _dividerColor; set => Set(ref _dividerColor, value); }

    /// <summary>Eleva a sombra e destaca a borda quando o mouse está sobre o card.</summary>
    [Category("Acr Card"), DefaultValue(false)]
    public bool Hoverable
    {
        get => _hoverable;
        set
        {
            if (_hoverable == value) return;
            _hoverable = value;
            if (!value) { _hoverT = 0; _timer.Stop(); Invalidate(); }
        }
    }

    // O tema controla estas duas; evita o designer gravar cor fixa no InitializeComponent
    bool ShouldSerializeBackColor() => false;
    bool ShouldSerializeForeColor() => false;

    // =====================================================================
    //  LAYOUT: área útil para os filhos (desconta sombra, borda, cabeçalho e Padding)
    // =====================================================================

    bool HasHeader => _title.Length > 0 || _subtitle.Length > 0 || _svgIcon.Length > 0;
    int HeaderH => HasHeader ? _headerHeight : 0;
    int EffRadius => _radius >= 0 ? _radius : Theme.BorderRadius;

    public override Rectangle DisplayRectangle
    {
        get
        {
            int edge = _shadowSize + _borderWidth;
            var p = Padding;
            int left = edge + p.Left;
            int top = edge + HeaderH + p.Top;
            int w = Math.Max(0, ClientSize.Width - left - edge - p.Right);
            int h = Math.Max(0, ClientSize.Height - top - edge - p.Bottom);
            return new Rectangle(left, top, w, h);
        }
    }

    protected override void OnPaddingChanged(EventArgs e)
    {
        base.OnPaddingChanged(e);
        Invalidate();
    }

    // =====================================================================
    //  TEMA
    // =====================================================================

    Color SurfaceColor => _cardColor.IsEmpty ? Theme.Colors.Surface : _cardColor;
    Color BorderCol => _borderColor.IsEmpty ? Theme.Colors.Border : _borderColor;
    Color AccentCol => _accentColor.IsEmpty ? Theme.Colors.Primary : _accentColor;
    Color TitleCol => _titleColor.IsEmpty ? Theme.Colors.Text : _titleColor;
    Color SubtitleCol => _subtitleColor.IsEmpty ? Theme.Colors.TextMuted : _subtitleColor;
    Color IconCol => _iconColor.IsEmpty ? Theme.Colors.Primary : _iconColor;
    Color DividerCol => _dividerColor.IsEmpty ? Theme.Colors.Border : _dividerColor;

    void ApplyTheme()
    {
        // filhos (Label etc.) herdam estas cores
        base.BackColor = SurfaceColor;
        base.ForeColor = Theme.Colors.Text;
        Invalidate();
    }

    void OnThemeChanged(object? s, EventArgs e)
    {
        if (IsDisposed) return;
        if (InvokeRequired && IsHandleCreated) BeginInvoke(ApplyTheme);
        else ApplyTheme();
    }

    protected override void OnParentChanged(EventArgs e) { base.OnParentChanged(e); Invalidate(); }
    protected override void OnParentBackColorChanged(EventArgs e) { base.OnParentBackColorChanged(e); Invalidate(); }

    /// <summary>Cor atrás do card (cantos arredondados e sombra se misturam com ela).</summary>
    Color Backdrop()
    {
        for (var p = Parent; p != null; p = p.Parent)
        {
            if (p is Acr_CardSk c) return c.SurfaceColor;
            if (p.BackColor.A == 255) return p.BackColor;
        }
        return Theme.Colors.Background;
    }

    // =====================================================================
    //  HOVER
    // =====================================================================

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        if (!_hoverable) return;
        _lastTick = _clock.ElapsedMilliseconds;
        _timer.Start();
    }

    void OnTick(object? s, EventArgs e)
    {
        long now = _clock.ElapsedMilliseconds;
        float dt = now - _lastTick;
        _lastTick = now;

        // Faz polling do cursor: o MouseLeave do card dispara ao entrar num filho,
        // então checar a posição evita o hover "piscar".
        bool inside = _hoverable && Enabled && IsHandleCreated &&
                      ClientRectangle.Contains(PointToClient(Cursor.Position));

        float target = inside ? 1f : 0f;
        float step = dt / HoverMs;
        float old = _hoverT;
        _hoverT = target > _hoverT ? Math.Min(target, _hoverT + step) : Math.Max(target, _hoverT - step);

        if (_hoverT != old) Invalidate();
        if (!inside && _hoverT == 0f) _timer.Stop();
    }

    // =====================================================================
    //  PINTURA (Skia)
    // =====================================================================

    protected override void OnPaintSurface(SKPaintSurfaceEventArgs e)
    {
        var canvas = e.Surface.Canvas;
        var pal = Theme.Colors;
        canvas.Clear(Backdrop().ToSKColor());

        float hv = _hoverT * _hoverT * (3f - 2f * _hoverT);   // ease in-out
        float inset = _shadowSize;
        var rect = new SKRect(inset, inset, Width - inset, Height - inset);
        if (rect.Width <= 0 || rect.Height <= 0) return;

        float r = Math.Min(EffRadius, Math.Min(rect.Width, rect.Height) / 2f);
        var rr = new SKRoundRect(rect, r, r);
        var fill = SurfaceColor.ToSKColor();

        // 1) fundo + sombra
        using (var paint = new SKPaint { IsAntialias = true, Color = fill })
        {
            if (_shadowSize > 0)
            {
                var sc = _shadowColor.IsEmpty
                    ? new SKColor(0, 0, 0, (byte)(Theme.IsDark ? 120 : 38))
                    : _shadowColor.ToSKColor();
                float sigma = _shadowSize / 3.5f * (1f + 0.3f * hv);
                float dy = _shadowSize / 4f * (1f + hv);
                paint.ImageFilter = SKImageFilter.CreateDropShadow(0, dy, sigma, sigma, sc);
            }
            canvas.DrawRoundRect(rr, paint);
        }

        // 2) borda (no hover tende para a cor Primary)
        if (_borderWidth > 0)
        {
            var bc = BorderCol.ToSKColor();
            bc = Lerp(bc, pal.Primary.ToSKColor(), hv * 0.8f);
            float half = _borderWidth / 2f;
            var br = new SKRect(rect.Left + half, rect.Top + half, rect.Right - half, rect.Bottom - half);
            float brad = Math.Max(0, r - half);
            using var bp = new SKPaint
            {
                IsAntialias = true,
                Style = SKPaintStyle.Stroke,
                StrokeWidth = _borderWidth,
                Color = bc
            };
            canvas.DrawRoundRect(br, brad, brad, bp);
        }

        // 3) faixa de destaque (recortada pelo contorno arredondado)
        if (_accentPos != CardAccentPosition.None)
        {
            var ac = AccentCol.ToSKColor();
            canvas.Save();
            canvas.ClipRoundRect(rr, SKClipOperation.Intersect, true);
            var ar = _accentPos == CardAccentPosition.Left
                ? new SKRect(rect.Left, rect.Top, rect.Left + _accentWidth, rect.Bottom)
                : new SKRect(rect.Left, rect.Top, rect.Right, rect.Top + _accentWidth);
            using var ap = new SKPaint { IsAntialias = true, Color = ac };
            canvas.DrawRect(ar, ap);
            canvas.Restore();
        }

        // 4) cabeçalho
        if (HasHeader) DrawHeader(canvas, rect, pal);
    }

    void DrawHeader(SKCanvas canvas, SKRect rect, Palette pal)
    {
        EnsureFonts();
        EnsureSvg();

        float bandTop = rect.Top;
        float bandH = _headerHeight;
        float cy = bandTop + bandH / 2f;
        float x = rect.Left + (_accentPos == CardAccentPosition.Left ? _accentWidth : 0) + 16f;
        float right = rect.Right - 16f;

        // ícone
        if (_svg?.Picture is { } pic)
        {
            var cull = pic.CullRect;
            if (cull.Width > 0 && cull.Height > 0)
            {
                float sc = Math.Min(_iconSize / cull.Width, _iconSize / cull.Height);
                using var lp = new SKPaint
                {
                    ColorFilter = SKColorFilter.CreateBlendMode(IconCol.ToSKColor(), SKBlendMode.SrcIn)
                };
                canvas.SaveLayer(lp);
                canvas.Translate(x - cull.Left * sc, cy - _iconSize / 2f - cull.Top * sc);
                canvas.Scale(sc);
                canvas.DrawPicture(pic);
                canvas.Restore();
            }
            x += _iconSize + 10f;
        }

        // textos (título e subtítulo centralizados verticalmente como um bloco)
        if (_titleFont != null && _subFont != null && right > x)
        {
            var tm = _titleFont.Metrics;
            var sm = _subFont.Metrics;
            bool hasSub = _subtitle.Length > 0;
            bool hasTitle = _title.Length > 0;

            float tH = hasTitle ? tm.Descent - tm.Ascent : 0;
            float sH = hasSub ? sm.Descent - sm.Ascent : 0;
            float gap = hasTitle && hasSub ? 2f : 0f;
            float top = cy - (tH + gap + sH) / 2f;

            canvas.Save();
            canvas.ClipRect(new SKRect(x, bandTop, right, bandTop + bandH));

            if (hasTitle)
            {
                using var tp = new SKPaint { IsAntialias = true, Color = TitleCol.ToSKColor() };
                canvas.DrawText(_title, x, top - tm.Ascent, _titleFont, tp);
            }
            if (hasSub)
            {
                using var sp = new SKPaint { IsAntialias = true, Color = SubtitleCol.ToSKColor() };
                canvas.DrawText(_subtitle, x, top + tH + gap - sm.Ascent, _subFont, sp);
            }
            canvas.Restore();
        }

        // divisor
        if (_showDivider)
        {
            float y = rect.Top + _headerHeight + 0.5f;
            using var dp = new SKPaint
            {
                IsAntialias = false,
                Style = SKPaintStyle.Stroke,
                StrokeWidth = 1,
                Color = DividerCol.ToSKColor()
            };
            canvas.DrawLine(rect.Left + _borderWidth, y, rect.Right - _borderWidth, y, dp);
        }
    }

    void EnsureFonts()
    {
        string key = $"{Font.FontFamily.Name}|{Font.SizeInPoints}|{DeviceDpi}";
        if (key == _fontKey && _titleFont != null) return;
        _fontKey = key;

        _titleFont?.Dispose(); _subFont?.Dispose(); _tfBold?.Dispose(); _tfReg?.Dispose();

        float px = Font.SizeInPoints * DeviceDpi / 72f;
        _tfBold = SKTypeface.FromFamilyName(Font.FontFamily.Name, SKFontStyle.Bold);
        _tfReg = SKTypeface.FromFamilyName(Font.FontFamily.Name, SKFontStyle.Normal);
        _titleFont = new SKFont(_tfBold, px * 1.1f) { Subpixel = true };
        _subFont = new SKFont(_tfReg, px * 0.9f) { Subpixel = true };
    }

    void EnsureSvg()
    {
        if (_svgKey == _svgIcon) return;
        _svgKey = _svgIcon;
        _svg?.Dispose();
        _svg = null;
        if (string.IsNullOrWhiteSpace(_svgIcon)) return;
        try
        {
            var s = new SKSvg();
            s.FromSvg(_svgIcon);
            _svg = s;
        }
        catch { /* SVG inválido: só não desenha o ícone */ }
    }

    // =====================================================================
    //  PRÉVIA DO DESIGNER (GDI+)
    // =====================================================================

    // DesignMode sozinho falha em alguns cenários do designer (controle aninhado, designer fora do processo)
    bool InDesigner => DesignMode
        || LicenseManager.UsageMode == LicenseUsageMode.Designtime
        || (Site?.DesignMode ?? false);

    protected override void OnPaint(PaintEventArgs e)
    {
        if (InDesigner) { PaintDesign(e.Graphics); return; }
        base.OnPaint(e);
    }

    void PaintDesign(Graphics g)
    {
        g.Clear(Backdrop());
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var rect = new RectangleF(_shadowSize, _shadowSize,
            Math.Max(1, Width - 2 * _shadowSize - 1), Math.Max(1, Height - 2 * _shadowSize - 1));
        float r = EffRadius;

        // sombra aproximada (3 camadas translúcidas)
        for (int i = _shadowSize > 0 ? 3 : 0; i >= 1; i--)
        {
            var sr = rect;
            float grow = i * _shadowSize / 4f;
            sr.Inflate(grow, grow);
            sr.Offset(0, _shadowSize / 4f);
            using var sp = RoundedPath(sr, r + grow);
            using var sb = new SolidBrush(Color.FromArgb(Theme.IsDark ? 28 : 12, 0, 0, 0));
            g.FillPath(sb, sp);
        }

        // fundo + borda
        using var path = RoundedPath(rect, r);
        using (var b = new SolidBrush(SurfaceColor)) g.FillPath(b, path);
        if (_borderWidth > 0)
            using (var pen = new Pen(BorderCol, _borderWidth)) g.DrawPath(pen, path);

        // faixa de destaque (recortada pelo contorno arredondado)
        if (_accentPos != CardAccentPosition.None)
        {
            var state = g.Save();
            g.SetClip(path, CombineMode.Intersect);
            var ar = _accentPos == CardAccentPosition.Left
                ? new RectangleF(rect.Left, rect.Top, _accentWidth, rect.Height)
                : new RectangleF(rect.Left, rect.Top, rect.Width, _accentWidth);
            using (var ab = new SolidBrush(AccentCol)) g.FillRectangle(ab, ar);
            g.Restore(state);
        }

        if (!HasHeader) return;

        float x = rect.Left + (_accentPos == CardAccentPosition.Left ? _accentWidth : 0) + 16f;
        float right = rect.Right - 16f;
        float cy = rect.Top + _headerHeight / 2f;

        // ícone (renderiza o SVG via Skia; se o Skia não carregar no designer, mostra um quadrado no lugar)
        if (_svgIcon.Length > 0)
        {
            using var ico = DesignIcon();
            if (ico != null)
                g.DrawImage(ico, x, cy - _iconSize / 2f, _iconSize, _iconSize);
            else
                using (var pen = new Pen(IconCol, 2))
                    g.DrawRectangle(pen, x, cy - _iconSize / 2f, _iconSize, _iconSize);
            x += _iconSize + 10f;
        }

        // título e subtítulo
        if (right > x)
        {
            using var tf = new Font(Font.FontFamily, Font.Size * 1.1f, FontStyle.Bold);
            using var sf = new Font(Font.FontFamily, Font.Size * 0.9f, FontStyle.Regular);
            bool hasT = _title.Length > 0, hasS = _subtitle.Length > 0;
            int tH = hasT ? tf.Height : 0, sH = hasS ? sf.Height : 0;
            float top = cy - (tH + sH) / 2f;
            int w = (int)(right - x);
            var fl = TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            if (hasT) TextRenderer.DrawText(g, _title, tf, new Rectangle((int)x, (int)top, w, tH), TitleCol, fl);
            if (hasS) TextRenderer.DrawText(g, _subtitle, sf, new Rectangle((int)x, (int)top + tH, w, sH), SubtitleCol, fl);
        }

        // divisor
        if (_showDivider)
        {
            float y = rect.Top + _headerHeight + 0.5f;
            using var dp = new Pen(DividerCol);
            g.DrawLine(dp, rect.Left + _borderWidth, y, rect.Right - _borderWidth, y);
        }
    }

    Bitmap? DesignIcon()
    {
        try
        {
            using var svg = new SKSvg();
            var pic = svg.FromSvg(_svgIcon);
            if (pic == null) return null;
            var cull = pic.CullRect;
            if (cull.Width <= 0 || cull.Height <= 0) return null;

            float sc = Math.Min(_iconSize / cull.Width, _iconSize / cull.Height);
            using var bmp = new SKBitmap(_iconSize, _iconSize);
            using var canvas = new SKCanvas(bmp);
            canvas.Clear(SKColors.Transparent);
            using var lp = new SKPaint
            {
                ColorFilter = SKColorFilter.CreateBlendMode(IconCol.ToSKColor(), SKBlendMode.SrcIn)
            };
            canvas.SaveLayer(lp);
            canvas.Translate(-cull.Left * sc, -cull.Top * sc);
            canvas.Scale(sc);
            canvas.DrawPicture(pic);
            canvas.Restore();
            return bmp.ToBitmap();
        }
        catch { return null; }
    }

    static GraphicsPath RoundedPath(RectangleF r, float radius)
    {
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        var p = new GraphicsPath();
        if (d <= 0) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    // =====================================================================
    //  HELPERS
    // =====================================================================

    void Set<T>(ref T field, T value, bool relayout = false)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        if (relayout) PerformLayout();
        Invalidate();
    }

    static SKColor Lerp(SKColor a, SKColor b, float t) => new(
        (byte)(a.Red + (b.Red - a.Red) * t),
        (byte)(a.Green + (b.Green - a.Green) * t),
        (byte)(a.Blue + (b.Blue - a.Blue) * t),
        (byte)(a.Alpha + (b.Alpha - a.Alpha) * t));

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Theme.Changed -= OnThemeChanged;
            _timer.Stop();
            _timer.Dispose();
            _svg?.Dispose();
            _titleFont?.Dispose(); _subFont?.Dispose();
            _tfBold?.Dispose(); _tfReg?.Dispose();
        }
        base.Dispose(disposing);
    }
}