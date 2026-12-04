using Acr.WindowsForms.Controls.Themes;
using SkiaSharp;
using SkiaSharp.Views.Desktop;
using System.Collections;
using System.ComponentModel;
using System.Drawing.Drawing2D;       // prévia do designer (GDI+)
using System.Globalization;
using System.Reflection;

namespace Acr.WindowsForms.Controls.Controls.Acr_DataGrid;

// =========================================================================
//  FASE 1 (pronta) — dados, colunas, pintura, tema, seleção, teclado, scroll vertical
//  FASE 2 (pronta) — ordenar pelo cabeçalho, redimensionar colunas, scroll horizontal,
//                    reticências no texto, auto-ajuste de coluna (duplo clique na borda)
//  FASE 3 — colunas especiais: checkbox, badge, ícone, botão de ação
//  FASE 4 — busca/filtro, paginação, rodapé, loading, seleção múltipla
// =========================================================================

public enum GridAlign { Left, Center, Right }

public class Acr_GridColumn
{
    public string HeaderText { get; set; } = "";
    public string DataPropertyName { get; set; } = "";
    /// <summary>Largura em px. A última coluna visível se estica para preencher a sobra.</summary>
    public int Width { get; set; } = 120;
    public int MinWidth { get; set; } = 40;
    public GridAlign Align { get; set; } = GridAlign.Left;
    /// <summary>Formato para valores IFormattable, ex.: "C2", "N0", "dd/MM/yyyy".</summary>
    public string Format { get; set; } = "";
    public bool Visible { get; set; } = true;
    public bool Sortable { get; set; } = true;
    public bool Resizable { get; set; } = true;

    internal PropertyInfo? Prop;
    internal bool Resolved;
}

public class GridRowEventArgs : EventArgs
{
    /// <summary>Posição da linha como aparece na tela (já considera a ordenação).</summary>
    public int RowIndex { get; }
    public object? Item { get; }
    public GridRowEventArgs(int rowIndex, object? item) { RowIndex = rowIndex; Item = item; }
}

[DefaultEvent("SelectionChanged")]
public class Acr_DataGridSk : SKControl
{
    // ---- dados e colunas ----
    IList? _data;
    Type? _itemType;
    readonly List<Acr_GridColumn> _cols = new();
    int[]? _order;                                  // posição exibida -> índice real em _data (null = sem ordenação)
    Acr_GridColumn? _sortCol;
    SortOrder _sortDir = SortOrder.None;

    // ---- propriedades ----
    int _rowH = 36, _headerH = 40, _radius = -1;
    bool _zebra, _autoGen = true, _showBorder = true, _allowSort = true, _allowResize = true;
    string _emptyText = "Nenhum registro";

    // ---- estado ----
    int _scrollY, _scrollX, _selected = -1, _hoverRow = -1;
    int _bodyH, _viewW, _contentW;
    bool _needV, _needH;
    SKRect _vThumb, _hThumb;
    bool _dragV, _dragH;
    float _dragOffset;
    Acr_GridColumn? _resizeCol, _pressCol;
    float _resizeStartX, _resizeStartW;

    const float ScrollW = 6f, CellPad = 12f, ArrowReserve = 16f;
    const int BarSpace = 12;       // espaço reservado quando há barra de rolagem

    // ---- fontes ----
    SKTypeface? _tfReg, _tfSemi;
    SKFont? _font, _headerFont;
    string _fontKey = "";

    public event EventHandler? SelectionChanged;
    public event EventHandler<GridRowEventArgs>? RowDoubleClick;
    public event EventHandler? Sorted;
    public event EventHandler<Acr_GridColumn>? ColumnResized;

    public Acr_DataGridSk()
    {
        SetStyle(ControlStyles.Selectable | ControlStyles.UserMouse, true);
        TabStop = true;
        Size = new Size(480, 240);
        Font = new Font("Segoe UI", 9.5f);
        Theme.Changed += OnThemeChanged;
    }

    // =====================================================================
    //  PROPRIEDADES
    // =====================================================================

    /// <summary>Aceita List&lt;T&gt;, BindingList&lt;T&gt; ou qualquer IEnumerable. (DataTable ainda não.)</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public object? DataSource { get => _data; set => Bind(value); }

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public List<Acr_GridColumn> Columns => _cols;

