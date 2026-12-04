namespace Acr.WindowsForms.Controls.Themes;

public enum ThemeMode { Light, Dark }

public sealed class Palette
{
    public Color Background { get; init; }
    public Color Surface { get; init; }
    public Color SurfaceHover { get; init; }
    public Color Border { get; init; }
    public Color Text { get; init; }
    public Color TextMuted { get; init; }
    public Color Primary { get; init; }
    public Color PrimaryHover { get; init; }
    public Color PrimaryPressed { get; init; }
    public Color OnPrimary { get; init; }
    public Color Danger { get; init; }
    public Color DangerHover { get; init; }
    public Color DangerPressed { get; init; }
    public Color DisabledBg { get; init; }
    public Color DisabledText { get; init; }
}

public static class Theme
{
    public static event EventHandler? Changed;

    static ThemeMode _mode = ThemeMode.Light;
    public static ThemeMode Mode
    {
        get => _mode;
        set
        {
            if (_mode == value) return;
            _mode = value;
            Changed?.Invoke(null, EventArgs.Empty); // avisa todos os controles
        }
    }

    public static bool IsDark => _mode == ThemeMode.Dark;
    public static Palette Colors => IsDark ? DarkPalette : LightPalette;

    public static int BorderRadius { get; set; } = 8;

    static Color C(string hex) => ColorTranslator.FromHtml(hex);

    static readonly Palette LightPalette = new()
    {
        Background = C("#F8FAFC"),
        Surface = C("#FFFFFF"),
        SurfaceHover = C("#F1F5F9"),
        Border = C("#E2E8F0"),
        Text = C("#0F172A"),
        TextMuted = C("#64748B"),
        Primary = C("#2563EB"),
        PrimaryHover = C("#1D4ED8"),
        PrimaryPressed = C("#1E40AF"),
        OnPrimary = Color.White,
        Danger = C("#DC2626"),
        DangerHover = C("#B91C1C"),
        DangerPressed = C("#991B1B"),
        DisabledBg = C("#E2E8F0"),
        DisabledText = C("#94A3B8")
    };

    static readonly Palette DarkPalette = new()
    {
        Background = C("#0F172A"),
        Surface = C("#1E293B"),
        SurfaceHover = C("#334155"),
        Border = C("#334155"),
        Text = C("#F1F5F9"),
        TextMuted = C("#94A3B8"),
        Primary = C("#3B82F6"),
        PrimaryHover = C("#60A5FA"),
        PrimaryPressed = C("#2563EB"),
        OnPrimary = Color.White,
        Danger = C("#EF4444"),
        DangerHover = C("#F87171"),
        DangerPressed = C("#DC2626"),
        DisabledBg = C("#1E293B"),
        DisabledText = C("#64748B")
    };
}
