using System.Numerics;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace MonitorSurround;

internal sealed partial class LayoutPlot
{
    private const string OriginUrl = "https://room.monitor-surround.invalid/";
    private WebView2? browser;
    private bool ready;
    public event Action<string>? RendererFailed;

    public async void StartRenderer()
    {
        try
        {
            var view = new WebView2
            {
                Dock = DockStyle.Fill, Visible = false, DefaultBackgroundColor = MainForm.Background,
                AccessibleName = L.T("Three.js 모니터 배치", "Three.js display layout", "Three.js モニター配置", "Three.js 显示器布局"),
                CreationProperties = new CoreWebView2CreationProperties
                {
                    UserDataFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "MonitorSurround", "WebView2")
                }
            };
            browser = view;
            Controls.Add(view);
            await view.EnsureCoreWebView2Async();
            if (IsDisposed || view.IsDisposed) return;
            var core = view.CoreWebView2;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.IsZoomControlEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.AreHostObjectsAllowed = false;
            core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All,
                CoreWebView2WebResourceRequestSourceKinds.All);
            core.WebResourceRequested += (_, args) =>
            {
                var uri = args.Request.Uri;
                string file = uri.StartsWith(OriginUrl, StringComparison.Ordinal) ? uri[OriginUrl.Length..] : "";
                var stream = file is "index.html" or "room.js" or "three.module.js" or "three.core.js" or "LICENSE"
                    ? typeof(LayoutPlot).Assembly.GetManifestResourceStream("room/" + file) : null;
                string type = file == "index.html" ? "text/html" : "text/javascript";
                args.Response = stream == null
                    ? core.Environment.CreateWebResourceResponse(null, 404, "Not found", "")
                    : core.Environment.CreateWebResourceResponse(stream, 200, "OK",
                        $"Content-Type: {type}; charset=utf-8\r\nCache-Control: no-store");
            };
            core.NavigationStarting += (_, args) => args.Cancel = args.Uri != OriginUrl + "index.html";
            core.NewWindowRequested += (_, args) => args.Handled = true;
            core.WebMessageReceived += ReceiveMessage;
            core.ProcessFailed += (_, _) => UseNativeView();
            core.NavigationCompleted += (_, args) => { if (!args.IsSuccess) UseNativeView(); };
            core.Navigate(OriginUrl + "index.html");
        }
        catch (Exception) { UseNativeView(); }
    }

    private void UseNativeView()
    {
        if (IsDisposed || browser == null) return;
        ready = false;
        browser.Visible = false;
        RendererFailed?.Invoke(L.T("Three.js 화면을 열 수 없어 기본 배치 보기를 사용합니다. WebView2와 WebGL을 확인하세요.", "Using the basic layout. Check WebView2 and WebGL to enable 3D.", "基本の配置画面を使用します。WebView2 と WebGL を確認してください。", "已切换为基本布局视图。请检查 WebView2 和 WebGL。"));
    }

    private void SendView()
    {
        if (ready) browser!.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new { view = (int)View }));
    }

    private void SendLayout()
    {
        if (!ready) return;
        static float[] Point(Vector3 p) => [p.X, p.Z, -p.Y];
        var layout = speakers.Select(item => new
        {
            index = item.Index, enabled = item.Setup.Enabled, original = item.Original,
            center = Point(item.Setup.Center), left = Point(item.Setup.Left), right = Point(item.Setup.Right),
            panel = item.Setup.Panel
        });
        var sourceList = sources.Select(item => new
        {
            id = item.Id, name = item.Name, position = Point(item.Position.Center),
            displayIndex = item.DisplayIndex, autoTracked = item.AutoTracked,
            active = item.Active, color = item.Color
        });
        var primary = sources.FirstOrDefault()?.Position.Center ?? SoundPosition.Default.Center;
        browser!.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new
        {
            selected, selectedSource = selectedSourceId, effect,
            music = Point(primary), sources = sourceList, speakers = layout
        }));
    }

    private void ReceiveMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs args)
    {
        if (args.Source != OriginUrl + "index.html" || IsDisposed) return;
        using var json = JsonDocument.Parse(args.WebMessageAsJson);
        var message = json.RootElement;
        switch (message.GetProperty("action").GetString())
        {
            case "ready":
                ready = true;
                browser!.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new { language = L.Code }));
                browser!.Visible = true;
                SendView();
                SendLayout();
                break;
            case "failed":
                UseNativeView();
                break;
            case "orbit":
                View = RoomView.Orbit;
                ViewChanged?.Invoke(View);
                break;
            case "selectSource":
            case "moveSource":
                string? sourceId = message.TryGetProperty("sourceId", out var idProp) ? idProp.GetString() : null;
                if (string.IsNullOrEmpty(sourceId) || FindSource(sourceId) == null) return;
                if (message.TryGetProperty("point", out var sourcePoint))
                {
                    if (selected != 0 || !string.Equals(sourceId, selectedSourceId, StringComparison.OrdinalIgnoreCase)) return;
                    var value = new Vector3(sourcePoint[0].GetSingle(), -sourcePoint[2].GetSingle(), sourcePoint[1].GetSingle());
                    if (float.IsFinite(value.LengthSquared())) SourceMoved?.Invoke(sourceId, value);
                }
                else SourceSelected?.Invoke(sourceId);
                break;
            case "select":
            case "move":
            case "turn":
                int index = message.GetProperty("index").GetInt32();
                if (index != 0 && !speakers.Any(item => item.Index == index)) return;
                if (message.TryGetProperty("angle", out var angle))
                {
                    if (index == selected && angle.TryGetDecimal(out var degrees)) Turned?.Invoke(degrees);
                }
                else if (message.TryGetProperty("point", out var point))
                {
                    if (index != selected) return;
                    var value = new Vector3(point[0].GetSingle(), -point[2].GetSingle(), point[1].GetSingle());
                    if (float.IsFinite(value.LengthSquared())) Moved?.Invoke(value);
                }
                else ItemSelected?.Invoke(index);
                break;
        }
    }
}