    /// <summary>Se Columns estiver vazio ao definir o DataSource, cria as colunas a partir das propriedades.</summary>
    [Category("Acr Grid"), DefaultValue(true)]
    public bool AutoGenerateColumns { get => _autoGen; set => _autoGen = value; }

    [Category("Acr Grid"), DefaultValue(36)]
    public int RowHeight { get => _rowH; set { _rowH = Math.Max(20, value); ClampScroll(); Invalidate(); } }

    [Category("Acr Grid"), DefaultValue(40)]
    public int HeaderHeight { get => _headerH; set { _headerH = Math.Max(24, value); ClampScroll(); Invalidate(); } }

    [Category("Acr Grid"), DefaultValue(false)]
    public bool ZebraRows { get => _zebra; set { _zebra = value; Invalidate(); } }

    /// <summary>-1 = usa Theme.BorderRadius.</summary>
    [Category("Acr Grid"), DefaultValue(-1)]
    public int Radius { get => _radius; set { _radius = value; Invalidate(); } }

    [Category("Acr Grid"), DefaultValue(true)]
    public bool ShowBorder { get => _showBorder; set { _showBorder = value; Invalidate(); } }

    [Category("Acr Grid"), DefaultValue("Nenhum registro")]
    public string EmptyText { get => _emptyText; set { _emptyText = value ?? ""; Invalidate(); } }

    /// <summary>Permite ordenar clicando no cabeçalho (cada coluna ainda tem seu próprio Sortable).</summary>
    [Category("Acr Grid"), DefaultValue(true)]
    public bool AllowSort { get => _allowSort; set { _allowSort = value; Invalidate(); } }

