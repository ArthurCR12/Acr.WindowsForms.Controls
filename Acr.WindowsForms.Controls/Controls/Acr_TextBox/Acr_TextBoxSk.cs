using Acr.WindowsForms.Controls.Enums;
using Acr.WindowsForms.Controls.Themes;
using SkiaSharp;
using SkiaSharp.Views.Desktop;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Drawing.Drawing2D;
using System.Globalization;

namespace Acr.WindowsForms.Controls.Controls.Acr_TextBox;

/// <summary>
/// TextBox de uma linha desenhado com SkiaSharp.
/// NuGet necessário: SkiaSharp.Views.WindowsForms
/// </summary>
public class Acr_TextBoxSk : SKControl
{
    // ---------- estado interno ----------
    private string _text = "";
    private int _caret;            // posição do cursor
    private int _anchor;           // início da seleção (igual ao _caret = sem seleção)
    private float _scrollX;        // rolagem horizontal quando o texto é maior que o controle
    private bool _caretVisible = true;
    private bool _dragging;
    private bool _focusedByMouse;  // o foco veio de um clique do mouse?
    private SKTypeface? _typeface;
    private readonly System.Windows.Forms.Timer _blink = new() { Interval = 530 };

    // ---------- sobrescritas de aparência (Color.Empty = usa o Theme) ----------
    private Color _onEnterBackColor = Color.FromArgb(233, 239, 253);
    private Color _onLeaveBackColor = Color.Empty;
    private Color _borderColor = Color.Empty;
    private Color _focusBorderColor = Color.Empty;
    private Color _selectionColor = Color.Empty;
    private Color _placeholderColor = Color.Empty;
    private Color _textColor = Color.Empty;
    private int _borderRadius = -1; // -1 = usa Theme.BorderRadius
    private int _borderWidth = 1;
    private int _horizontalPadding = 8;
    private string _placeholderText = "";

    public Acr_TextBoxSk()
    {
        SetStyle(ControlStyles.Selectable, true); // permite receber foco/teclado
        TabStop = true;
        Cursor = Cursors.IBeam;
        _blink.Tick += (s, e) => { _caretVisible = !_caretVisible; Invalidate(); };
        Theme.Changed += OnThemeChanged; // repinta quando o tema muda
    }

    protected override Size DefaultSize => new Size(150, 30);

    // =====================================================================
    //  PROPRIEDADES DE COMPORTAMENTO
    // =====================================================================

    [Category("Skia - Comportamento"), DefaultValue(InputType.Any)]
    [Description("Define o que pode ser digitado ou colado.")]
    public InputType InputType { get; set; } = InputType.Any;

    [Category("Skia - Comportamento"), DefaultValue(false)]
    [Description("Permite '-' no início quando InputType é Integer ou Decimal.")]
    public bool AllowNegative { get; set; }

    [Category("Skia - Comportamento"), DefaultValue(true)]
    [Description("Seleciona todo o texto ao receber o foco (teclado ou mouse).")]
    public bool SelectAllTextOnEnter { get; set; } = true;

    [Category("Skia - Comportamento"), DefaultValue(false)]
    [Description("Enter move o foco para o próximo controle (Shift+Enter volta).")]
    public bool TabOnEnter { get; set; } = true;

    [Category("Skia - Comportamento"), DefaultValue(0)]
    [Description("Máximo de caracteres. 0 = sem limite.")]
    public int MaxLength { get; set; }

    [Category("Skia - Comportamento"), DefaultValue(false)]
    public bool ReadOnly { get; set; }

    // =====================================================================
    //  PROPRIEDADES DE APARÊNCIA
    //  Por padrão tudo vem do Theme. Definir uma cor (no designer ou no código)
    //  sobrescreve só aquela cor neste controle; "Reset" no designer volta ao tema.
    // =====================================================================

    [Category("Skia - Aparência"), Description("Fundo COM foco. Vazio = Surface levemente tingido de Primary.")]
    public Color OnEnterBackColor { get => _onEnterBackColor; set => SetField(ref _onEnterBackColor, value); }
    private bool ShouldSerializeOnEnterBackColor() => !_onEnterBackColor.IsEmpty;
    private void ResetOnEnterBackColor() => OnEnterBackColor = Color.Empty;

