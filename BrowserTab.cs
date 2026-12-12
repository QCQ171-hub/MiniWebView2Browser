namespace MiniWebView2Browser;

public sealed class BrowserTab
{
    public string Id { get; } = Guid.NewGuid().ToString("N");
    public string Title { get; private set; } = "新标签页";
    public string Url { get; private set; } = "about:blank";

    public void SetUrl(string url)
    {
        Url = string.IsNullOrEmpty(url) ? "about:blank" : url;
        if (string.IsNullOrWhiteSpace(Title) || Title == "新标签页") Title = Truncate(Url, 28);
    }

    public void SetTitle(string title)
    {
        Title = string.IsNullOrWhiteSpace(title) ? Url : title;
    }

    private static string Truncate(string s, int max) =>
        string.IsNullOrEmpty(s) ? "新标签页" : s.Length <= max ? s : s[..max] + "…";
}
