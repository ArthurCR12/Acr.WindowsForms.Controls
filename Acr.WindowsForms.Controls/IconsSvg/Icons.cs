namespace Acr.WindowsForms.Controls.IconsSvg;

public enum IconKind
{
    None, Save, Check, Close, Add, Delete, Edit,
    Search, Refresh, Download, Upload, Print
}

public static class Icons
{
    // Moldura padrão do Lucide: só muda o conteúdo interno
    static string Wrap(string body) =>
        "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 24 24\" fill=\"none\" " +
        "stroke=\"currentColor\" stroke-width=\"2\" stroke-linecap=\"round\" " +
        "stroke-linejoin=\"round\">" + body + "</svg>";

    public static string Get(IconKind kind) => kind switch
    {
        IconKind.Save => Wrap(
            "<path d=\"M19 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h11l5 5v11a2 2 0 0 1-2 2z\"/>" +
            "<path d=\"M17 21v-8H7v8M7 3v5h8\"/>"),

        IconKind.Check => Wrap("<path d=\"M20 6 9 17l-5-5\"/>"),

        IconKind.Close => Wrap("<path d=\"M18 6 6 18\"/><path d=\"m6 6 12 12\"/>"),

        IconKind.Add => Wrap("<path d=\"M5 12h14\"/><path d=\"M12 5v14\"/>"),

        IconKind.Delete => Wrap(
            "<path d=\"M3 6h18\"/>" +
            "<path d=\"M19 6v14c0 1-1 2-2 2H7c-1 0-2-1-2-2V6\"/>" +
            "<path d=\"M8 6V4c0-1 1-2 2-2h4c1 0 2 1 2 2v2\"/>" +
            "<line x1=\"10\" x2=\"10\" y1=\"11\" y2=\"17\"/>" +
            "<line x1=\"14\" x2=\"14\" y1=\"11\" y2=\"17\"/>"),

        IconKind.Edit => Wrap(
            "<path d=\"M17 3a2.85 2.83 0 1 1 4 4L7.5 20.5 2 22l1.5-5.5Z\"/>" +
            "<path d=\"m15 5 4 4\"/>"),

        IconKind.Search => Wrap(
            "<circle cx=\"11\" cy=\"11\" r=\"8\"/><path d=\"m21 21-4.3-4.3\"/>"),

        IconKind.Refresh => Wrap(
            "<path d=\"M3 12a9 9 0 0 1 9-9 9.75 9.75 0 0 1 6.74 2.74L21 8\"/>" +
            "<path d=\"M21 3v5h-5\"/>" +
            "<path d=\"M21 12a9 9 0 0 1-9 9 9.75 9.75 0 0 1-6.74-2.74L3 16\"/>" +
            "<path d=\"M8 16H3v5\"/>"),

        IconKind.Download => Wrap(
            "<path d=\"M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4\"/>" +
            "<polyline points=\"7 10 12 15 17 10\"/>" +
            "<line x1=\"12\" x2=\"12\" y1=\"15\" y2=\"3\"/>"),

        IconKind.Upload => Wrap(
            "<path d=\"M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4\"/>" +
            "<polyline points=\"17 8 12 3 7 8\"/>" +
            "<line x1=\"12\" x2=\"12\" y1=\"3\" y2=\"15\"/>"),

        IconKind.Print => Wrap(
            "<path d=\"M6 18H4a2 2 0 0 1-2-2v-5a2 2 0 0 1 2-2h16a2 2 0 0 1 2 2v5a2 2 0 0 1-2 2h-2\"/>" +
            "<path d=\"M6 9V3a1 1 0 0 1 1-1h10a1 1 0 0 1 1 1v6\"/>" +
            "<rect x=\"6\" y=\"14\" width=\"12\" height=\"8\" rx=\"1\"/>"),

        _ => ""
    };
}