    [Category("Skia - Aparência"), Description("Fundo SEM foco. Vazio = Theme.Colors.Surface.")]
    public Color OnLeaveBackColor { get => _onLeaveBackColor; set => SetField(ref _onLeaveBackColor, value); }
    private bool ShouldSerializeOnLeaveBackColor() => !_onLeaveBackColor.IsEmpty;
    private void ResetOnLeaveBackColor() => OnLeaveBackColor = Color.Empty;

    [Category("Skia - Aparência"), Description("Borda sem foco. Vazio = Theme.Colors.Border.")]
    public Color BorderColor { get => _borderColor; set => SetField(ref _borderColor, value); }
    private bool ShouldSerializeBorderColor() => !_borderColor.IsEmpty;
    private void ResetBorderColor() => BorderColor = Color.Empty;

    [Category("Skia - Aparência"), Description("Borda com foco. Vazio = Theme.Colors.Primary.")]
    public Color FocusBorderColor { get => _focusBorderColor; set => SetField(ref _focusBorderColor, value); }
    private bool ShouldSerializeFocusBorderColor() => !_focusBorderColor.IsEmpty;
    private void ResetFocusBorderColor() => FocusBorderColor = Color.Empty;

    [Category("Skia - Aparência"), Description("Cor da seleção. Vazio = Primary translúcido.")]
    public Color SelectionColor { get => _selectionColor; set => SetField(ref _selectionColor, value); }
    private bool ShouldSerializeSelectionColor() => !_selectionColor.IsEmpty;
    private void ResetSelectionColor() => SelectionColor = Color.Empty;

    [Category("Skia - Aparência"), Description("Cor do placeholder. Vazio = Theme.Colors.TextMuted.")]
    public Color PlaceholderColor { get => _placeholderColor; set => SetField(ref _placeholderColor, value); }
    private bool ShouldSerializePlaceholderColor() => !_placeholderColor.IsEmpty;
    private void ResetPlaceholderColor() => PlaceholderColor = Color.Empty;

    [Category("Skia - Aparência"), Description("Cor do texto. Vazio = Theme.Colors.Text (ForeColor é ignorado).")]
    public Color TextColor { get => _textColor; set => SetField(ref _textColor, value); }
    private bool ShouldSerializeTextColor() => !_textColor.IsEmpty;
    private void ResetTextColor() => TextColor = Color.Empty;

    [Category("Skia - Aparência"), DefaultValue(-1)]
    [Description("Raio dos cantos. -1 = usa Theme.BorderRadius.")]
    public int BorderRadius { get => _borderRadius; set => SetField(ref _borderRadius, value); }

    [Category("Skia - Aparência"), DefaultValue(1)]
    public int BorderWidth { get => _borderWidth; set => SetField(ref _borderWidth, value); }

    [Category("Skia - Aparência"), DefaultValue(8)]
    public int HorizontalPadding { get => _horizontalPadding; set => SetField(ref _horizontalPadding, value); }

    [Category("Skia - Aparência"), DefaultValue("")]
    public string PlaceholderText { get => _placeholderText; set => SetField(ref _placeholderText, value ?? ""); }

    // ---------- cores efetivas (override do controle, senão Theme) ----------

    private static Palette P => Theme.Colors;

    private Color BackColorNow
    {
        get
        {
            if (!Enabled) return P.DisabledBg;
            return Focused
                ? (_onEnterBackColor.IsEmpty ? Blend(P.Surface, P.Primary, 0.10f) : _onEnterBackColor)
                : (_onLeaveBackColor.IsEmpty ? P.Surface : _onLeaveBackColor);
        }
    }

    private Color BorderColorNow
        => Focused && Enabled
            ? (_focusBorderColor.IsEmpty ? P.Primary : _focusBorderColor)
            : (_borderColor.IsEmpty ? P.Border : _borderColor);

    private Color TextColorNow
        => !Enabled ? P.DisabledText : (_textColor.IsEmpty ? P.Text : _textColor);

    private Color PlaceholderColorNow
        => !Enabled ? P.DisabledText : (_placeholderColor.IsEmpty ? P.TextMuted : _placeholderColor);

