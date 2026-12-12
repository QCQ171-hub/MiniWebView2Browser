# 星轨浏览器 · Mini WebView2

一个现代风格的 WebView2 浏览器：**Chrome 式圆角界面 + 顶部多标签页 + 右侧脚本菜单**，每个标签页拥有独立的 WebView2 实例（切换不丢页面状态）。除了浏览器基本操作，只提供一个实用功能——**油猴脚本（UserScript）执行器**。

## 特性

- **多标签页**：每个标签独立 WebView2 实例，切换标签保留各自的页面、滚动位置与表单状态，不会重新导航。支持 `Ctrl+T` 新建、`Ctrl+W` 关闭、中键标签栏新建、标签右上角关闭。
- **Chrome 风格界面**：无边框窗口 + 圆角、自定义标题栏（最小化/最大化/关闭）、圆角地址栏与搜索引擎切换、深色配色；菜单与脚本入口收进右侧抽屉（点工具栏 ☰ 展开）。
- **油猴脚本执行器**：自动扫描脚本目录，解析 `==UserScript==` 头，支持 `@match` / `@exclude` / `@run-at` / `@noframes`，并提供常用 `GM_*` API。脚本按实例独立注册。
- **可切换搜索引擎**：Bing / Google / DuckDuckGo / 百度 / 搜狗 / Yandex，地址栏直接输入关键词即可搜索。
- **自动节流**：关闭扩展、后台网络、同步、翻译等 Windows/Edge 后台特性，进一步压低内存与流量。

## 编译与运行

要求：

- .NET 11 SDK（Windows）
- WebView2 Runtime（Win11 已内置；Win10 需安装 [Evergreen Runtime](https://developer.microsoft.com/microsoft-edge/webview2/)）

```powershell
dotnet restore
dotnet build -c Release
.\bin\Release\net11.0-windows\MiniWebView2Browser.exe
```

## 数据目录

所有运行时数据位于 `%AppData%\MiniWebView2Browser`：

| 路径 | 说明 |
| --- | --- |
| `settings.json` | 搜索引擎等设置 |
| `scripts\*.user.js` | 油猴脚本（支持子目录） |
| `webview-data\` | WebView2 用户数据目录 |

首次运行会自动在脚本目录生成一个「示例-高亮链接.user.js」，用于验证脚本已生效。**修改脚本后，在「脚本 → 重新载入脚本」使其生效。**

## 编写油猴脚本

脚本就是标准的 `*.user.js` 文件，直接放进脚本目录：

```js
// ==UserScript==
// @name         我的脚本
// @match        https://example.com/*
// @run-at       document-end
// ==/UserScript==
GM_addStyle('body{background:#000}');
GM_log('脚本已运行：' + location.href);
```

已实现的 `GM_*` API：

- `GM_addStyle(css)`
- `GM_setValue` / `GM_getValue` / `GM_deleteValue` / `GM_listValues`（基于 localStorage）
- `GM_log`
- `GM_xmlhttpRequest`（基于 fetch）
- `GM_notification`（输出到控制台）
- `unsafeWindow`
- `GM_info`

`@match` 支持 `*`、`*://*/*` 以及 `*` 通配符和 `?` 单字符通配；`@exclude` / `@exclude-match` 用于排除。`@run-at document-start` 会在文档开始时就执行，默认在 `DOMContentLoaded` 执行。

## 快捷键

| 快捷键 | 功能 |
| --- | --- |
| `Ctrl+T` | 新建标签页 |
| `Ctrl+W` | 关闭当前标签页 |
| `Ctrl+L` | 聚焦地址栏 |
| `Ctrl+R` / `F5` | 刷新 |
| `Ctrl+E` | 地址栏搜索/导航 |
| 中键点击标签栏空白处 | 新建标签页 |

## 技术选型

使用 **C# + WinForms + WebView2**，而不是 Rust + Tauri：在 Windows 上 WebView2 是原生组件，无需打包额外的 webview 运行时；每个标签独立实例换来正确的页面状态隔离。UI 自绘（圆角窗口、标签按钮、图标按钮）不依赖第三方控件库。
