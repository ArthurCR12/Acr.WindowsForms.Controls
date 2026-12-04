
using System.Diagnostics;
using System.Runtime.InteropServices;
using Acr.WindowsForms.Controls.Themes;
using SkiaSharp;
using Svg.Skia;

namespace Acr.WindowsForms.Controls.Controls.Acr_Toast;

public enum ToastType { Info, Success, Warning, Error }

public enum ToastPosition { TopLeft, TopCenter, TopRight, BottomLeft, BottomCenter, BottomRight }

/// <summary>Onde o toast é ancorado: na tela, dentro do formulário ou dentro de um controle.</summary>
public enum ToastTarget { Screen, Form, Control }

/// <summary>Configuração de um toast. Os valores padrão vêm das propriedades estáticas de <see cref="Toast"/>.</summary>
public sealed class ToastOptions
{
    public string Message { get; set; } = string.Empty;
    public string? Title { get; set; }
    public ToastType Type { get; set; } = ToastType.Info;

    /// <summary>Tempo na tela em milissegundos. 0 ou menos = só fecha por clique/botão.</summary>
    public int DurationMs { get; set; } = Acr_ToastSk.DefaultDurationMs;

    public ToastPosition Position { get; set; } = Acr_ToastSk.DefaultPosition;
    public ToastTarget Target { get; set; } = Acr_ToastSk.DefaultTarget;

    /// <summary>Controle de referência: define o formulário (Target = Form) ou o componente (Target = Control).</summary>
    public Control? Owner { get; set; }

    /// <summary>Ícone customizado: markup SVG (começa com "&lt;") ou caminho de um arquivo .svg. Null = ícone padrão do tipo.</summary>
    public string? IconSvg { get; set; }

    /// <summary>Pinta o SVG com a cor do tipo (bom para ícones monocromáticos). Use false para SVG colorido.</summary>
    public bool TintIcon { get; set; } = true;

    public bool ShowCloseButton { get; set; } = true;
    public bool CloseOnClick { get; set; } = true;

    /// <summary>Largura desejada em pixels lógicos (96 DPI). Reduz sozinha se a área de ancoragem for menor.</summary>
    public int Width { get; set; } = 360;

    public int MaxMessageLines { get; set; } = 4;
    public Action? Clicked { get; set; }
}

/// <summary>Notificações temporárias desenhadas com Skia, seguindo <see cref="Theme"/>.</summary>
public static class Acr_ToastSk
{
    public static int DefaultDurationMs { get; set; } = 4000;
    public static ToastPosition DefaultPosition { get; set; } = ToastPosition.BottomRight;
    public static ToastTarget DefaultTarget { get; set; } = ToastTarget.Screen;

    /// <summary>Máximo de toasts simultâneos por ancoragem; o mais antigo é fechado quando passa disso.</summary>
    public static int MaxVisible { get; set; } = 5;

    public static string FontFamily { get; set; } = "Segoe UI";

    /// <summary>SVG padrão por tipo (substitui o ícone interno). Ex.: Toast.TypeIcons[ToastType.Success] = "&lt;svg…".</summary>
    public static IDictionary<ToastType, string> TypeIcons { get; } = new Dictionary<ToastType, string>();

    public static void Show(ToastOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        // Permite chamar de qualquer thread.
        var ui = Application.OpenForms.Cast<Form>().FirstOrDefault(f => f.IsHandleCreated && !f.IsDisposed);
        if (ui is { InvokeRequired: true })
        {
            ui.BeginInvoke(new Action(() => ShowCore(options)));
            return;
        }
        ShowCore(options);
    }

    public static void Show(string message, string? title = null,
    ToastType type = ToastType.Info,
    Control? owner = null,
    int? durationMs = null,
    ToastPosition? position = null,
    ToastTarget? target = null,
    string? iconSvg = null)
    {
        var o = new ToastOptions
        {
            Message = message,
            Title = title,
            Type = type,
            Owner = owner,
            IconSvg = iconSvg,
            Target = target ?? (owner is not null
                ? ToastTarget.Form
                : DefaultTarget)
        };

        if (durationMs.HasValue) o.DurationMs = durationMs.Value;
        if (position.HasValue) o.Position = position.Value;

        Show(o);
    }