    private Color SelectionColorNow
        => _selectionColor.IsEmpty ? Color.FromArgb(90, P.Primary) : _selectionColor;

    private int BorderRadiusNow => _borderRadius >= 0 ? _borderRadius : Theme.BorderRadius;

    /// <summary>Mistura 'over' sobre 'baseColor' na proporção 'amount' (0 a 1).</summary>
    private static Color Blend(Color baseColor, Color over, float amount) => Color.FromArgb(
        (int)(baseColor.R + (over.R - baseColor.R) * amount),
        (int)(baseColor.G + (over.G - baseColor.G) * amount),
        (int)(baseColor.B + (over.B - baseColor.B) * amount));

    private void OnThemeChanged(object? sender, EventArgs e) => Invalidate();

    // =====================================================================
    //  TEXT
    // =====================================================================

    [DefaultValue(""), AllowNull]
    public override string Text
    {
        get => _text;
        set
        {
            value ??= "";
            if (MaxLength > 0 && value.Length > MaxLength) value = value.Substring(0, MaxLength);
            if (value == _text) return;

            _text = value;
            _caret = _anchor = _text.Length;
            _scrollX = 0;
            Invalidate();
            OnTextChanged(EventArgs.Empty);
        }
    }

    public void SelectAll()
    {
        _anchor = 0;
        _caret = _text.Length;
        ResetCaret();
        Invalidate();
    }

    private bool HasSelection => _caret != _anchor;
    private int SelStart => Math.Min(_caret, _anchor);
    private int SelEnd => Math.Max(_caret, _anchor);

