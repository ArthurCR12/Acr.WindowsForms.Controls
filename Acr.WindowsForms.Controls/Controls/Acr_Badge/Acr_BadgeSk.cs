using Acr.WindowsForms.Controls.Themes;
using SkiaSharp;
using SkiaSharp.Views.Desktop;
using Svg.Skia;
using System.ComponentModel;
using System.Drawing.Drawing2D;       // prévia do designer (GDI+)

namespace Acr.WindowsForms.Controls.Controls.Acr_Badge;

public enum BadgeVariant { Neutral, Primary, Success, Warning, Danger, Info, Custom }
public enum BadgeStyle { Soft, Solid, Outline }

/// <summary>
/// Etiqueta de status em Skia (Ativo, Pendente, Cancelado...).
/// Variantes de cor, 3 estilos (Soft/Solid/Outline), ponto de status, ícone SVG e botão de fechar.
/// </summary>
[DefaultProperty("Text")]
[DefaultEvent("CloseClick")]
public class Acr_BadgeSk : SKControl
{
    // ---- propriedades ----
    string _text = "Badge", _svgIcon = "";
    BadgeVariant _variant = BadgeVariant.Neutral;
    BadgeStyle _style = BadgeStyle.Soft;
    bool _pill = true, _showDot, _closable, _auto = true;
    int _radius = -1, _iconSize = 14, _badgeHeight = 22;
    Color _badgeColor = Color.Empty, _textColor = Color.Empty;

    // ---- layout (px) ----
    const float PadH = 10f, Gap = 6f, DotSize = 6f, CloseSize = 14f;

    // ---- estado do botão fechar ----
    bool _closeHover, _closeDown;

    // ---- cache de fonte e ícone ----
    SKTypeface? _tf;
    SKFont? _font;
    string _fontKey = "";
    SKSvg? _svg;
    string _svgKey = "";

    public event EventHandler? CloseClick;

    public Acr_BadgeSk()
    {
        SetStyle(ControlStyles.Selectable, false);
        TabStop = false;
        Font = new Font("Segoe UI", 8.5f);
        Size = new Size(64, _badgeHeight);

        Theme.Changed += OnThemeChanged;
        ApplyAutoSize();
    }

    // =====================================================================
    //  PROPRIEDADES
    // =====================================================================