    public static void Success(string message, string? title = null, Control? owner = null) =>
        Show(message, title, ToastType.Success, owner);

    public static void Error(string message, string? title = null, Control? owner = null) =>
        Show(message, title, ToastType.Error, owner);

    public static void Warning(string message, string? title = null, Control? owner = null) =>
        Show(message, title, ToastType.Warning, owner);

    public static void Info(string message, string? title = null, Control? owner = null) =>
        Show(message, title, ToastType.Info, owner);

    public static void CloseAll() => ToastManager.CloseAll();

    private static void ShowCore(ToastOptions o)
    {
        var form = o.Owner?.FindForm()
                   ?? Form.ActiveForm
                   ?? Application.OpenForms.Cast<Form>().FirstOrDefault(f => f.Visible && f.WindowState != FormWindowState.Minimized);

        var target = o.Target;
        if (form is null) target = ToastTarget.Screen;

        Control? control = null;
        if (target == ToastTarget.Control)
        {
            control = o.Owner;
            if (control is null || !control.IsHandleCreated) target = ToastTarget.Form;
        }

        var anchor = target switch
        {
            ToastTarget.Screen => new Anchor(target, null, null,
                form is null ? Screen.PrimaryScreen : Screen.FromControl(form), o.Position),
            ToastTarget.Form => new Anchor(target, form, null, null, o.Position),
            _ => new Anchor(target, form, control, null, o.Position)
        };

        var window = new ToastWindow(o, anchor, target == ToastTarget.Screen ? null : form, form?.DeviceDpi ?? 96);
        ToastManager.Add(window);
        window.Present();
    }
}

/// <summary>Chave de ancoragem: toasts com a mesma chave são empilhados juntos.</summary>
internal readonly record struct Anchor(ToastTarget Target, Form? Form, Control? Control, Screen? Screen, ToastPosition Position)
{
    /// <summary>Área de referência em coordenadas de tela (pixels).</summary>
    public Rectangle GetRect()
    {
        if (Target == ToastTarget.Control && Control is { IsDisposed: false, IsHandleCreated: true } c)
            return c.RectangleToScreen(c.ClientRectangle);
        if (Target != ToastTarget.Screen && Form is { IsDisposed: false, IsHandleCreated: true } f)
            return f.RectangleToScreen(f.ClientRectangle);
        return (Screen ?? Screen.PrimaryScreen)?.WorkingArea ?? Rectangle.Empty;
    }
}

internal static class ToastManager
{
    private static readonly List<ToastWindow> Active = [];
    private static readonly Stopwatch Clock = Stopwatch.StartNew();
    private static System.Windows.Forms.Timer? _timer;
    private static long _last;

    public static void Add(ToastWindow window)
    {
        Active.Add(window);

        var same = Active.Where(a => a.Anchor == window.Anchor && !a.IsLeaving).ToList();
        while (same.Count > Math.Max(1, Acr_ToastSk.MaxVisible))
        {
            same[0].Dismiss();
            same.RemoveAt(0);
        }

        RelayoutAll(snap: false);

        if (_timer is null)
        {
            _timer = new System.Windows.Forms.Timer { Interval = 15 };
            _timer.Tick += OnTick;
        }
        _last = Clock.ElapsedMilliseconds;
        _timer.Start();
    }

    public static void Remove(ToastWindow window)
    {
        if (!Active.Remove(window)) return;
        RelayoutAll(snap: false);
        if (Active.Count == 0) _timer?.Stop();
    }

    public static void CloseAll()
    {
        foreach (var w in Active.ToArray()) w.Dismiss();
    }

    /// <summary>Recalcula a posição de todos os toasts. Mais recente = mais perto da borda.</summary>
    public static void RelayoutAll(bool snap)
    {
        foreach (var group in Active.Where(w => !w.IsLeaving).GroupBy(w => w.Anchor))
        {
            var area = group.Key.GetRect();
            float offset = 0;
            foreach (var w in group.Reverse())
            {
                w.SetTarget(area, offset, snap);
                offset += w.CardHeightPx + ToastWindow.Gap * w.Scale;
            }
        }
    }

