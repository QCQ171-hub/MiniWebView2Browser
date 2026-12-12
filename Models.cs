using System.Text.Json.Serialization;

namespace MiniWebView2Browser;

public sealed class AppSettings
{
    public string SearchEngine { get; set; } = "bing";
    public string HomePage { get; set; } = "about:blank";
    public int ZoomPercent { get; set; } = 100;
    public List<string> ExtraBrowserArgs { get; set; } = new();
}

public static class SearchEngines
{
    public static readonly Dictionary<string, string> Templates = new(StringComparer.OrdinalIgnoreCase)
    {
        ["bing"] = "https://www.bing.com/search?q={q}",
        ["google"] = "https://www.google.com/search?q={q}",
        ["duckduckgo"] = "https://duckduckgo.com/?q={q}",
        ["baidu"] = "https://www.baidu.com/s?wd={q}",
        ["sogou"] = "https://www.sogou.com/web?query={q}",
        ["yandex"] = "https://yandex.com/search/?text={q}",
    };

    public static string ResolveUrl(string input, string engineKey)
    {
        var text = input.Trim();
        if (text.Length == 0) return "about:blank";

        if (Uri.TryCreate(text, UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeFile ||
             uri.Scheme == "about" || uri.Scheme == Uri.UriSchemeData))
            return uri.AbsoluteUri;

        if (text.StartsWith("about:", StringComparison.OrdinalIgnoreCase) ||
            text.StartsWith("data:", StringComparison.OrdinalIgnoreCase) ||
            text.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase))
            return text;

        if (text.Contains('.') && !text.Contains(' '))
            return "https://" + text;

        if (!Templates.TryGetValue(engineKey, out var template))
            template = Templates["bing"];
        return template.Replace("{q}", Uri.EscapeDataString(text));
    }
}

public sealed class UserScript
{
    public string Name { get; set; } = "未命名脚本";
    public string Namespace { get; set; } = "";
    public string Description { get; set; } = "";
    public string Version { get; set; } = "1.0";
    public string Author { get; set; } = "";
    public List<string> Match { get; set; } = new() { "*://*/*" };
    public List<string> ExcludeMatch { get; set; } = new();
    public bool RunAtDocumentEnd { get; set; } = true;
    public bool NoFrames { get; set; }
    [JsonIgnore] public string FilePath { get; set; } = "";
    [JsonIgnore] public string Code { get; set; } = "";

    public bool Matches(string url)
    {
        if (Match.Count == 0) return false;
        if (ExcludeMatch.Any(p => WildcardMatch(p, url))) return false;
        return Match.Any(p => WildcardMatch(p, url));
    }

    public static bool WildcardMatch(string pattern, string url)
    {
        if (string.Equals(pattern, "*", StringComparison.Ordinal)) return true;
        if (pattern.StartsWith("*://*/*", StringComparison.Ordinal)) return true;

        var rx = "^" + string.Join("", pattern.Select((c, i) =>
        {
            if (c == '*') return i + 1 < pattern.Length && pattern[i + 1] == '*' ? ".*" : "[^:/?#]*";
            if (c == '?') return ".";
            return System.Text.RegularExpressions.Regex.Escape(c.ToString());
        })) + "$";
        try
        {
            return System.Text.RegularExpressions.Regex.IsMatch(url, rx,
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        }
        catch
        {
            return false;
        }
    }
}
