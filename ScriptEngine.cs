using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MiniWebView2Browser;

public sealed class ScriptEngine
{
    private readonly string _scriptsDir;
    private readonly List<UserScript> _scripts = new();
    private DateTime _lastScan = DateTime.MinValue;

    public ScriptEngine(string scriptsDir)
    {
        _scriptsDir = scriptsDir;
        Directory.CreateDirectory(_scriptsDir);
        Scan();
    }

    public IReadOnlyList<UserScript> Scripts => _scripts;

    public sealed record UserScriptSnapshot(string FilePath, string Code);

    public void Scan()
    {
        var found = new List<UserScript>();
        foreach (var file in Directory.EnumerateFiles(_scriptsDir, "*.user.js", SearchOption.AllDirectories))
        {
            try
            {
                var script = Parse(File.ReadAllText(file, Encoding.UTF8));
                script.FilePath = file;
                found.Add(script);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"脚本解析失败 {file}: {ex.Message}");
            }
        }
        _scripts.Clear();
        _scripts.AddRange(found.OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase));
        _lastScan = DateTime.UtcNow;
    }

    public void ScanIfChanged()
    {
        var latest = Directory.EnumerateFiles(_scriptsDir, "*.user.js", SearchOption.AllDirectories)
            .Select(f => (Time: File.GetLastWriteTimeUtc(f), Length: f.GetLengthSafe()))
            .DefaultIfEmpty()
            .Aggregate((a, b) => (Time: a.Time > b.Time ? a.Time : b.Time, Length: a.Length + b.Length));
        if (latest.Time > _lastScan || latest.Length != _scripts.Sum(s => s.FilePath.GetLengthSafe()))
            Scan();
    }

    public static UserScript Parse(string source)
    {
        var script = new UserScript { Code = source };
        var headerEnd = source.IndexOf("==", source.IndexOf("==UserScript==", StringComparison.OrdinalIgnoreCase) + 14,
            StringComparison.Ordinal);
        var header = source;
        if (source.Contains("==UserScript==", StringComparison.OrdinalIgnoreCase) && headerEnd > 0)
        {
            header = source[..headerEnd];
            script.Code = source[headerEnd..];
        }

        foreach (var line in header.Split('\n'))
        {
            var m = Regex.Match(line, @"^\s*//\s*@([A-Za-z-]+)\s+(.+?)\s*$");
            if (!m.Success) continue;
            var key = m.Groups[1].Value;
            var val = m.Groups[2].Value.Trim();
            switch (key.ToLowerInvariant())
            {
                case "name": script.Name = val; break;
                case "namespace": script.Namespace = val; break;
                case "description": script.Description = val; break;
                case "version": script.Version = val; break;
                case "author": script.Author = val; break;
                case "match": script.Match.Add(val); break;
                case "excludematch":
                case "exclude": script.ExcludeMatch.Add(val); break;
                case "run-at":
                    script.RunAtDocumentEnd = !val.Equals("document-start", StringComparison.OrdinalIgnoreCase);
                    break;
                case "noframes": script.NoFrames = true; break;
            }
        }
        if (script.Match.Count == 1 && script.Match[0] == "*://*/*" && !header.Contains("@match", StringComparison.OrdinalIgnoreCase))
            script.Match.Clear();
        if (script.Match.Count == 0) script.Match.Add("*://*/*");
        return script;
    }

    private const string GmShim = """
        window.GM_INFO = window.GM_INFO || {scriptHandler:'MiniWebView2Browser',version:'1.0.0'};
        window.GM = window.GM || {};
        window.GM_addStyle = window.GM_addStyle = function(css){const s=document.createElement('style');s.textContent=css;(document.head||document.documentElement).appendChild(s);return s;};
        window.GM_setValue = window.GM_setValue = function(k,v){try{localStorage.setItem('gm_'+k,JSON.stringify(v))}catch(e){}};
        window.GM_getValue = window.GM_getValue = function(k,d){try{const x=localStorage.getItem('gm_'+k);return x===null?d:JSON.parse(x)}catch(e){return d}};
        window.GM_deleteValue = window.GM_deleteValue = function(k){try{localStorage.removeItem('gm_'+k)}catch(e){}};
        window.GM_listValues = window.GM_listValues = function(){const a=[];try{for(let i=0;i<localStorage.length;i++){const k=localStorage.key(i);if(k&&k.startsWith('gm_'))a.push(k.slice(3))}}catch(e){}return a};
        window.GM_log = window.GM_log = function(...a){console.log('[GM]',...a);};
        window.GM_xmlhttpRequest = window.GM_xmlhttpRequest = function(o){const h=new Headers(o.headers||{});if(o.userAgent)h.set('User-Agent',o.userAgent);return fetch(o.url,{method:o.method||'GET',headers:h,body:o.data,credentials:'omit'}).then(async r=>{const text=await r.text();(o.onload||(()=>{}))({responseText:text,response:text,status:r.status,readyState:4,responseHeaders:''})});};
        window.GM_notification = window.GM_notification = function(t,b){console.log('[GM通知]',t,b);};
        window.unsafeWindow = window;
        """;

    // 一次性注册：所有脚本都注入，各自在页面里按 @match 自判。这样导航/后退/前进都无需动态增删。
    public string BuildGlobalInjection()
    {
        _lastScan = DateTime.UtcNow;
        var sb = new StringBuilder();
        sb.AppendLine("(() => {");
        sb.AppendLine(GmShim);
        sb.AppendLine("const __gmMatch=function(p,u){if(p==='*')return true;if(p==='*://*/*')return true;");
        sb.AppendLine(@"let r='^'+[...p].map((c,i)=>c==='*'?(i+1<p.length&&p[i+1]==='*'?'.*':'[^:/?#]*'):c==='?'?'.':c.replace(/[.*+?^${}()|[\]\\]/g,'\\$&')).join('')+'$';");
        sb.AppendLine("try{return new RegExp(r,'i').test(u)}catch(e){return false}};");
        foreach (var script in _scripts)
        {
            var matches = JsonSerializer.Serialize(script.Match);
            var excludes = JsonSerializer.Serialize(script.ExcludeMatch);
            var name = JsonSerializer.Serialize(script.Name);
            var noFrames = script.NoFrames ? "true" : "false";
            var runAtEnd = script.RunAtDocumentEnd ? "true" : "false";
            sb.AppendLine($"try{{const u=location.href;if({excludes}.some(p=>__gmMatch(p,u)))throw 0;if(!{matches}.some(p=>__gmMatch(p,u)))throw 0;if({noFrames}&&window.top!==window)throw 0;");
            sb.AppendLine($"const __gmRun=function(){{try{{");
            sb.AppendLine("(function(){");
            sb.AppendLine(script.Code);
            sb.AppendLine($"}})();}}catch(e){{console.error('[油猴脚本 '+{name}+']',e);}}}};");
            sb.AppendLine($"if({runAtEnd}&&document.readyState==='loading')document.addEventListener('DOMContentLoaded',__gmRun,{{once:true}});else __gmRun();");
            sb.AppendLine($"}}catch(e){{if(e!==0)console.error('[油猴脚本 '+{name}+']',e);}}");
        }
        sb.AppendLine("})();");
        return sb.ToString();
    }

    public static string WrapScriptSource(string source) => BuildInitScript(source);

    public static string BuildInitScript(string source)
    {
        var sb = new StringBuilder();
        sb.AppendLine("(() => {");
        sb.AppendLine("window.GM = window.GM || {};");
        sb.AppendLine("window.GM_addStyle = window.GM_addStyle = function(css){const s=document.createElement('style');s.textContent=css;(document.head||document.documentElement).appendChild(s);return s;};");
        sb.AppendLine("window.GM_setValue = window.GM_setValue = function(k,v){try{localStorage.setItem('gm_'+k,JSON.stringify(v))}catch(e){};};");
        sb.AppendLine("window.GM_getValue = window.GM_getValue = function(k,d){try{const x=localStorage.getItem('gm_'+k);return x===null?d:JSON.parse(x)}catch(e){return d}};");
        sb.AppendLine("window.GM_deleteValue = window.GM_deleteValue = function(k){try{localStorage.removeItem('gm_'+k)}catch(e){}};");
        sb.AppendLine("window.GM_listValues = window.GM_listValues = function(){const a=[];try{for(let i=0;i<localStorage.length;i++){const k=localStorage.key(i);if(k&&k.startsWith('gm_'))a.push(k.slice(3))}}catch(e){}return a};");
        sb.AppendLine("window.GM_log = window.GM_log = function(...a){console.log('[GM]',...a);};");
        sb.AppendLine("window.GM_xmlhttpRequest = window.GM_xmlhttpRequest = function(o){const h=new Headers(o.headers||{});if(o.userAgent)h.set('User-Agent',o.userAgent);return fetch(o.url,{method:o.method||'GET',headers:h,body:o.data,credentials:'omit'}).then(async r=>{const text=await r.text();(o.onload||(()=>{}))({responseText:text,response:text,status:r.status,readyState:4,responseHeaders:''})});};");
        sb.AppendLine("window.GM_notification = window.GM_notification = function(t,b){console.log('[GM通知]',t,b);};");
        sb.AppendLine("window.unsafeWindow = window;");
        sb.AppendLine(source);
        sb.AppendLine("})();");
        return sb.ToString();
    }
}

internal static class FileLengthExtensions
{
    public static long GetLengthSafe(this string path)
    {
        try { return new FileInfo(path).Length; } catch { return 0; }
    }
}