    private static void OnTick(object? sender, EventArgs e)
    {
        var now = Clock.ElapsedMilliseconds;
        var dt = Math.Min(100f, now - _last);
        _last = now;
        foreach (var w in Active.ToArray()) w.Step(dt);
        if (Active.Count == 0) _timer?.Stop();
    }
}

/// <summary>
/// Janela sem borda, com transparência por pixel (layered window): cantos arredondados e sombra
/// perfeitos, animação de fade/slide e sem roubar o foco.
/// </summary>
internal sealed class ToastWindow : Form
{
    private enum Phase { Entering, Showing, Leaving }

    // Medidas lógicas (96 DPI)
    public const float Gap = 10f;
    private const float Margin = 16f;
    private const float Shadow = 18f;
    private const float IconBox = 28f;
    private const float PadX = 14f;
    private const float AccentW = 4f;
    private const float TitleH = 22f;
    private const float LineH = 18f;

    private readonly ToastOptions _o;
    private readonly Form? _ownerForm;
    private readonly float _scale;
    private readonly bool _showClose;
    private readonly SKTypeface _tfRegular;
    private readonly SKTypeface _tfSemi;
    private readonly SKFont _titleFont;
    private readonly SKFont _msgFont;
    private readonly SKSvg? _svg;
    private readonly string? _title;
    private readonly List<string> _lines;
    private readonly float _cardW;
    private readonly float _cardH;
    private readonly int _wPx;
    private readonly int _hPx;
    private readonly float _padPx;
    private readonly Rectangle _cardPx;
    private readonly Rectangle _closePx;
    private readonly float _durationMs;

    private IntPtr _hdcMem;
    private IntPtr _hBitmap;
    private IntPtr _oldBitmap;
    private IntPtr _bits;
    private byte[]? _buffer;

    private Phase _phase = Phase.Entering;
    private float _remaining;
    private float _alpha;
    private float _x, _y, _tx, _ty;
    private bool _placed;
    private bool _hovered;
    private bool _closeHover;
    private bool _disposed;

    public ToastWindow(ToastOptions options, Anchor anchor, Form? ownerForm, int dpi)
    {
        _o = options;
        Anchor = anchor;
        _ownerForm = ownerForm;
        _scale = dpi / 96f;
        _showClose = options.ShowCloseButton;
        _durationMs = options.DurationMs;
        _remaining = _durationMs;

        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        TopMost = ownerForm is null; // toast de tela inteira fica acima de tudo; os demais ficam sobre o form dono

        // ── Fontes, SVG e layout ──
        _tfRegular = CreateTypeface(false);
        _tfSemi = CreateTypeface(true);
        _titleFont = new SKFont(_tfSemi, 13.5f) { Edging = SKFontEdging.Antialias, Subpixel = true };
        _msgFont = new SKFont(_tfRegular, 12.5f) { Edging = SKFontEdging.Antialias, Subpixel = true };

        var svgSource = options.IconSvg;
        if (string.IsNullOrWhiteSpace(svgSource)) Acr_ToastSk.TypeIcons.TryGetValue(options.Type, out svgSource);
        _svg = TryLoadSvg(svgSource);

        var area = anchor.GetRect();
        var available = area.Width / _scale - 2 * Margin;
        _cardW = Math.Max(220f, Math.Min(options.Width, available));

        var textLeft = AccentW + PadX + IconBox + 12f;
        var textRight = _cardW - (_showClose ? 40f : 16f);
        var textWidth = Math.Max(40f, textRight - textLeft);

        _title = string.IsNullOrWhiteSpace(options.Title) ? null : options.Title;
        _lines = string.IsNullOrWhiteSpace(options.Message)
            ? []
            : ToastText.Wrap(options.Message, _msgFont, textWidth, Math.Max(1, options.MaxMessageLines));

        var contentH = (_title is null ? 0f : TitleH) + _lines.Count * LineH;
        _cardH = Math.Max(56f, contentH + 28f);

        _wPx = (int)Math.Ceiling((_cardW + 2 * Shadow) * _scale);
        _hPx = (int)Math.Ceiling((_cardH + 2 * Shadow) * _scale);
        _padPx = Shadow * _scale;
        _cardPx = new Rectangle((int)_padPx, (int)_padPx, (int)(_cardW * _scale), (int)(_cardH * _scale));
        _closePx = new Rectangle(
            (int)((Shadow + _cardW - 32f) * _scale), (int)((Shadow + 8f) * _scale),
            (int)(24f * _scale), (int)(24f * _scale));

        CreateDib();
        Render();
    }