    /// <summary>Permite arrastar a borda do cabeçalho para mudar a largura (e duplo clique para auto-ajustar).</summary>
    [Category("Acr Grid"), DefaultValue(true)]
    public bool AllowColumnResize { get => _allowResize; set => _allowResize = value; }

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Acr_GridColumn? SortColumn => _sortCol;

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public SortOrder SortOrder => _sortDir;

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int SelectedIndex
    {
        get => _selected;
        set
        {
            int v = Math.Clamp(value, -1, Count - 1);
            if (v == _selected) return;
            _selected = v;
            if (v >= 0) EnsureVisible(v);
            Invalidate();
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public object? SelectedItem => _selected >= 0 ? ItemAt(_selected) : null;

    int Count => _data?.Count ?? 0;
    int EffRadius => _radius >= 0 ? _radius : Theme.BorderRadius;
    int MaxScrollY => Math.Max(0, Count * _rowH - _bodyH);
    int MaxScrollX => Math.Max(0, _contentW - _viewW);

    /// <summary>Item da linha como aparece na tela (considera a ordenação).</summary>
    object? ItemAt(int row)
    {
        if (_data == null || row < 0) return null;
        int idx = _order != null ? (row < _order.Length ? _order[row] : -1) : row;
        return idx >= 0 && idx < _data.Count ? _data[idx] : null;
    }

    // =====================================================================
    //  DADOS
    // =====================================================================

    void Bind(object? source)
    {
        if (_data is IBindingList old) old.ListChanged -= OnListChanged;

        _data = source switch
        {
            null => null,
            IList l => l,
            IEnumerable en => en.Cast<object>().ToList(),
            _ => null
        };
        _itemType = ItemTypeOf(_data);
        if (_data is IBindingList nl) nl.ListChanged += OnListChanged;

        foreach (var c in _cols) c.Resolved = false;
        if (_autoGen && _cols.Count == 0 && _itemType != null) AutoGenerate();
        if (_sortCol != null && !_cols.Contains(_sortCol)) { _sortCol = null; _sortDir = SortOrder.None; }

        ApplySort();
        _scrollY = 0;
        _scrollX = 0;
        _hoverRow = -1;
        bool had = _selected >= 0;
        _selected = -1;
        ClampScroll();
        Invalidate();
        if (had) SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    void OnListChanged(object? s, ListChangedEventArgs e)
    {
        if (IsDisposed) return;
        if (InvokeRequired && IsHandleCreated) { BeginInvoke(() => OnListChanged(s, e)); return; }
        ReapplyKeepingSelection();
    }

    /// <summary>Força a releitura dos valores (use depois de alterar itens de uma List comum).</summary>
    public void RefreshData() => ReapplyKeepingSelection();

    void ReapplyKeepingSelection()
    {
        var sel = SelectedItem;
        ApplySort();
        RestoreSelection(sel);
        ClampScroll();
        Invalidate();
    }

    static Type? ItemTypeOf(IList? list)
    {
        if (list == null) return null;
        foreach (var i in list.GetType().GetInterfaces())
            if (i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEnumerable<>))
                return i.GetGenericArguments()[0];
        return list.Count > 0 ? list[0]?.GetType() : null;
    }

    void AutoGenerate()
    {
        foreach (var p in _itemType!.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (!p.CanRead || p.GetIndexParameters().Length > 0) continue;
            var t = Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType;
            bool simple = t.IsPrimitive || t.IsEnum || t == typeof(string) || t == typeof(decimal)
                          || t == typeof(DateTime) || t == typeof(Guid) || t == typeof(TimeSpan);
            if (!simple) continue;

            var display = p.GetCustomAttribute<DisplayNameAttribute>()?.DisplayName;
            _cols.Add(new Acr_GridColumn
            {
                HeaderText = string.IsNullOrEmpty(display) ? p.Name : display,
                DataPropertyName = p.Name,
                Align = IsNumeric(t) ? GridAlign.Right : GridAlign.Left
            });
        }
    }

    static bool IsNumeric(Type t) => t == typeof(decimal) || t == typeof(double) || t == typeof(float)
        || t == typeof(int) || t == typeof(long) || t == typeof(short) || t == typeof(byte);

    void ResolveProp(Acr_GridColumn c)
    {
        if (c.Resolved) return;
        c.Prop = _itemType?.GetProperty(c.DataPropertyName);
        c.Resolved = true;
    }

    string CellText(Acr_GridColumn c, object? item)
    {
        if (item == null) return "";
        ResolveProp(c);
        object? v = c.Prop?.GetValue(item);
        if (v == null) return "";
        if (c.Format.Length > 0 && v is IFormattable f) return f.ToString(c.Format, CultureInfo.CurrentCulture);
        return Convert.ToString(v, CultureInfo.CurrentCulture) ?? "";
    }

    // =====================================================================
    //  ORDENAÇÃO
    // =====================================================================

    /// <summary>Ordena por uma coluna. SortOrder.None remove a ordenação.</summary>
    public void Sort(Acr_GridColumn column, SortOrder order)
    {
        var sel = SelectedItem;
        _sortCol = order == SortOrder.None ? null : column;
        _sortDir = order;
        ApplySort();
        RestoreSelection(sel);
        ClampScroll();
        Invalidate();
        Sorted?.Invoke(this, EventArgs.Empty);
    }

    public void ClearSort()
    {
        if (_sortCol == null) return;
        Sort(_sortCol, SortOrder.None);
    }

    void ToggleSort(Acr_GridColumn col)
    {
        SortOrder next = _sortCol != col
            ? SortOrder.Ascending
            : _sortDir == SortOrder.Ascending ? SortOrder.Descending : SortOrder.None;
        Sort(col, next);
    }

    void ApplySort()
    {
        if (_data == null || _sortCol == null || _sortDir == SortOrder.None) { _order = null; return; }

        ResolveProp(_sortCol);
        int n = _data.Count;
        var keys = new object?[n];
        for (int i = 0; i < n; i++)
            keys[i] = _data[i] == null ? null : _sortCol.Prop?.GetValue(_data[i]);

        var cmp = Comparer<object?>.Create(CompareValues);
        var idx = Enumerable.Range(0, n);
        _order = (_sortDir == SortOrder.Ascending
            ? idx.OrderBy(i => keys[i], cmp)
            : idx.OrderByDescending(i => keys[i], cmp)).ToArray();    // OrderBy é estável
    }

    static int CompareValues(object? a, object? b)
    {
        if (a == null && b == null) return 0;
        if (a == null) return -1;
        if (b == null) return 1;
        if (a is string sa && b is string sb)
            return string.Compare(sa, sb, StringComparison.CurrentCultureIgnoreCase);
        if (a is IComparable ca && a.GetType() == b.GetType()) return ca.CompareTo(b);
        return string.Compare(Convert.ToString(a, CultureInfo.CurrentCulture),
                              Convert.ToString(b, CultureInfo.CurrentCulture),
                              StringComparison.CurrentCultureIgnoreCase);
    }

    void RestoreSelection(object? sel)
    {
        if (sel == null) { if (_selected >= Count) _selected = -1; return; }
        for (int i = 0; i < Count; i++)
        {
            var it = ItemAt(i);
            if (ReferenceEquals(it, sel) || Equals(it, sel)) { _selected = i; EnsureVisible(i); return; }
        }
        _selected = -1;
    }

    // =====================================================================
    //  MEDIDAS, LAYOUT E SCROLL
    // =====================================================================

    /// <summary>Calcula área visível, necessidade de barras e largura do conteúdo.</summary>
    void Measure()
    {
        int content = 0;
        foreach (var c in _cols) if (c.Visible) content += c.Width;
        _contentW = content;

        int bodyH0 = Math.Max(0, Height - _headerH);
        int total = Count * _rowH;

        bool nv = total > bodyH0;
        bool nh = content > Width - (nv ? BarSpace : 0);
        if (nh) nv = total > bodyH0 - BarSpace;
        if (nv) nh = content > Width - BarSpace;

        _needV = nv;
        _needH = nh;
        _viewW = Math.Max(0, Width - (nv ? BarSpace : 0));
        _bodyH = Math.Max(0, bodyH0 - (nh ? BarSpace : 0));
    }

    List<(Acr_GridColumn col, float x, float w)> LayoutColumns()
    {
        Measure();
        var list = new List<(Acr_GridColumn, float, float)>();
        float x = 0;
        foreach (var c in _cols)
        {
            if (!c.Visible) continue;
            list.Add((c, x, c.Width));
            x += c.Width;
        }
        if (list.Count > 0 && x < _viewW)
        {
            var l = list[^1];
            list[^1] = (l.Item1, l.Item2, l.Item3 + (_viewW - x));
        }
        return list;
    }

    void ClampScroll()
    {
        Measure();
        _scrollY = Math.Clamp(_scrollY, 0, MaxScrollY);
        _scrollX = Math.Clamp(_scrollX, 0, MaxScrollX);
    }

    void EnsureVisible(int i)
    {
        Measure();
        int top = i * _rowH, bottom = top + _rowH;
        if (top < _scrollY) _scrollY = top;
        else if (bottom > _scrollY + _bodyH) _scrollY = bottom - _bodyH;
        ClampScroll();
    }

    int RowAt(Point p)
    {
        int by = p.Y - _headerH;
        if (by < 0 || by >= _bodyH) return -1;
        int i = (by + _scrollY) / _rowH;
        return i >= 0 && i < Count ? i : -1;
    }

    Acr_GridColumn? ColumnAt(int x)
    {
        foreach (var (col, cx, cw) in LayoutColumns())
        {
            float sx = cx - _scrollX;
            if (x >= sx && x < sx + cw) return col;
        }
        return null;
    }

    Acr_GridColumn? GripAt(Point p)
    {
        if (!_allowResize || p.Y >= _headerH || p.X >= _viewW) return null;
        foreach (var (col, cx, cw) in LayoutColumns())
        {
            if (!col.Resizable) continue;
            float edge = cx + cw - _scrollX;
            if (Math.Abs(p.X - edge) <= 4) return col;
        }
        return null;
    }

    /// <summary>Ajusta a largura da coluna ao maior texto (cabeçalho + até 500 linhas).</summary>
    public void AutoFitColumn(Acr_GridColumn col)
    {
        EnsureFonts();
        bool sortable = _allowSort && col.Sortable;
        float max = _headerFont!.MeasureText(col.HeaderText) + (sortable ? ArrowReserve : 0);
        int n = Math.Min(Count, 500);
        for (int i = 0; i < n; i++)
            max = Math.Max(max, _font!.MeasureText(CellText(col, ItemAt(i))));
        col.Width = Math.Max(col.MinWidth, (int)Math.Ceiling(max + CellPad * 2 + 2));
        ClampScroll();
        Invalidate();
        ColumnResized?.Invoke(this, col);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        ClampScroll();
    }

    // =====================================================================
    //  MOUSE E TECLADO
    // =====================================================================

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        ClampScroll();
        int bx = _scrollX, by = _scrollY;
        int step = e.Delta * _rowH * 3 / 120;
        if ((ModifierKeys & Keys.Shift) != 0) _scrollX -= step;
        else _scrollY -= step;
        ClampScroll();
        if (bx != _scrollX || by != _scrollY) Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (e.Button != MouseButtons.Left) return;
        ClampScroll();

        // barras de rolagem
        if (_needV && e.X >= Width - ScrollW - 6 && e.Y >= _vThumb.Top && e.Y <= _vThumb.Bottom)
        {
            _dragV = true; _dragOffset = e.Y - _vThumb.Top; return;
        }
        if (_needH && e.Y >= Height - ScrollW - 6 && e.X >= _hThumb.Left && e.X <= _hThumb.Right)
        {
            _dragH = true; _dragOffset = e.X - _hThumb.Left; return;
        }

        // cabeçalho: redimensionar ou (ao soltar) ordenar
        if (e.Y < _headerH)
        {
            var grip = GripAt(e.Location);
            if (grip != null)
            {
                _resizeCol = grip;
                _resizeStartX = e.X;
                foreach (var (col, _, cw) in LayoutColumns())
                    if (col == grip) { _resizeStartW = cw; break; }
                grip.Width = (int)_resizeStartW;
            }
            else _pressCol = ColumnAt(e.X);
            return;
        }

        int row = RowAt(e.Location);
        if (row >= 0) SelectedIndex = row;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);

        if (_dragV)
        {
            float track = _bodyH - _vThumb.Height;
            if (track > 0)
            {
                float top = Math.Clamp(e.Y - _dragOffset - _headerH, 0, track);
                _scrollY = (int)(top / track * MaxScrollY);
                ClampScroll();
                Invalidate();
            }
            return;
        }
        if (_dragH)
        {
            float track = _viewW - _hThumb.Width;
            if (track > 0)
            {
                float left = Math.Clamp(e.X - _dragOffset, 0, track);
                _scrollX = (int)(left / track * MaxScrollX);
                ClampScroll();
                Invalidate();
            }
            return;
        }
        if (_resizeCol != null)
        {
            float nw = _resizeStartW + (e.X - _resizeStartX);
            _resizeCol.Width = (int)Math.Max(_resizeCol.MinWidth, nw);
            ClampScroll();
            Invalidate();
            return;
        }

        var want = GripAt(e.Location) != null ? Cursors.SizeWE : Cursors.Default;
        if (Cursor != want) Cursor = want;

        int row = RowAt(e.Location);
        if (row != _hoverRow) { _hoverRow = row; Invalidate(); }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);