    private void SetField<T>(ref T field, T value)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        Invalidate();
    }

    // =====================================================================
    //  VALIDAÇÃO DO InputType
    // =====================================================================

    /// <summary>Diz se o texto resultante é aceitável (permite estados intermediários como "-" ou "12,").</summary>
    private bool IsValid(string s)
    {
        switch (InputType)
        {
            case InputType.Integer: return IsNumber(s, allowDecimal: false);
            case InputType.Decimal: return IsNumber(s, allowDecimal: true);
            case InputType.Letters: return s.All(c => char.IsLetter(c) || c == ' ');
            case InputType.Alphanumeric: return s.All(c => char.IsLetterOrDigit(c) || c == ' ');
            default: return true;
        }
    }

    private bool IsNumber(string s, bool allowDecimal)
    {
        char sep = CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator[0];
        bool sepUsed = false;

        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (c >= '0' && c <= '9') continue;
            if (c == '-' && i == 0 && AllowNegative) continue;
            if (allowDecimal && c == sep && !sepUsed) { sepUsed = true; continue; }
            return false;
        }
        return true;
    }

    // =====================================================================
    //  EDIÇÃO
    // =====================================================================

    /// <summary>Insere caractere por caractere, ignorando os inválidos (serve para digitar e para colar).</summary>
    private void InsertText(string input)
    {
        bool changed = false;

        foreach (char c in input)
        {
            if (char.IsControl(c)) continue; // ignora \r \n \t etc.

            int start = SelStart, end = SelEnd;
            string candidate = _text.Remove(start, end - start).Insert(start, c.ToString());

            if (!IsValid(candidate)) continue;
            if (MaxLength > 0 && candidate.Length > MaxLength) continue;

            _text = candidate;
            _caret = _anchor = start + 1;
            changed = true;
        }

        if (changed) RaiseTextChanged();
    }

    private void DeleteRange(int start, int end)
    {
        if (end <= start) return;
        _text = _text.Remove(start, end - start);
        _caret = _anchor = start;
        RaiseTextChanged();
    }

    private void RaiseTextChanged()
    {
        ResetCaret();
        Invalidate();
        OnTextChanged(EventArgs.Empty);
    }

    private void MoveCaret(int pos, bool extendSelection)
    {
        _caret = Math.Max(0, Math.Min(_text.Length, pos));
        if (!extendSelection) _anchor = _caret;
    }

    private void CopySelection()
    {
        if (!HasSelection) return;
        try { Clipboard.SetText(_text.Substring(SelStart, SelEnd - SelStart)); }
        catch (System.Runtime.InteropServices.ExternalException) { /* clipboard ocupado */ }
    }

    private void PasteFromClipboard()
    {
        if (ReadOnly) return;
        try
        {
            string clip = Clipboard.GetText();
            if (!string.IsNullOrEmpty(clip)) InsertText(clip);
        }
        catch (System.Runtime.InteropServices.ExternalException) { }
    }

    private static bool IsWordChar(char c) => char.IsLetterOrDigit(c) || c == '_';

    private int PrevWord(int pos)
    {
        while (pos > 0 && !IsWordChar(_text[pos - 1])) pos--;
        while (pos > 0 && IsWordChar(_text[pos - 1])) pos--;
        return pos;
    }

    private int NextWord(int pos)
    {
        while (pos < _text.Length && IsWordChar(_text[pos])) pos++;
        while (pos < _text.Length && !IsWordChar(_text[pos])) pos++;
        return pos;
    }

    // =====================================================================
    //  TECLADO
    // =====================================================================

    protected override bool IsInputKey(Keys keyData)
    {
        switch (keyData & Keys.KeyCode)
        {
            case Keys.Left:
            case Keys.Right:
            case Keys.Home:
            case Keys.End:
                return true;
            case Keys.Enter:
                // Se TabOnEnter, o Enter é nosso (senão o AcceptButton do form "rouba" a tecla)
                return TabOnEnter || base.IsInputKey(keyData);
        }
        return base.IsInputKey(keyData);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled) return;

        bool ctrl = e.Control, shift = e.Shift;
        bool handled = true;

        switch (e.KeyCode)
        {
            case Keys.Enter when TabOnEnter:
                e.Handled = e.SuppressKeyPress = true;
                FindForm()?.SelectNextControl(this, !shift, true, true, true);
                return;

            case Keys.Left:
                MoveCaret(ctrl ? PrevWord(_caret)
                               : (HasSelection && !shift ? SelStart : _caret - 1), shift);
                break;

            case Keys.Right:
                MoveCaret(ctrl ? NextWord(_caret)
                               : (HasSelection && !shift ? SelEnd : _caret + 1), shift);
                break;

            case Keys.Home: MoveCaret(0, shift); break;
            case Keys.End: MoveCaret(_text.Length, shift); break;

            case Keys.Back:
                if (ReadOnly) break;
                if (HasSelection) DeleteRange(SelStart, SelEnd);
                else if (_caret > 0) DeleteRange(ctrl ? PrevWord(_caret) : _caret - 1, _caret);
                break;

            case Keys.Delete:
                if (ReadOnly) break;
                if (HasSelection) DeleteRange(SelStart, SelEnd);
                else if (_caret < _text.Length) DeleteRange(_caret, ctrl ? NextWord(_caret) : _caret + 1);
                break;

            case Keys.A when ctrl: SelectAll(); break;
            case Keys.C when ctrl: CopySelection(); break;
            case Keys.V when ctrl: PasteFromClipboard(); break;
            case Keys.X when ctrl:
                CopySelection();
                if (!ReadOnly && HasSelection) DeleteRange(SelStart, SelEnd);
                break;

            default:
                handled = false;
                break;
        }

        if (handled)
        {
            e.Handled = e.SuppressKeyPress = true;
            ResetCaret();
            Invalidate();
        }
    }

    protected override void OnKeyPress(KeyPressEventArgs e)
    {
        base.OnKeyPress(e);
        if (e.Handled || ReadOnly || char.IsControl(e.KeyChar)) return;

        InsertText(e.KeyChar.ToString());
        e.Handled = true;
    }

    // =====================================================================
    //  MOUSE
    // =====================================================================

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;

        if (!Focused) Focus();

        // Se o clique foi o que deu o foco e SelectAllTextOnEnter está ligado,
        // mantém o "selecionar tudo" em vez de posicionar o cursor.
        if (_focusedByMouse)
        {
            _focusedByMouse = false;
            if (SelectAllTextOnEnter) return;
        }

        int idx = IndexFromX(e.X);

        if (e.Clicks >= 2)
        {
            int start = idx, end = idx;
            while (start > 0 && IsWordChar(_text[start - 1])) start--;
            while (end < _text.Length && IsWordChar(_text[end])) end++;
            _anchor = start;
            _caret = end;
        }
        else
        {
            _caret = idx;
            if ((ModifierKeys & Keys.Shift) == 0) _anchor = idx;
            _dragging = true;
        }

        ResetCaret();
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!_dragging) return;

        _caret = IndexFromX(e.X);
        ResetCaret();
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        _dragging = false;
        _focusedByMouse = false;
    }

    // =====================================================================
    //  FOCO
    // =====================================================================

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        _focusedByMouse = (Control.MouseButtons & MouseButtons.Left) != 0;

        if (SelectAllTextOnEnter) { _anchor = 0; _caret = _text.Length; }

        _caretVisible = true;
        _blink.Start();
        Invalidate();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        _dragging = false;
        _focusedByMouse = false;
        _blink.Stop();
        Invalidate();
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        Invalidate();
    }

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        _typeface?.Dispose();
        _typeface = null;
        Invalidate();
    }

    private void ResetCaret()
    {
        _caretVisible = true;
        if (_blink.Enabled) { _blink.Stop(); _blink.Start(); }
    }

    // =====================================================================
    //  MEDIÇÃO DE TEXTO
    // =====================================================================

    private SKFont CreateFont()
    {
        _typeface ??= SKTypeface.FromFamilyName(
            Font.FontFamily.Name,
            Font.Bold ? SKFontStyleWeight.Bold : SKFontStyleWeight.Normal,
            SKFontStyleWidth.Normal,
            Font.Italic ? SKFontStyleSlant.Italic : SKFontStyleSlant.Upright);

        return new SKFont(_typeface, Font.SizeInPoints * DeviceDpi / 72f)
        {
            Edging = SKFontEdging.SubpixelAntialias,
            Subpixel = true
        };
    }

    /// <summary>Largura em pixels dos primeiros 'count' caracteres.</summary>
    private float Measure(SKFont font, int count)
        => count <= 0 ? 0 : font.MeasureText(_text.Substring(0, count));

    /// <summary>Converte um X do mouse para o índice do caractere mais próximo.</summary>
    private int IndexFromX(float x)
    {
        float s = DeviceDpi / 96f;
        float target = x - (BorderWidth + HorizontalPadding) * s + _scrollX;

        using var font = CreateFont();
        int lo = 0, hi = _text.Length;
        while (lo < hi)
        {
            int mid = (lo + hi) / 2;
            if (Measure(font, mid) < target) lo = mid + 1; else hi = mid;
        }
        if (lo > 0 && target - Measure(font, lo - 1) < Measure(font, lo) - target) lo--;
        return lo;
    }

    private void EnsureCaretVisible(SKFont font, float viewWidth)
    {
        const float margin = 2f;
        float textWidth = Measure(font, _text.Length);
        float caretX = Measure(font, _caret);

        if (textWidth + margin <= viewWidth) { _scrollX = 0; return; }

        if (caretX - _scrollX > viewWidth - margin) _scrollX = caretX - viewWidth + margin;
        if (caretX - _scrollX < 0) _scrollX = caretX;
        _scrollX = Math.Max(0, Math.Min(_scrollX, textWidth - viewWidth + margin));
    }

    // =====================================================================
    //  DESENHO
    // =====================================================================

    protected override void OnPaintSurface(SKPaintSurfaceEventArgs e)
    {
        base.OnPaintSurface(e);

        var canvas = e.Surface.Canvas;
        float s = DeviceDpi / 96f;
        int w = e.Info.Width, h = e.Info.Height;

        // fundo = cor do pai, para os cantos arredondados se misturarem
        canvas.Clear((Parent?.BackColor ?? SystemColors.Control).ToSk());

        float bw = BorderWidth * s;
        float r = BorderRadiusNow * s;
        var rect = new SKRect(bw / 2, bw / 2, w - bw / 2, h - bw / 2);

        using (var fill = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Fill,
            Color = BackColorNow.ToSk()
        })
            canvas.DrawRoundRect(rect, r, r, fill);

        if (bw > 0)
            using (var border = new SKPaint
            {
                IsAntialias = true,
                Style = SKPaintStyle.Stroke,
                StrokeWidth = bw,
                Color = BorderColorNow.ToSk()
            })
                canvas.DrawRoundRect(rect, r, r, border);

        // ----- texto -----
        using var font = CreateFont();
        var m = font.Metrics;
        float lineH = m.Descent - m.Ascent;
        float top = (h - lineH) / 2f;
        float baseline = top - m.Ascent;

        float padX = (BorderWidth + HorizontalPadding) * s;
        float viewW = w - padX * 2;

        EnsureCaretVisible(font, viewW);

        canvas.Save();
        canvas.ClipRect(new SKRect(padX, 0, w - padX, h));
        float originX = padX - _scrollX;

        // seleção (só aparece com foco)
        if (HasSelection && Focused)
        {
            float x1 = originX + Measure(font, SelStart);
            float x2 = originX + Measure(font, SelEnd);
            using var selPaint = new SKPaint { Style = SKPaintStyle.Fill, Color = SelectionColorNow.ToSk() };
            canvas.DrawRect(new SKRect(x1, top, x2, top + lineH), selPaint);
        }

        if (_text.Length > 0)
        {
            using var textPaint = new SKPaint
            {
                IsAntialias = true,
                Color = TextColorNow.ToSk()
            };
            canvas.DrawText(_text, originX, baseline, font, textPaint);
        }
        else if (PlaceholderText.Length > 0)
        {
            using var phPaint = new SKPaint { IsAntialias = true, Color = PlaceholderColorNow.ToSk() };
            canvas.DrawText(PlaceholderText, padX, baseline, font, phPaint);
        }

        // cursor piscando
        if (Focused && _caretVisible && !ReadOnly && Enabled)
        {
            float cx = originX + Measure(font, _caret);
            float cw = Math.Max(1f, (float)Math.Round(s));
            using var caretPaint = new SKPaint { Style = SKPaintStyle.Fill, Color = TextColorNow.ToSk() };
            canvas.DrawRect(new SKRect(cx, top, cx + cw, top + lineH), caretPaint);
        }

        canvas.Restore();
    }

    // =====================================================================
    //  DESENHO NO DESIGNER (GDI+)
    //  O designer do Visual Studio roda em outro processo e costuma não conseguir
    //  carregar a DLL nativa do Skia. Em tempo de design desenhamos com GDI+,
    //  só para você enxergar e posicionar o controle; em execução usa Skia.
    // =====================================================================

    private bool InDesigner => DesignMode || LicenseManager.UsageMode == LicenseUsageMode.Designtime;

    protected override void OnPaint(PaintEventArgs e)
    {
        if (InDesigner) { PaintDesignTime(e.Graphics); return; }
        base.OnPaint(e); // SKControl -> OnPaintSurface (Skia)
    }

    private void PaintDesignTime(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? SystemColors.Control);

        float bw = Math.Max(1, BorderWidth);
        var rect = new RectangleF(bw / 2f, bw / 2f, Width - bw - 1, Height - bw - 1);

        using (var path = RoundedRect(rect, BorderRadiusNow))
        using (var fill = new SolidBrush(BackColorNow))
        using (var pen = new Pen(BorderColorNow, bw))
        {
            g.FillPath(fill, path);
            g.DrawPath(pen, path);
        }

        bool empty = _text.Length == 0;
        string txt = empty ? PlaceholderText : _text;
        if (txt.Length == 0) return;

        int padX = BorderWidth + HorizontalPadding;
        var area = new Rectangle(padX, 0, Math.Max(0, Width - padX * 2), Height);
        TextRenderer.DrawText(g, txt, Font, area, empty ? PlaceholderColorNow : TextColorNow,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
    }

    private static GraphicsPath RoundedRect(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        float d = Math.Max(0, Math.Min(radius * 2, Math.Min(r.Width, r.Height)));
        if (d <= 0) { path.AddRectangle(r); return path; }
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Theme.Changed -= OnThemeChanged; // evento estático: precisa desinscrever
            _blink.Dispose();
            _typeface?.Dispose();
        }
        base.Dispose(disposing);
    }
}

internal static class SkColorExtensions
{
    public static SKColor ToSk(this Color c) => new SKColor(c.R, c.G, c.B, c.A);
}