    [Browsable(true), EditorBrowsable(EditorBrowsableState.Always)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [Category("Acr Badge"), DefaultValue("Badge")]
    public override string Text
    {
        get => _text;
        set
        {
            value ??= "";
            if (_text == value) return;
            _text = value;
            base.Text = value;
            ApplyAutoSize();
            Invalidate();
        }
    }

    [Category("Acr Badge"), DefaultValue(BadgeVariant.Neutral)]
    public BadgeVariant Variant { get => _variant; set => Set(ref _variant, value); }

    [Category("Acr Badge"), DefaultValue(BadgeStyle.Soft)]
    public BadgeStyle Style { get => _style; set => Set(ref _style, value); }

    /// <summary>Cor principal quando Variant = Custom.</summary>
    [Category("Acr Badge"), DefaultValue(typeof(Color), "")]
    public Color BadgeColor { get => _badgeColor; set => Set(ref _badgeColor, value); }

    /// <summary>Color.Empty = a cor do texto vem da variante e do estilo.</summary>
    [Category("Acr Badge"), DefaultValue(typeof(Color), "")]
    public Color TextColor { get => _textColor; set => Set(ref _textColor, value); }

    /// <summary>Cantos totalmente arredondados (formato de pílula).</summary>
    [Category("Acr Badge"), DefaultValue(true)]
    public bool Pill { get => _pill; set => Set(ref _pill, value); }

    /// <summary>Usado quando Pill = false. -1 = usa Theme.BorderRadius.</summary>
    [Category("Acr Badge"), DefaultValue(-1)]
    public int Radius { get => _radius; set => Set(ref _radius, value); }

    [Category("Acr Badge"), DefaultValue(false)]
    public bool ShowDot { get => _showDot; set => Set(ref _showDot, value, true); }

    /// <summary>Markup SVG do ícone (pintado com a cor do texto).</summary>
    [Category("Acr Badge"), DefaultValue("")]
    public string SvgIcon { get => _svgIcon; set => Set(ref _svgIcon, value ?? "", true); }

    [Category("Acr Badge"), DefaultValue(14)]
    public int IconSize { get => _iconSize; set => Set(ref _iconSize, Math.Max(8, value), true); }

    /// <summary>Mostra o X; o clique dispara o evento CloseClick.</summary>
    [Category("Acr Badge"), DefaultValue(false)]
    public bool Closable { get => _closable; set => Set(ref _closable, value, true); }

    [Category("Acr Badge"), DefaultValue(22)]
    public int BadgeHeight { get => _badgeHeight; set => Set(ref _badgeHeight, Math.Max(14, value), true); }

    /// <summary>Largura ajustada automaticamente ao conteúdo (a altura vem de BadgeHeight).</summary>
    [Browsable(true), EditorBrowsable(EditorBrowsableState.Always)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [Category("Acr Badge"), DefaultValue(true)]
    public override bool AutoSize
    {
        get => _auto;
        set { if (_auto == value) return; _auto = value; ApplyAutoSize(); }
    }

    // =====================================================================
    //  TAMANHO AUTOMÁTICO
    // =====================================================================

    bool HasIcon => _svgIcon.Length > 0;
    int EffRadius => _radius >= 0 ? _radius : Theme.BorderRadius;

    struct Slots { public float Dot, Icon, Text, Close, Width; }

    Slots Slotify(float textW)
    {
        var s = new Slots();
        float x = PadH;
        if (_showDot) { s.Dot = x; x += DotSize + Gap; } else s.Dot = -1;
        if (HasIcon) { s.Icon = x; x += _iconSize + Gap; } else s.Icon = -1;
        s.Text = x;
        if (_text.Length > 0) x += textW;
        else if (x > PadH) x -= Gap;                 // sem texto: tira a folga final
        if (_closable) { if (x > PadH) x += Gap; s.Close = x; x += CloseSize; } else s.Close = -1;
        s.Width = x + PadH;
        return s;
    }

    float MeasureTextW()
    {
        if (_text.Length == 0) return 0;
        if (!InDesigner)
        {
            try { EnsureFont(); return _font!.MeasureText(_text); } catch { /* cai para o GDI */ }
        }
        using var f = new Font(Font.FontFamily, Font.Size, FontStyle.Bold);
        return TextRenderer.MeasureText(_text, f, new Size(int.MaxValue, int.MaxValue),
            TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
    }

    Size Preferred() => new((int)Math.Ceiling(Slotify(MeasureTextW()).Width), _badgeHeight);

    public override Size GetPreferredSize(Size proposedSize) => Preferred();

    void ApplyAutoSize()
    {
        if (_auto) Size = Preferred();   // o SetBoundsCore abaixo garante o valor final
    }

    protected override void SetBoundsCore(int x, int y, int width, int height, BoundsSpecified specified)
    {
        if (_auto)
        {
            var p = Preferred();
            width = p.Width;
            height = p.Height;
        }
        base.SetBoundsCore(x, y, width, height, specified);
    }

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        ApplyAutoSize();
    }

    // =====================================================================
    //  TEMA E CORES
    // =====================================================================

    void OnThemeChanged(object? s, EventArgs e)
    {
        if (IsDisposed) return;
        if (InvokeRequired && IsHandleCreated) BeginInvoke(Invalidate);
        else Invalidate();
    }

    protected override void OnParentChanged(EventArgs e) { base.OnParentChanged(e); Invalidate(); }
    protected override void OnParentBackColorChanged(EventArgs e) { base.OnParentBackColorChanged(e); Invalidate(); }

    Color Backdrop()
    {
        for (var p = Parent; p != null; p = p.Parent)
            if (p.BackColor.A == 255) return p.BackColor;
        return Theme.Colors.Background;
    }

    static Color C(string hex) => ColorTranslator.FromHtml(hex);

    /// <summary>Cor principal e cor de texto "forte" da variante, já considerando dark/light.</summary>
    (Color main, Color text) VariantColors()
    {
        var pal = Theme.Colors;
        bool dark = Theme.IsDark;
        return _variant switch
        {
            BadgeVariant.Primary => (pal.Primary, pal.PrimaryHover),
            BadgeVariant.Danger => (pal.Danger, pal.DangerHover),
            BadgeVariant.Success => dark ? (C("#22C55E"), C("#86EFAC")) : (C("#16A34A"), C("#15803D")),
            BadgeVariant.Warning => dark ? (C("#F59E0B"), C("#FCD34D")) : (C("#D97706"), C("#B45309")),
            BadgeVariant.Info => dark ? (C("#06B6D4"), C("#67E8F9")) : (C("#0891B2"), C("#0E7490")),
            BadgeVariant.Custom => _badgeColor.IsEmpty ? (pal.TextMuted, pal.TextMuted) : (_badgeColor, _badgeColor),
            _ => (pal.TextMuted, pal.TextMuted)
        };
    }

    struct Resolved { public Color Bg, Fg, Border, Dot; }

    Resolved Resolve()
    {
        var (main, txt) = VariantColors();
        var r = new Resolved { Dot = main, Border = Color.Transparent };

        switch (_style)
        {
            case BadgeStyle.Solid:
                r.Bg = main;
                r.Fg = Luminance(main) > 0.6 ? C("#0F172A") : Color.White;
                r.Dot = r.Fg;
                break;
            case BadgeStyle.Outline:
                r.Bg = Color.Transparent;
                r.Fg = txt;
                r.Border = main;
                break;
            default: // Soft
                r.Bg = Color.FromArgb(Theme.IsDark ? 0x33 : 0x1F, main);
                r.Fg = txt;
                break;
        }

        if (!_textColor.IsEmpty) r.Fg = _textColor;
        return r;
    }

    static double Luminance(Color c) => (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255.0;

    // =====================================================================
    //  MOUSE (botão fechar)
    // =====================================================================

    RectangleF CloseRect()
    {
        float x = Width - PadH - CloseSize;
        return new RectangleF(x, (Height - CloseSize) / 2f, CloseSize, CloseSize);
    }

    bool OverClose(Point p) => _closable && CloseRect().Contains(p);

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        bool hit = OverClose(e.Location);
        if (hit == _closeHover) return;
        _closeHover = hit;
        Cursor = hit ? Cursors.Hand : Cursors.Default;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (!_closeHover) return;
        _closeHover = false;
        Cursor = Cursors.Default;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        _closeDown = e.Button == MouseButtons.Left && OverClose(e.Location);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        bool fire = _closeDown && OverClose(e.Location);
        _closeDown = false;
        if (fire) CloseClick?.Invoke(this, EventArgs.Empty);
    }

    // =====================================================================
    //  PINTURA (Skia)
    // =====================================================================

    protected override void OnPaintSurface(SKPaintSurfaceEventArgs e)
    {
        var canvas = e.Surface.Canvas;
        canvas.Clear(Backdrop().ToSKColor());

        float w = Width, h = Height;
        if (w <= 0 || h <= 0) return;

        EnsureFont();
        EnsureSvg();

        var c = Resolve();
        float r = _pill ? h / 2f : Math.Min(EffRadius, h / 2f);

        // fundo
        if (c.Bg.A > 0)
        {
            using var bp = new SKPaint { IsAntialias = true, Color = c.Bg.ToSKColor() };
            canvas.DrawRoundRect(0, 0, w, h, r, r, bp);
        }

        // borda (Outline)
        if (c.Border.A > 0)
        {
            using var op = new SKPaint
            {
                IsAntialias = true,
                Style = SKPaintStyle.Stroke,
                StrokeWidth = 1,
                Color = c.Border.ToSKColor()
            };
            canvas.DrawRoundRect(0.5f, 0.5f, w - 1, h - 1, Math.Max(0, r - 0.5f), Math.Max(0, r - 0.5f), op);
        }

        var s = Slotify(_text.Length > 0 ? _font!.MeasureText(_text) : 0);
        float cy = h / 2f;
        var fg = c.Fg.ToSKColor();

        // ponto de status
        if (s.Dot >= 0)
        {
            using var dp = new SKPaint { IsAntialias = true, Color = c.Dot.ToSKColor() };
            canvas.DrawCircle(s.Dot + DotSize / 2f, cy, DotSize / 2f, dp);
        }

        // ícone
        if (s.Icon >= 0 && _svg?.Picture is { } pic)
        {
            var cull = pic.CullRect;
            if (cull.Width > 0 && cull.Height > 0)
            {
                float sc = Math.Min(_iconSize / cull.Width, _iconSize / cull.Height);
                using var lp = new SKPaint { ColorFilter = SKColorFilter.CreateBlendMode(fg, SKBlendMode.SrcIn) };
                canvas.SaveLayer(lp);
                canvas.Translate(s.Icon - cull.Left * sc, cy - _iconSize / 2f - cull.Top * sc);
                canvas.Scale(sc);
                canvas.DrawPicture(pic);
                canvas.Restore();
            }
        }

        // texto
        if (_text.Length > 0)
        {
            var m = _font!.Metrics;
            using var tp = new SKPaint { IsAntialias = true, Color = fg };
            canvas.DrawText(_text, s.Text, cy - (m.Ascent + m.Descent) / 2f, _font, tp);
        }

        // botão fechar
        if (s.Close >= 0)
        {
            var cr = CloseRect();
            float cx = cr.X + cr.Width / 2f;
            if (_closeHover)
            {
                using var hp = new SKPaint { IsAntialias = true, Color = fg.WithAlpha(0x30) };
                canvas.DrawCircle(cx, cy, CloseSize / 2f, hp);
            }
            using var xp = new SKPaint
            {
                IsAntialias = true,
                Style = SKPaintStyle.Stroke,
                StrokeWidth = 1.5f,
                StrokeCap = SKStrokeCap.Round,
                Color = fg
            };
            const float d = 3.2f;
            canvas.DrawLine(cx - d, cy - d, cx + d, cy + d, xp);
            canvas.DrawLine(cx - d, cy + d, cx + d, cy - d, xp);
        }
    }

    void EnsureFont()
    {
        string key = $"{Font.FontFamily.Name}|{Font.SizeInPoints}|{DeviceDpi}";
        if (key == _fontKey && _font != null) return;
        _fontKey = key;
        _font?.Dispose();
        _tf?.Dispose();
        _tf = SKTypeface.FromFamilyName(Font.FontFamily.Name,
            new SKFontStyle(SKFontStyleWeight.SemiBold, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright));
        _font = new SKFont(_tf, Font.SizeInPoints * DeviceDpi / 72f) { Subpixel = true };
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
            var sv = new SKSvg();
            sv.FromSvg(_svgIcon);
            _svg = sv;
        }
        catch { /* SVG inválido: só não desenha o ícone */ }
    }

    // =====================================================================
    //  PRÉVIA DO DESIGNER (GDI+)
    // =====================================================================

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

        float w = Width, h = Height;
        var c = Resolve();
        float r = _pill ? h / 2f : Math.Min(EffRadius, h / 2f);

        using var path = RoundedPath(new RectangleF(0, 0, w - 1, h - 1), r);
        if (c.Bg.A > 0) using (var b = new SolidBrush(c.Bg)) g.FillPath(b, path);
        if (c.Border.A > 0) using (var pen = new Pen(c.Border)) g.DrawPath(pen, path);

        using var f = new Font(Font.FontFamily, Font.Size, FontStyle.Bold);
        float tw = _text.Length > 0
            ? TextRenderer.MeasureText(_text, f, new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width
            : 0;
        var s = Slotify(tw);
        float cy = h / 2f;

        if (s.Dot >= 0)
            using (var db = new SolidBrush(c.Dot))
                g.FillEllipse(db, s.Dot, cy - DotSize / 2f, DotSize, DotSize);

        if (s.Icon >= 0)
        {
            using var ico = DesignIcon(c.Fg);
            if (ico != null) g.DrawImage(ico, s.Icon, cy - _iconSize / 2f, _iconSize, _iconSize);
            else using (var pen = new Pen(c.Fg, 1.5f))
                g.DrawRectangle(pen, s.Icon, cy - _iconSize / 2f, _iconSize, _iconSize);
        }

        if (_text.Length > 0)
        {
            var rect = new Rectangle((int)s.Text, 0, (int)Math.Ceiling(tw) + 2, (int)h);
            TextRenderer.DrawText(g, _text, f, rect, c.Fg,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }

        if (s.Close >= 0)
        {
            var cr = CloseRect();
            float cx = cr.X + cr.Width / 2f;
            const float d = 3.2f;
            using var pen = new Pen(c.Fg, 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawLine(pen, cx - d, cy - d, cx + d, cy + d);
            g.DrawLine(pen, cx - d, cy + d, cx + d, cy - d);
        }
    }

    Bitmap? DesignIcon(Color color)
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
                ColorFilter = SKColorFilter.CreateBlendMode(color.ToSKColor(), SKBlendMode.SrcIn)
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
        if (relayout) ApplyAutoSize();
        Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Theme.Changed -= OnThemeChanged;
            _svg?.Dispose();
            _font?.Dispose();
            _tf?.Dispose();
        }
        base.Dispose(disposing);
    }
}