        if (_resizeCol != null)
        {
            var c = _resizeCol;
            _resizeCol = null;
            ColumnResized?.Invoke(this, c);
        }
        else if (_pressCol != null)
        {
            var c = _pressCol;
            _pressCol = null;
            if (e.Y < _headerH && ColumnAt(e.X) == c && _allowSort && c.Sortable)
                ToggleSort(c);
        }

        if (_dragV || _dragH) { _dragV = _dragH = false; Invalidate(); }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hoverRow != -1) { _hoverRow = -1; Invalidate(); }
        if (_resizeCol == null && Cursor != Cursors.Default) Cursor = Cursors.Default;
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        ClampScroll();

        if (e.Y < _headerH)
        {
            var grip = GripAt(e.Location);
            if (grip != null) AutoFitColumn(grip);
            return;
        }
        int row = RowAt(e.Location);
        if (row >= 0) RowDoubleClick?.Invoke(this, new GridRowEventArgs(row, ItemAt(row)));
    }

    protected override bool IsInputKey(Keys keyData) => (keyData & Keys.KeyCode) switch
    {
        Keys.Up or Keys.Down or Keys.Left or Keys.Right or Keys.PageUp or Keys.PageDown or Keys.Home or Keys.End => true,
        _ => base.IsInputKey(keyData)
    };

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        ClampScroll();

        if (e.KeyCode is Keys.Left or Keys.Right)
        {
            int before = _scrollX;
            _scrollX += e.KeyCode == Keys.Right ? 40 : -40;
            ClampScroll();
            if (before != _scrollX) Invalidate();
            e.Handled = true;
            return;
        }

        int n = Count;
        if (n == 0) return;

        int page = Math.Max(1, _bodyH / _rowH - 1);
        int cur = _selected;
        int next = e.KeyCode switch
        {
            Keys.Down => cur < 0 ? 0 : cur + 1,
            Keys.Up => cur < 0 ? 0 : cur - 1,
            Keys.PageDown => cur + page,
            Keys.PageUp => cur - page,
            Keys.Home => 0,
            Keys.End => n - 1,
            _ => cur
        };
        if (next != cur)
        {
            SelectedIndex = next;
            e.Handled = true;
        }
    }

    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

    // =====================================================================
    //  TEMA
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

    // =====================================================================
    //  PINTURA (Skia)
    // =====================================================================

    protected override void OnPaintSurface(SKPaintSurfaceEventArgs e)
    {
        var canvas = e.Surface.Canvas;
        var pal = Theme.Colors;
        canvas.Clear(Backdrop().ToSKColor());

        float w = Width, h = Height;
        if (w < 4 || h < 4) return;
        EnsureFonts();
        ClampScroll();

        float r = Math.Min(EffRadius, Math.Min(w, h) / 2f);
        var rr = new SKRoundRect(new SKRect(0, 0, w, h), r, r);

        using (var bg = new SKPaint { IsAntialias = true, Color = pal.Surface.ToSKColor() })
            canvas.DrawRoundRect(rr, bg);

        canvas.Save();
        canvas.ClipRoundRect(rr, SKClipOperation.Intersect, true);

        var cols = LayoutColumns();
        DrawRows(canvas, pal, cols, w);
        DrawHeader(canvas, pal, cols, w);
        if (_needV || _needH) DrawScrollbars(canvas, pal, w, h);

        canvas.Restore();

        if (_showBorder)
        {
            var bc = Focused ? pal.Primary : pal.Border;
            using var bp = new SKPaint
            {
                IsAntialias = true,
                Style = SKPaintStyle.Stroke,
                StrokeWidth = 1,
                Color = bc.ToSKColor()
            };
            canvas.DrawRoundRect(0.5f, 0.5f, w - 1, h - 1, Math.Max(0, r - 0.5f), Math.Max(0, r - 0.5f), bp);
        }
    }

    void DrawRows(SKCanvas canvas, Palette pal, List<(Acr_GridColumn col, float x, float w)> cols, float w)
    {
        float bodyTop = _headerH;
        canvas.Save();
        canvas.ClipRect(new SKRect(0, bodyTop, w, bodyTop + _bodyH));

        int n = Count;
        if (n == 0)
        {
            using var ep = new SKPaint { IsAntialias = true, Color = pal.TextMuted.ToSKColor() };
            float tw = _font!.MeasureText(_emptyText);
            var em = _font.Metrics;
            canvas.DrawText(_emptyText, (_viewW - tw) / 2f, bodyTop + _bodyH / 2f - (em.Ascent + em.Descent) / 2f, _font, ep);
            canvas.Restore();
            return;
        }

        int first = Math.Max(0, _scrollY / _rowH);
        int last = Math.Min(n - 1, (_scrollY + _bodyH) / _rowH);

        using var fillP = new SKPaint { IsAntialias = false };
        using var barP = new SKPaint { IsAntialias = false, Color = pal.Primary.ToSKColor() };
        using var lineP = new SKPaint { IsAntialias = false, StrokeWidth = 1, Color = pal.Border.ToSKColor() };
        using var textP = new SKPaint { IsAntialias = true, Color = pal.Text.ToSKColor() };

        // 1) fundos e divisores (largura total)
        for (int i = first; i <= last; i++)
        {
            float y = bodyTop + i * _rowH - _scrollY;

            if (_zebra && i % 2 == 1)
            {
                fillP.Color = pal.Background.ToSKColor().WithAlpha(0x90);
                canvas.DrawRect(0, y, w, _rowH, fillP);
            }
            if (i == _hoverRow && i != _selected)
            {
                fillP.Color = pal.SurfaceHover.ToSKColor().WithAlpha(0xA0);
                canvas.DrawRect(0, y, w, _rowH, fillP);
            }
            if (i == _selected)
            {
                fillP.Color = pal.Primary.ToSKColor().WithAlpha((byte)(Theme.IsDark ? 0x38 : 0x22));
                canvas.DrawRect(0, y, w, _rowH, fillP);
                canvas.DrawRect(0, y, 3, _rowH, barP);
            }
            canvas.DrawLine(0, y + _rowH - 0.5f, w, y + _rowH - 0.5f, lineP);
        }

        // 2) textos (recortados na área visível, sem invadir a barra vertical)
        canvas.Save();
        canvas.ClipRect(new SKRect(0, bodyTop, _viewW, bodyTop + _bodyH));
        var m = _font!.Metrics;
        for (int i = first; i <= last; i++)
        {
            float y = bodyTop + i * _rowH - _scrollY;
            float baseline = y + _rowH / 2f - (m.Ascent + m.Descent) / 2f;
            object? item = ItemAt(i);

            foreach (var (col, cx, cw) in cols)
            {
                float sx = cx - _scrollX;
                if (sx + cw < 0 || sx > _viewW) continue;
                DrawCellText(canvas, CellText(col, item), col.Align, sx, cw, baseline, _font, textP);
            }
        }
        canvas.Restore();
        canvas.Restore();
    }

    void DrawHeader(SKCanvas canvas, Palette pal, List<(Acr_GridColumn col, float x, float w)> cols, float w)
    {
        using (var bg = new SKPaint { Color = pal.SurfaceHover.ToSKColor() })
            canvas.DrawRect(0, 0, w, _headerH, bg);

        using (var lp = new SKPaint { StrokeWidth = 1, Color = pal.Border.ToSKColor() })
            canvas.DrawLine(0, _headerH - 0.5f, w, _headerH - 0.5f, lp);

        canvas.Save();
        canvas.ClipRect(new SKRect(0, 0, _viewW, _headerH));

        using var tp = new SKPaint { IsAntialias = true, Color = pal.TextMuted.ToSKColor() };
        using var sepP = new SKPaint { StrokeWidth = 1, Color = pal.Border.ToSKColor() };
        using var arrowP = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 1.8f,
            StrokeCap = SKStrokeCap.Round,
            StrokeJoin = SKStrokeJoin.Round,
            Color = pal.Primary.ToSKColor()
        };
        var m = _headerFont!.Metrics;
        float baseline = _headerH / 2f - (m.Ascent + m.Descent) / 2f;
        float cy = _headerH / 2f;

        for (int i = 0; i < cols.Count; i++)
        {
            var (col, cx, cw) = cols[i];
            float sx = cx - _scrollX;
            if (sx + cw < 0 || sx > _viewW) continue;

            bool isSorted = _sortCol == col && _sortDir != SortOrder.None;
            bool canSort = _allowSort && col.Sortable;
            float reserve = canSort && isSorted ? ArrowReserve : 0;

            var (tx, tw) = DrawCellText(canvas, col.HeaderText, col.Align, sx, cw, baseline, _headerFont, tp, reserve);

            if (isSorted)
            {
                float ax = col.Align == GridAlign.Right ? tx - 10 : tx + tw + 10;
                float d = _sortDir == SortOrder.Ascending ? -1 : 1;     // seta para cima (asc) ou para baixo (desc)
                using var path = new SKPath();
                path.MoveTo(ax - 4, cy - 2 * d);
                path.LineTo(ax, cy + 2 * d);
                path.LineTo(ax + 4, cy - 2 * d);
                canvas.DrawPath(path, arrowP);
            }

            // separador entre colunas (ajuda a achar a borda para redimensionar)
            if (i < cols.Count - 1 && col.Resizable && _allowResize)
            {
                float ex = sx + cw - 0.5f;
                canvas.DrawLine(ex, _headerH * 0.3f, ex, _headerH * 0.7f, sepP);
            }
        }
        canvas.Restore();
    }

    /// <summary>Desenha o texto com reticências. Devolve a posição X e a largura do texto desenhado.</summary>
    (float x, float w) DrawCellText(SKCanvas canvas, string text, GridAlign align, float cx, float cw,
                                    float baseline, SKFont font, SKPaint paint, float reserve = 0)
    {
        if (text.Length == 0) return (cx + CellPad, 0);
        float availW = cw - CellPad * 2 - reserve;
        if (availW <= 0) return (cx + CellPad, 0);

        text = Ellipsize(text, availW, font);
        float tw = font.MeasureText(text);
        float x = align switch
        {
            GridAlign.Right => cx + cw - CellPad - tw,
            GridAlign.Center => cx + (cw - reserve - tw) / 2f,
            _ => cx + CellPad
        };
        if (align == GridAlign.Right && reserve > 0) x = Math.Max(x, cx + CellPad + reserve);

        canvas.DrawText(text, x, baseline, font, paint);
        return (x, tw);
    }

    static string Ellipsize(string text, float maxW, SKFont font)
    {
        if (font.MeasureText(text) <= maxW) return text;

        const string el = "…";
        float elW = font.MeasureText(el);
        if (elW > maxW) return "";

        int lo = 0, hi = text.Length;          // maior k tal que text[..k] + "…" cabe
        while (lo < hi)
        {
            int mid = (lo + hi + 1) / 2;
            if (font.MeasureText(text[..mid]) + elW <= maxW) lo = mid; else hi = mid - 1;
        }
        return text[..lo].TrimEnd() + el;
    }

    void DrawScrollbars(SKCanvas canvas, Palette pal, float w, float h)
    {
        var color = pal.TextMuted.ToSKColor();

        if (_needV)
        {
            int total = Count * _rowH;
            float thumbH = Math.Max(28, _bodyH * (float)_bodyH / total);
            float track = _bodyH - thumbH;
            float top = _headerH + (MaxScrollY == 0 ? 0 : track * _scrollY / MaxScrollY);
            _vThumb = new SKRect(w - ScrollW - 3, top, w - 3, top + thumbH);

            using var p = new SKPaint { IsAntialias = true, Color = color.WithAlpha(_dragV ? (byte)0xB0 : (byte)0x70) };
            canvas.DrawRoundRect(_vThumb, ScrollW / 2f, ScrollW / 2f, p);
        }

        if (_needH)
        {
            float thumbW = Math.Max(28, _viewW * (float)_viewW / _contentW);
            float track = _viewW - thumbW;
            float left = MaxScrollX == 0 ? 0 : track * _scrollX / MaxScrollX;
            _hThumb = new SKRect(left, h - ScrollW - 3, left + thumbW, h - 3);

            using var p = new SKPaint { IsAntialias = true, Color = color.WithAlpha(_dragH ? (byte)0xB0 : (byte)0x70) };
            canvas.DrawRoundRect(_hThumb, ScrollW / 2f, ScrollW / 2f, p);
        }
    }

    void EnsureFonts()
    {
        string key = $"{Font.FontFamily.Name}|{Font.SizeInPoints}|{DeviceDpi}";
        if (key == _fontKey && _font != null) return;
        _fontKey = key;

        _font?.Dispose(); _headerFont?.Dispose(); _tfReg?.Dispose(); _tfSemi?.Dispose();
        float px = Font.SizeInPoints * DeviceDpi / 72f;
        _tfReg = SKTypeface.FromFamilyName(Font.FontFamily.Name, SKFontStyle.Normal);
        _tfSemi = SKTypeface.FromFamilyName(Font.FontFamily.Name,
            new SKFontStyle(SKFontStyleWeight.SemiBold, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright));
        _font = new SKFont(_tfReg, px) { Subpixel = true };
        _headerFont = new SKFont(_tfSemi, px * 0.95f) { Subpixel = true };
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
        var pal = Theme.Colors;
        g.Clear(Backdrop());
        g.SmoothingMode = SmoothingMode.AntiAlias;

        float r = EffRadius;
        using var path = RoundedPath(new RectangleF(0, 0, Width - 1, Height - 1), r);
        using (var b = new SolidBrush(pal.Surface)) g.FillPath(b, path);

        var state = g.Save();
        g.SetClip(path, CombineMode.Intersect);
        using (var hb = new SolidBrush(pal.SurfaceHover)) g.FillRectangle(hb, 0, 0, Width, _headerH);
        using (var pen = new Pen(pal.Border))
        {
            g.DrawLine(pen, 0, _headerH, Width, _headerH);
            for (int y = _headerH + _rowH; y < Height; y += _rowH) g.DrawLine(pen, 0, y, Width, y);
        }

        string head = _cols.Count > 0
            ? string.Join("     ", _cols.Where(c => c.Visible).Select(c => c.HeaderText))
            : "Acr_DataGridSk";
        TextRenderer.DrawText(g, head, Font, new Rectangle((int)CellPad, 0, Width - 24, _headerH), pal.TextMuted,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        g.Restore(state);

        if (_showBorder)
            using (var pen = new Pen(pal.Border)) g.DrawPath(pen, path);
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

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Theme.Changed -= OnThemeChanged;
            if (_data is IBindingList bl) bl.ListChanged -= OnListChanged;
            _font?.Dispose(); _headerFont?.Dispose();
            _tfReg?.Dispose(); _tfSemi?.Dispose();
        }
        base.Dispose(disposing);
    }
}