    public Anchor Anchor { get; }
    public bool IsLeaving => _phase == Phase.Leaving;
    public float Scale => _scale;
    public float CardHeightPx => _cardH * _scale;
    private float CardWidthPx => _cardW * _scale;

    // ───────────────────────── Ciclo de vida ─────────────────────────

    public void Present()
    {
        if (_ownerForm is { IsDisposed: false, Visible: true }) Show(_ownerForm);
        else Show();

        HookAnchor();
        Apply();
    }

    public void Dismiss()
    {
        if (_phase == Phase.Leaving) return;
        _phase = Phase.Leaving;
        ToastManager.RelayoutAll(snap: false); // os demais ocupam o espaço deste
    }

    public void Step(float dt)
    {
        if (_disposed) return;
        var changed = false;

        switch (_phase)
        {
            case Phase.Entering:
                _alpha = Math.Min(255f, _alpha + dt * 255f / 200f);
                changed = true;
                if (_alpha >= 255f) _phase = Phase.Showing;
                break;

            case Phase.Showing:
                if (_durationMs > 0 && !_hovered)
                {
                    _remaining -= dt;
                    if (_remaining <= 0) Dismiss();
                }
                break;

            case Phase.Leaving:
                _alpha -= dt * 255f / 150f;
                changed = true;
                if (_alpha <= 0f) { Finish(); return; }
                break;
        }

        if (_phase != Phase.Leaving)
        {
            var f = 1f - MathF.Exp(-dt / 80f); // ease-out exponencial
            var nx = _x + (_tx - _x) * f;
            var ny = _y + (_ty - _y) * f;
            if (MathF.Abs(_tx - nx) < .3f) nx = _tx;
            if (MathF.Abs(_ty - ny) < .3f) ny = _ty;
            if (nx != _x || ny != _y) { _x = nx; _y = ny; changed = true; }
        }

        if (changed) Apply();
    }

    private void Finish()
    {
        ToastManager.Remove(this);
        if (!IsDisposed) Close();
    }

    public void SetTarget(Rectangle area, float offsetPx, bool snap)
    {
        var m = Margin * _scale;
        var pos = Anchor.Position;

        var cx = pos switch
        {
            ToastPosition.TopLeft or ToastPosition.BottomLeft => area.Left + m,
            ToastPosition.TopRight or ToastPosition.BottomRight => area.Right - m - CardWidthPx,
            _ => area.Left + (area.Width - CardWidthPx) / 2f
        };
        var isTop = pos is ToastPosition.TopLeft or ToastPosition.TopCenter or ToastPosition.TopRight;
        var cy = isTop ? area.Top + m + offsetPx : area.Bottom - m - CardHeightPx - offsetPx;

        _tx = cx - _padPx;
        _ty = cy - _padPx;

        if (!_placed)
        {
            _placed = true;
            _x = _tx;
            _y = _ty;
            var slide = 24f * _scale; // entra deslizando a partir da borda
            switch (pos)
            {
                case ToastPosition.TopLeft or ToastPosition.BottomLeft: _x -= slide; break;
                case ToastPosition.TopRight or ToastPosition.BottomRight: _x += slide; break;
                case ToastPosition.TopCenter: _y -= slide; break;
                default: _y += slide; break;
            }
        }
        else if (snap)
        {
            _x = _tx;
            _y = _ty;
            Apply();
        }
    }

    // Acompanha o formulário/controle quando eles se movem ou mudam de tamanho.
    private void HookAnchor()
    {
        if (Anchor.Form is not null)
        {
            Anchor.Form.LocationChanged += OnAnchorMoved;
            Anchor.Form.SizeChanged += OnAnchorMoved;
        }
        if (Anchor.Control is not null)
        {
            Anchor.Control.LocationChanged += OnAnchorMoved;
            Anchor.Control.SizeChanged += OnAnchorMoved;
        }
    }

    private void UnhookAnchor()
    {
        if (Anchor.Form is not null)
        {
            Anchor.Form.LocationChanged -= OnAnchorMoved;
            Anchor.Form.SizeChanged -= OnAnchorMoved;
        }
        if (Anchor.Control is not null)
        {
            Anchor.Control.LocationChanged -= OnAnchorMoved;
            Anchor.Control.SizeChanged -= OnAnchorMoved;
        }
    }

    private void OnAnchorMoved(object? sender, EventArgs e) => ToastManager.RelayoutAll(snap: true);

    // ───────────────────────── Janela ─────────────────────────

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= Native.WS_EX_LAYERED | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE;
            return cp;
        }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == Native.WM_MOUSEACTIVATE)
        {
            m.Result = (IntPtr)Native.MA_NOACTIVATE;
            return;
        }
        base.WndProc(ref m);
    }

    protected override void OnPaint(PaintEventArgs e) { }
    protected override void OnPaintBackground(PaintEventArgs e) { }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var inCard = _cardPx.Contains(e.Location);
        var onClose = _showClose && _closePx.Contains(e.Location);
        _hovered = inCard;

        if (onClose != _closeHover)
        {
            _closeHover = onClose;
            Render();
            Apply();
        }
        Cursor = onClose || (inCard && (_o.CloseOnClick || _o.Clicked is not null)) ? Cursors.Hand : Cursors.Default;
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hovered = false;
        if (_closeHover)
        {
            _closeHover = false;
            Render();
            Apply();
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button != MouseButtons.Left || _phase == Phase.Leaving) return;

        if (_showClose && _closePx.Contains(e.Location)) { Dismiss(); return; }
        if (!_cardPx.Contains(e.Location)) return;

        _o.Clicked?.Invoke();
        if (_o.CloseOnClick) Dismiss();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        ToastManager.Remove(this);
        base.OnFormClosed(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (!_disposed)
        {
            _disposed = true;
            if (disposing)
            {
                UnhookAnchor();
                _titleFont.Dispose();
                _msgFont.Dispose();
                ToastText.DisposeTypeface(_tfRegular);
                ToastText.DisposeTypeface(_tfSemi);
                _svg?.Dispose();
            }
            if (_hdcMem != IntPtr.Zero)
            {
                if (_oldBitmap != IntPtr.Zero) Native.SelectObject(_hdcMem, _oldBitmap);
                if (_hBitmap != IntPtr.Zero) Native.DeleteObject(_hBitmap);
                Native.DeleteDC(_hdcMem);
                _hdcMem = _hBitmap = _oldBitmap = IntPtr.Zero;
            }
        }
        base.Dispose(disposing);
    }

    // ───────────────────────── Bitmap em memória + UpdateLayeredWindow ─────────────────────────

    private void CreateDib()
    {
        var hdcScreen = Native.GetDC(IntPtr.Zero);
        try
        {
            _hdcMem = Native.CreateCompatibleDC(hdcScreen);
            var header = new Native.BITMAPINFOHEADER
            {
                biSize = (uint)Marshal.SizeOf<Native.BITMAPINFOHEADER>(),
                biWidth = _wPx,
                biHeight = -_hPx, // negativo = linhas de cima para baixo (mesma ordem do Skia)
                biPlanes = 1,
                biBitCount = 32,
                biCompression = 0
            };
            _hBitmap = Native.CreateDIBSection(_hdcMem, ref header, 0, out _bits, IntPtr.Zero, 0);
            _oldBitmap = Native.SelectObject(_hdcMem, _hBitmap);
        }
        finally { Native.ReleaseDC(IntPtr.Zero, hdcScreen); }
    }

    private void Apply()
    {
        if (_disposed || !IsHandleCreated || _hdcMem == IntPtr.Zero) return;

        var hdcScreen = Native.GetDC(IntPtr.Zero);
        try
        {
            var dst = new Point((int)MathF.Round(_x), (int)MathF.Round(_y));
            var size = new Size(_wPx, _hPx);
            var src = Point.Empty;
            var blend = new Native.BLENDFUNCTION
            {
                BlendOp = 0,            // AC_SRC_OVER
                BlendFlags = 0,
                SourceConstantAlpha = (byte)Math.Clamp((int)_alpha, 0, 255),
                AlphaFormat = 1         // AC_SRC_ALPHA (pixels pré-multiplicados)
            };
            Native.UpdateLayeredWindow(Handle, hdcScreen, ref dst, ref size, _hdcMem, ref src, 0, ref blend, Native.ULW_ALPHA);
        }
        finally { Native.ReleaseDC(IntPtr.Zero, hdcScreen); }
    }

    // ───────────────────────── Desenho ─────────────────────────

    private static Color Accent(ToastType type, Palette pal) => type switch
    {
        ToastType.Success => ColorTranslator.FromHtml(Theme.IsDark ? "#22C55E" : "#16A34A"),
        ToastType.Warning => ColorTranslator.FromHtml(Theme.IsDark ? "#F59E0B" : "#D97706"),
        ToastType.Error => pal.Danger,
        _ => pal.Primary
    };

    private static SKColor Sk(Color c, byte? alpha = null) => new(c.R, c.G, c.B, alpha ?? c.A);

    private void Render()
    {
        var pal = Theme.Colors;
        var accent = Accent(_o.Type, pal);

        using var bitmap = new SKBitmap(new SKImageInfo(_wPx, _hPx, SKColorType.Bgra8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        canvas.Scale(_scale);

        var card = new SKRect(Shadow, Shadow, Shadow + _cardW, Shadow + _cardH);
        float radius = Theme.BorderRadius + 2;

        // Cartão + sombra
        using (var fill = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Fill,
            Color = Sk(pal.Surface),
            ImageFilter = SKImageFilter.CreateDropShadow(0, 3, 5, 5, new SKColor(0, 0, 0, (byte)(Theme.IsDark ? 120 : 50)))
        })
            canvas.DrawRoundRect(card, radius, radius, fill);

        using var paint = new SKPaint { IsAntialias = true };

        // Barra de destaque na lateral (recortada pelo arredondamento do cartão)
        canvas.Save();
        canvas.ClipRoundRect(new SKRoundRect(card, radius, radius), SKClipOperation.Intersect, true);
        paint.Style = SKPaintStyle.Fill;
        paint.Color = Sk(accent);
        canvas.DrawRect(card.Left, card.Top, AccentW, card.Height, paint);
        canvas.Restore();

        // Borda
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = 1f;
        paint.Color = Sk(pal.Border);
        canvas.DrawRoundRect(new SKRect(card.Left + .5f, card.Top + .5f, card.Right - .5f, card.Bottom - .5f), radius, radius, paint);

        // Ícone
        var iconX = card.Left + AccentW + PadX;
        var iconY = card.Top + (_cardH > 64f ? 14f : (_cardH - IconBox) / 2f);
        DrawIcon(canvas, paint, accent, iconX, iconY);

        // Textos
        var textX = iconX + IconBox + 12f;
        var textW = card.Right - (_showClose ? 40f : 16f) - textX;
        var contentH = (_title is null ? 0f : TitleH) + _lines.Count * LineH;
        var y = card.Top + (_cardH - contentH) / 2f;

        paint.Style = SKPaintStyle.Fill;
        if (_title is not null)
        {
            paint.Color = Sk(pal.Text);
            canvas.DrawText(ToastText.Ellipsize(_title, _titleFont, textW), textX, ToastText.Baseline(_titleFont, y, TitleH), _titleFont, paint);
            y += TitleH;
        }
        paint.Color = Sk(_title is null ? pal.Text : pal.TextMuted);
        foreach (var line in _lines)
        {
            canvas.DrawText(line, textX, ToastText.Baseline(_msgFont, y, LineH), _msgFont, paint);
            y += LineH;
        }

        // Botão fechar
        if (_showClose)
        {
            float cx = card.Right - 20f, cy = card.Top + 20f;
            if (_closeHover)
            {
                paint.Style = SKPaintStyle.Fill;
                paint.Color = Sk(pal.SurfaceHover);
                canvas.DrawCircle(cx, cy, 12f, paint);
            }
            paint.Style = SKPaintStyle.Stroke;
            paint.StrokeWidth = 1.6f;
            paint.StrokeCap = SKStrokeCap.Round;
            paint.Color = Sk(_closeHover ? pal.Text : pal.TextMuted);
            canvas.DrawLine(cx - 4, cy - 4, cx + 4, cy + 4, paint);
            canvas.DrawLine(cx + 4, cy - 4, cx - 4, cy + 4, paint);
        }

        CopyToDib(bitmap);
    }

    private void DrawIcon(SKCanvas canvas, SKPaint paint, Color accent, float x, float y)
    {
        var accentSk = Sk(accent);

        if (_svg?.Picture is { } picture)
        {
            var b = picture.CullRect;
            var s = IconBox / Math.Max(1f, Math.Max(b.Width, b.Height));
            canvas.Save();
            canvas.Translate(x + (IconBox - b.Width * s) / 2f - b.Left * s, y + (IconBox - b.Height * s) / 2f - b.Top * s);
            canvas.Scale(s);
            if (_o.TintIcon)
            {
                using var tint = new SKPaint { ColorFilter = SKColorFilter.CreateBlendMode(accentSk, SKBlendMode.SrcIn) };
                canvas.SaveLayer(tint);
                canvas.DrawPicture(picture);
                canvas.Restore();
            }
            else canvas.DrawPicture(picture);
            canvas.Restore();
            return;
        }

        // Ícones padrão: desenhados numa grade de 24x24 e escalados para o selo de 28px.
        canvas.Save();
        canvas.Translate(x, y);
        canvas.Scale(IconBox / 24f);

        paint.Style = SKPaintStyle.Fill;
        paint.Color = Sk(accent, 38);
        canvas.DrawCircle(12, 12, 12, paint);

        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = 2f;
        paint.StrokeCap = SKStrokeCap.Round;
        paint.StrokeJoin = SKStrokeJoin.Round;
        paint.Color = accentSk;

        using var path = new SKPath();
        switch (_o.Type)
        {
            case ToastType.Success:
                path.MoveTo(7, 12.5f); path.LineTo(10.5f, 16); path.LineTo(17, 8.5f);
                canvas.DrawPath(path, paint);
                break;
            case ToastType.Error:
                path.MoveTo(8.5f, 8.5f); path.LineTo(15.5f, 15.5f);
                path.MoveTo(15.5f, 8.5f); path.LineTo(8.5f, 15.5f);
                canvas.DrawPath(path, paint);
                break;
            case ToastType.Warning:
                path.MoveTo(12, 7); path.LineTo(12, 13);
                canvas.DrawPath(path, paint);
                paint.Style = SKPaintStyle.Fill;
                canvas.DrawCircle(12, 16.6f, 1.2f, paint);
                break;
            default: // Info
                path.MoveTo(12, 11); path.LineTo(12, 17);
                canvas.DrawPath(path, paint);
                paint.Style = SKPaintStyle.Fill;
                canvas.DrawCircle(12, 7.6f, 1.2f, paint);
                break;
        }
        canvas.Restore();
        paint.StrokeCap = SKStrokeCap.Butt;
    }

    private void CopyToDib(SKBitmap bitmap)
    {
        var length = _wPx * _hPx * 4;
        _buffer ??= new byte[length];
        Marshal.Copy(bitmap.GetPixels(), _buffer, 0, length);
        Marshal.Copy(_buffer, 0, _bits, length);
    }

    private SKTypeface CreateTypeface(bool semiBold) =>
        SKTypeface.FromFamilyName(Acr_ToastSk.FontFamily,
            semiBold ? SKFontStyleWeight.SemiBold : SKFontStyleWeight.Normal,
            SKFontStyleWidth.Normal, SKFontStyleSlant.Upright) ?? SKTypeface.Default;

    private static SKSvg? TryLoadSvg(string? source)
    {
        if (string.IsNullOrWhiteSpace(source)) return null;
        try
        {
            var svg = new SKSvg();
            var picture = File.Exists(source) ? svg.Load(source) : svg.FromSvg(source);
            if (picture is not null) return svg;
            svg.Dispose();
        }
        catch
        {
            // SVG inválido: cai no ícone padrão do tipo.
        }
        return null;
    }
}

internal static class ToastText
{
    public static float Baseline(SKFont font, float top, float height)
    {
        var m = font.Metrics;
        return top + height / 2f - (m.Ascent + m.Descent) / 2f;
    }

    public static void DisposeTypeface(SKTypeface? tf)
    {
        if (tf is not null && !ReferenceEquals(tf, SKTypeface.Default)) tf.Dispose();
    }

    public static string Ellipsize(string text, SKFont font, float maxWidth)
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

    /// <summary>Quebra o texto em linhas por palavra; palavras muito longas são cortadas por caractere.</summary>
    public static List<string> Wrap(string text, SKFont font, float maxWidth, int maxLines)
    {
        var lines = new List<string>();
        foreach (var paragraph in text.Replace("\r\n", "\n").Split('\n'))
        {
            var current = string.Empty;
            foreach (var word in paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var candidate = current.Length == 0 ? word : current + " " + word;
                if (font.MeasureText(candidate) <= maxWidth) { current = candidate; continue; }

                if (current.Length > 0) { lines.Add(current); current = string.Empty; }

                var rest = word;
                while (rest.Length > 1 && font.MeasureText(rest) > maxWidth)
                {
                    var n = FitChars(rest, font, maxWidth);
                    lines.Add(rest[..n]);
                    rest = rest[n..];
                }
                current = rest;
            }
            lines.Add(current);
        }

        if (lines.Count > maxLines)
        {
            lines = lines.Take(maxLines).ToList();
            lines[^1] = Ellipsize(lines[^1] + "…", font, maxWidth);
        }
        return lines;
    }

    private static int FitChars(string text, SKFont font, float maxWidth)
    {
        int lo = 1, hi = text.Length;
        while (lo < hi)
        {
            var mid = (lo + hi + 1) / 2;
            if (font.MeasureText(text[..mid]) <= maxWidth) lo = mid;
            else hi = mid - 1;
        }
        return lo;
    }
}

internal static class Native
{
    public const int WS_EX_LAYERED = 0x00080000;
    public const int WS_EX_TOOLWINDOW = 0x00000080;
    public const int WS_EX_NOACTIVATE = 0x08000000;
    public const int WM_MOUSEACTIVATE = 0x0021;
    public const int MA_NOACTIVATE = 3;
    public const int ULW_ALPHA = 2;

    [StructLayout(LayoutKind.Sequential)]
    public struct BLENDFUNCTION
    {
        public byte BlendOp;
        public byte BlendFlags;
        public byte SourceConstantAlpha;
        public byte AlphaFormat;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct BITMAPINFOHEADER
    {
        public uint biSize;
        public int biWidth;
        public int biHeight;
        public ushort biPlanes;
        public ushort biBitCount;
        public uint biCompression;
        public uint biSizeImage;
        public int biXPelsPerMeter;
        public int biYPelsPerMeter;
        public uint biClrUsed;
        public uint biClrImportant;
    }

    [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr hdc);
    [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr hdc);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr hObject);
    [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr hdc, IntPtr hObject);

    [DllImport("gdi32.dll")]
    public static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFOHEADER pbmi, uint usage,
        out IntPtr ppvBits, IntPtr hSection, uint offset);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref Point pptDst, ref Size psize,
        IntPtr hdcSrc, ref Point pprSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);
}