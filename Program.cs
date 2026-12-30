using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Raylib_cs;

enum OsStage
{
    Install,
    Boot,
    Desktop
}

class DlItem
{
    public string Name;
    public string Status;
    public long Bytes;
    public bool Done;
    public bool Err;

    public DlItem(string name)
    {
        Name = name;
        Status = "Downloading...";
    }
}

class WebTab
{
    public string Title;
    public string Url;
    public string Status;
    public bool Loading;
    public bool Home;
    public ArrayList Lines = new ArrayList();
    public ArrayList Back = new ArrayList();
    public ArrayList Fwd = new ArrayList();

    public WebTab(string title, string url, bool home)
    {
        Title = title;
        Url = url;
        Home = home;
        Status = home ? "New Tab" : "Ready";
    }
}

class WinBox
{
    public string Id;
    public string Title;
    public Rectangle Rect;
    public Rectangle Saved;
    public bool Open;
    public bool Max;
    public bool Drag;
    public bool Resize;
    public float Anim;
    public Vector2 Offset;

    public WinBox(string id, string title, float x, float y, float w, float h, bool open)
    {
        Id = id;
        Title = title;
        Rect = new Rectangle(x, y, w, h);
        Saved = Rect;
        Open = open;
        Anim = open ? 1f : 0f;
    }
}

class Program
{
    static HttpClient Http = MakeHttp();

    static HttpClient MakeHttp()
    {
        HttpClientHandler handler = new HttpClientHandler();
        string proxyFile = Path.Combine(Directory.GetCurrentDirectory(), "BCSystem", "proxy.txt");
        if (File.Exists(proxyFile))
        {
            string px = File.ReadAllText(proxyFile).Trim();
            if (px.Length > 0)
            {
                handler.Proxy = new System.Net.WebProxy(px);
                handler.UseProxy = true;
            }
        }
        HttpClient c = new HttpClient(handler);
        c.Timeout = TimeSpan.FromSeconds(15);
        c.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 BCEngine/11");
        return c;
    }

    static void Main()
    {
        Raylib.SetConfigFlags(ConfigFlags.ResizableWindow | ConfigFlags.VSyncHint);
        Raylib.InitWindow(1440, 860, "BC Engine");
        Raylib.InitAudioDevice();
        Raylib.SetTargetFPS(60);

        Sound sClick = MakeTone(760f, 0.045f, 0.13f);
        Sound sOpen = MakeTone(520f, 0.10f, 0.15f);
        Sound sDone = MakeTone(880f, 0.16f, 0.16f);
        Sound sBoot = MakeChord(261.63f, 329.63f, 392.00f, 0.55f, 0.18f);
        bool sfx = true;

        Texture2D wall0 = MakeWall(480, 270, new Color(10, 22, 52, 255), new Color(42, 134, 255, 255), new Color(118, 212, 255, 255));
        Texture2D wall1 = MakeWall(480, 270, new Color(24, 14, 52, 255), new Color(128, 68, 232, 255), new Color(224, 132, 255, 255));
        Texture2D wall2 = MakeWall(480, 270, new Color(8, 30, 34, 255), new Color(24, 158, 136, 255), new Color(108, 240, 200, 255));
        int theme = 0;

        string rootDir = Directory.GetCurrentDirectory();
        string dlDir = Path.Combine(rootDir, "Downloads");
        string sysDir = Path.Combine(rootDir, "BCSystem");
        Directory.CreateDirectory(dlDir);
        Directory.CreateDirectory(sysDir);
        string iniPath = Path.Combine(sysDir, "kernel.ini");
        if (!File.Exists(iniPath))
        {
            File.WriteAllText(iniPath, "OS=BC Engine 11 Pro\nBuild=26100\nBrowser=BC Chrome\nFullscreen=F11\n");
        }

        OsStage stage = OsStage.Install;
        float progress = 0f;
        float bootTimer = 0f;
        bool bootPlayed = false;
        float clock = 0f;
        float startAnim = 0f;
        bool startOpen = false;
        string toast = "";
        float toastTimer = 0f;

        var steps = "Mounting BCSystem and Downloads...|Loading BC Chrome engine...|Initializing audio synth...|Starting BC Engine desktop...".Split('|');

        ArrayList wins = new ArrayList
        {
            new WinBox("files", "BC Explorer", 112, 36, 980, 640, false),
            new WinBox("downloads", "BC Downloads", 200, 90, 860, 520, false),
            new WinBox("system", "BC System", 180, 70, 860, 540, false),
            new WinBox("console", "BC Terminal", 150, 86, 940, 580, false),
            new WinBox("browser", "BC Chrome", 112, 18, 1260, 760, true)
        };

        string curDir = rootDir;
        int expTab = 0;
        var expTabs = "Project|Downloads|BCSystem|Preview".Split('|');
        ArrayList entries = LoadDir(curDir);
        string prevTitle = "No file selected";
        ArrayList prevLines = new ArrayList { "Click any file to preview it." };
        int counter = 1;

        ArrayList dls = new ArrayList();
        ArrayList tabs = new ArrayList { new WebTab("New Tab", "bc://newtab", true) };
        int tabIdx = 0;
        string urlBox = "https://example.com";
        bool urlFocus = false;

        ArrayList termLines = new ArrayList
        {
            "BC Engine Terminal [Build 11.0.26100]",
            "Commands: help, ls, cd DIR, cd .., mkdir NAME, touch NAME, rm NAME, cat FILE, dl URL, chrome URL, f11, theme, reboot, clear"
        };
        string termInput = "";

        while (!Raylib.WindowShouldClose())
        {
            float dt = Math.Min(Raylib.GetFrameTime(), 0.05f);
            clock += dt;
            if (toastTimer > 0f) toastTimer = Math.Max(0f, toastTimer - dt);

            if (Raylib.IsKeyPressed(KeyboardKey.F11))
            {
                Raylib.ToggleFullscreen();
                Play(sOpen, sfx);
                toast = Raylib.IsWindowFullscreen() ? "Fullscreen ON (F11)" : "Fullscreen OFF (F11)";
                toastTimer = 2f;
            }

            int sw = Raylib.GetScreenWidth();
            int sh = Raylib.GetScreenHeight();
            Vector2 m = Raylib.GetMousePosition();
            bool click = Raylib.IsMouseButtonPressed(MouseButton.Left);
            bool down = Raylib.IsMouseButtonDown(MouseButton.Left);
            Texture2D wall = theme == 0 ? wall0 : (theme == 1 ? wall1 : wall2);

            Raylib.BeginDrawing();

            if (stage == OsStage.Install)
            {
                progress = Math.Min(1f, progress + dt * 0.34f);
                DrawWall(wall, sw, sh);
                Raylib.DrawRectangle(0, 0, sw, sh, new Color(5, 10, 22, 180));
                float cw = Math.Min(640, sw - 60);
                float ch = 290;
                float cx = (sw - cw) * 0.5f;
                float cy = (sh - ch) * 0.5f;
                Raylib.DrawRectangleRounded(new Rectangle(cx, cy, cw, ch), 0.06f, 12, new Color(20, 28, 44, 244));
                Raylib.DrawRectangleRoundedLinesEx(new Rectangle(cx, cy, cw, ch), 0.06f, 12, 1.4f, new Color(108, 182, 255, 180));
                DrawLogo(cx + 46, cy + 48, 12f, new Color(84, 178, 255, 255));
                Raylib.DrawText("BC Engine 11 Setup", (int)cx + 76, (int)cy + 36, 26, Color.RayWhite);
                int si = Math.Min(steps.Length - 1, (int)(progress * steps.Length));
                Raylib.DrawText(steps.GetValue(si)!.ToString()!, (int)cx + 34, (int)cy + 104, 18, new Color(195, 218, 248, 255));
                Rectangle bg = new Rectangle(cx + 34, cy + 154, cw - 68, 16);
                Raylib.DrawRectangleRounded(bg, 0.5f, 8, new Color(40, 54, 82, 255));
                Raylib.DrawRectangleRounded(new Rectangle(bg.X, bg.Y, Math.Max(14, bg.Width * progress), bg.Height), 0.5f, 8, new Color(76, 168, 255, 255));
                Raylib.DrawText((int)(progress * 100f) + "%", (int)cx + 34, (int)cy + 186, 20, new Color(138, 208, 255, 255));
                Raylib.DrawText("F11 Fullscreen  |  SPACE Skip", (int)cx + 34, (int)cy + 244, 15, new Color(156, 174, 202, 255));
                if (progress >= 1f || Raylib.IsKeyPressed(KeyboardKey.Space))
                {
                    stage = OsStage.Boot;
                    bootTimer = 0f;
                    bootPlayed = false;
                }
            }
            else if (stage == OsStage.Boot)
            {
                if (!bootPlayed) { Play(sBoot, sfx); bootPlayed = true; }
                bootTimer += dt;
                Raylib.ClearBackground(new Color(4, 6, 12, 255));
                float cx = sw * 0.5f;
                float cy = sh * 0.5f - 28f;
                DrawLogo(cx, cy, 26f * (0.93f + 0.07f * MathF.Sin(clock * 4f)), new Color(68, 168, 255, 255));
                for (int i = 0; i < 6; i++)
                {
                    float a = clock * 4.5f - i * 0.45f;
                    Raylib.DrawCircleV(new Vector2(cx + MathF.Cos(a) * 22f, cy + 92f + MathF.Sin(a) * 22f), 3.4f, new Color((byte)215, (byte)235, (byte)255, (byte)(255 - i * 36)));
                }
                Raylib.DrawText("BC Engine", (int)cx - 48, (int)cy + 134, 22, Color.RayWhite);
                if (bootTimer >= 1.8f || Raylib.IsKeyPressed(KeyboardKey.Space)) stage = OsStage.Desktop;
            }
            else
            {
                DrawWall(wall, sw, sh);
                DrawIcon(16, 20, "Chrome", 1, m, click, () => { Focus(wins, "browser"); Play(sOpen, sfx); });
                DrawIcon(16, 112, "Explorer", 0, m, click, () => { Focus(wins, "files"); entries = LoadDir(curDir); Play(sOpen, sfx); });
                DrawIcon(16, 204, "Downloads", 2, m, click, () => { Focus(wins, "downloads"); Play(sOpen, sfx); });
                DrawIcon(16, 296, "Terminal", 3, m, click, () => { Focus(wins, "console"); Play(sOpen, sfx); });
                DrawIcon(16, 388, "System", 4, m, click, () => { Focus(wins, "system"); Play(sOpen, sfx); });

                WinBox? top = null;
                for (int i = wins.Count - 1; i >= 0; i--)
                {
                    WinBox c = (WinBox)wins[i]!;
                    if (c.Open) { top = c; break; }
                }
                if (click)
                {
                    for (int i = wins.Count - 1; i >= 0; i--)
                    {
                        WinBox c = (WinBox)wins[i]!;
                        if (c.Open && Raylib.CheckCollisionPointRec(m, c.Rect))
                        {
                            wins.RemoveAt(i);
                            wins.Add(c);
                            top = c;
break;
}
}
}
for (int i = 0; i < wins.Count; i++)
{
WinBox w = (WinBox)wins[i]!;
w.Anim += ((w.Open ? 1f : 0f) - w.Anim) * Math.Min(1f, dt * 15f);
if (!w.Open && w.Anim < 0.04f) continue;
Rectangle bar = new Rectangle(w.Rect.X, w.Rect.Y, w.Rect.Width - 88, 38);
Rectangle maxB = new Rectangle(w.Rect.X + w.Rect.Width - 78, w.Rect.Y + 6, 34, 26);
Rectangle clsB = new Rectangle(w.Rect.X + w.Rect.Width - 40, w.Rect.Y + 6, 34, 26);
Rectangle grip = new Rectangle(w.Rect.X + w.Rect.Width - 18, w.Rect.Y + w.Rect.Height - 18, 18, 18);
if (w.Open && click && Raylib.CheckCollisionPointRec(m, clsB)) { w.Open = false; Play(sClick, sfx); continue; }
if (w.Open && click && Raylib.CheckCollisionPointRec(m, maxB))
{
if (!w.Max) { w.Saved = w.Rect; w.Rect = new Rectangle(0, 0, sw, sh - 52); w.Max = true; }
else { w.Rect = w.Saved; w.Max = false; }
Play(sClick, sfx);
}
if (w.Open && !w.Max && click && Raylib.CheckCollisionPointRec(m, grip)) w.Resize = true;
else if (w.Open && !w.Max && click && Raylib.CheckCollisionPointRec(m, bar)) { w.Drag = true; w.Offset = new Vector2(m.X - w.Rect.X, m.Y - w.Rect.Y); }
if (!down) { w.Drag = false; w.Resize = false; }
if (w.Drag) { w.Rect.X = Math.Clamp(m.X - w.Offset.X, 0, Math.Max(0, sw - 120)); w.Rect.Y = Math.Clamp(m.Y - w.Offset.Y, 0, Math.Max(0, sh - 92)); }
if (w.Resize) { w.Rect.Width = Math.Clamp(m.X - w.Rect.X, 520, sw - w.Rect.X); w.Rect.Height = Math.Clamp(m.Y - w.Rect.Y, 320, sh - 52 - w.Rect.Y); }
Rectangle dr = new Rectangle(w.Rect.X, w.Rect.Y + (1f - w.Anim) * 12f, w.Rect.Width, w.Rect.Height);
bool isWeb = w.Id == "browser";
Raylib.DrawRectangleRec(dr, isWeb ? new Color(32, 33, 36, 248) : new Color(22, 28, 42, 246));
Raylib.DrawRectangleLinesEx(dr, 1.2f, w == top ? new Color(102, 178, 255, 225) : new Color(72, 84, 108, 165));
Raylib.DrawRectangle((int)dr.X + 1, (int)dr.Y + 1, (int)dr.Width - 2, 37, isWeb ? new Color(24, 25, 28, 255) : new Color(30, 38, 56, 255));
if (!isWeb) Raylib.DrawText(w.Title, (int)dr.X + 14, (int)dr.Y + 11, 16, Color.RayWhite);
else
{
float tx = dr.X + 10;
float tw = Math.Clamp((dr.Width - 140) / Math.Max(1, tabs.Count), 110, 200);
for (int t = 0; t < tabs.Count; t++)
{
WebTab bt = (WebTab)tabs[t]!;
Rectangle tr = new Rectangle(tx, dr.Y + 6, tw - 4, 32);
Raylib.DrawRectangleRounded(tr, 0.25f, 6, t == tabIdx ? new Color(53, 54, 58, 255) : new Color(34, 36, 40, 255));
Raylib.DrawCircleV(new Vector2(tr.X + 14, tr.Y + 16), 5f, new Color(66, 133, 244, 255));
Raylib.DrawText(Cut(bt.Title, 15), (int)tr.X + 25, (int)tr.Y + 9, 13, Color.RayWhite);
if (click && Raylib.CheckCollisionPointRec(m, tr)) { tabIdx = t; urlBox = bt.Home ? "https://example.com" : bt.Url; Play(sClick, sfx); }
tx += tw;
}
if (tabs.Count < 6) Btn(tx + 2, dr.Y + 8, 28, "+", m, click, () => { tabs.Add(new WebTab("New Tab", "bc://newtab", true)); tabIdx = tabs.Count - 1; urlBox = "https://example.com"; Play(sClick, sfx); });
}
Raylib.DrawRectangleRounded(maxB, 0.2f, 4, new Color(56, 66, 86, 235));
Raylib.DrawRectangleLines((int)maxB.X + 11, (int)maxB.Y + 7, 11, 11, Color.RayWhite);
Raylib.DrawRectangleRounded(clsB, 0.2f, 4, new Color(204, 64, 74, 245));
Raylib.DrawText("X", (int)clsB.X + 12, (int)clsB.Y + 6, 14, Color.RayWhite);
float bx = dr.X + 12;
float by = dr.Y + 44;
float bw = dr.Width - 24;
float bh = dr.Height - 54;
if (isWeb)
{
WebTab ct = (WebTab)tabs[tabIdx]!;
Raylib.DrawRectangle((int)dr.X + 1, (int)dr.Y + 38, (int)dr.Width - 2, 72, new Color(53, 54, 58, 255));
Btn(bx, by, 32, "<", m, click, () =>
{
if (ct.Back.Count > 0)
{
string prev = ct.Back[ct.Back.Count - 1]!.ToString()!;
ct.Back.RemoveAt(ct.Back.Count - 1);
ct.Fwd.Add(ct.Url);
urlBox = prev;
LoadWeb(ct, prev, false);
}
});
Btn(bx + 36, by, 32, ">", m, click, () =>
{
if (ct.Fwd.Count > 0)
{
string next = ct.Fwd[ct.Fwd.Count - 1]!.ToString()!;
ct.Fwd.RemoveAt(ct.Fwd.Count - 1);
ct.Back.Add(ct.Url);
urlBox = next;
LoadWeb(ct, next, false);
}
});
Btn(bx + 72, by, 32, "R", m, click, () => { if (!ct.Home) LoadWeb(ct, ct.Url, false); });
Btn(bx + 108, by, 32, "H", m, click, () => { ct.Home = true; ct.Title = "New Tab"; });
Rectangle omni = new Rectangle(bx + 148, by, Math.Max(140, bw - 392), 28);
Raylib.DrawRectangleRounded(omni, 0.45f, 8, new Color(32, 33, 36, 255));
if (click) urlFocus = Raylib.CheckCollisionPointRec(m, omni);
string cur = urlFocus && w == top && ((int)(clock * 2f) % 2 == 0) ? "|" : "";
Raylib.DrawText(CutStart(urlBox, 64) + cur, (int)omni.X + 12, (int)omni.Y + 7, 14, Color.RayWhite);
float rx = omni.X + omni.Width + 6;
Btn(rx, by, 48, "Go", m, click, () => { urlBox = FixUrl(urlBox); LoadWeb(ct, urlBox, true); Play(sClick, sfx); });
Btn(rx + 52, by, 86, "Download", m, click, () => { urlBox = FixUrl(urlBox); Download(urlBox, dlDir, dls, out toast); toastTimer = 3f; Play(sDone, sfx); });
Btn(rx + 142, by, 92, "Real Chrome", m, click, () => { OpenChrome(FixUrl(urlBox)); Play(sOpen, sfx); });
if (w == top && urlFocus)
{
urlBox = TypeText(urlBox, 160);
if (Raylib.IsKeyPressed(KeyboardKey.Enter)) { urlBox = FixUrl(urlBox); LoadWeb(ct, urlBox, true); }
}
var bms = "Example|Wikipedia|GitHub|RFC|Downloads".Split('|');
var bmu = "https://example.com|wikipedia.org|https://github.com|ietf.org|dl".Split('|');
for (int b = 0; b < bms.Length; b++)
{
int bi = b;
Btn(bx + b * 106, by + 34, 100, bms.GetValue(b)!.ToString()!, m, click, () =>
{
string u = bmu.GetValue(bi)!.ToString()!;
if (u == "dl") Focus(wins, "downloads");
else { urlBox = u; LoadWeb(ct, u, true); }
Play(sClick, sfx);
});
}
Rectangle page = new Rectangle(dr.X + 1, dr.Y + 110, dr.Width - 2, dr.Height - 111);
Raylib.DrawRectangleRec(page, new Color(41, 42, 45, 255));
if (ct.Home)
{
float pcx = page.X + page.Width * 0.5f;
float pcy = page.Y + page.Height * 0.36f;
Raylib.DrawText("BC Chrome", (int)pcx - 108, (int)pcy - 40, 42, Color.RayWhite);
Btn(pcx - 160, pcy + 26, 150, "Open Example", m, click, () => { urlBox = "https://example.com"; LoadWeb(ct, urlBox, true); });
Btn(pcx + 10, pcy + 26, 150, "Download RFC", m, click, () => { Download("ietf.org", dlDir, dls, out toast); toastTimer = 3f; Focus(wins, "downloads"); });
}
else
{
Raylib.DrawText(Cut(ct.Status, 100), (int)page.X + 20, (int)page.Y + 14, 14, new Color(138, 208, 255, 255));
lock (ct.Lines)
{
int maxL = Math.Max(4, (int)((page.Height - 50) / 21));
for (int n = 0; n < Math.Min(maxL, ct.Lines.Count); n++)
{
Raylib.DrawText(Cut(ct.Lines[n]!.ToString()!, 115), (int)page.X + 20, (int)page.Y + 42 + n * 21, 15, new Color(232, 236, 242, 255));
}
}
}
}
else if (w.Id == "files")
{
for (int t = 0; t < expTabs.Length; t++)
{
int ti = t;
Btn(bx + t * 106, by, 100, expTabs.GetValue(t)!.ToString()!, m, click, () =>
{
expTab = ti;
if (ti == 0) curDir = rootDir;
if (ti == 1) curDir = dlDir;
if (ti == 2) curDir = sysDir;
entries = LoadDir(curDir);
Play(sClick, sfx);
});
}
if (expTab < 3)
{
float fy = by + 34;
Btn(bx, fy, 46, "Up", m, click, () => { var p = Directory.GetParent(curDir); if (p != null) { curDir = p.FullName; entries = LoadDir(curDir); } });
Btn(bx + 52, fy, 80, "+ Folder", m, click, () => { Directory.CreateDirectory(Path.Combine(curDir, "Folder_" + counter++)); entries = LoadDir(curDir); Play(sDone, sfx); });
Btn(bx + 138, fy, 68, "+ File", m, click, () => { File.WriteAllText(Path.Combine(curDir, "note_" + counter++ + ".txt"), "BC Engine\n" + DateTime.Now); entries = LoadDir(curDir); Play(sDone, sfx); });
Btn(bx + 212, fy, 70, "Refresh", m, click, () => { entries = LoadDir(curDir); });
Raylib.DrawText(CutStart(curDir, 56), (int)bx + 292, (int)fy + 7, 14, new Color(176, 206, 244, 255));
int maxR = Math.Max(1, (int)((bh - 74) / 26));
for (int r = 0; r < Math.Min(maxR, entries.Count); r++)
{
string item = entries[r]!.ToString()!;
bool isDir = item.StartsWith("[DIR] ");
string name = item.Substring(6);
Rectangle row = new Rectangle(bx, fy + 36 + r * 26, bw, 24);
bool hov = Raylib.CheckCollisionPointRec(m, row);
if (hov) Raylib.DrawRectangleRounded(row, 0.2f, 4, new Color(62, 92, 142, 175));
Raylib.DrawText((isDir ? "[D] " : "[F] ") + Cut(name, 62), (int)row.X + 8, (int)row.Y + 5, 14, isDir ? new Color(250, 212, 108, 255) : Color.RayWhite);
if (hov && click)
{
string full = Path.Combine(curDir, name);
if (isDir && Directory.Exists(full)) { curDir = full; entries = LoadDir(curDir); break; }
if (!isDir && File.Exists(full)) { LoadPreview(full, out prevTitle, prevLines); expTab = 3; break; }
}
}
}
else
{
Raylib.DrawText(prevTitle, (int)bx, (int)by + 38, 15, new Color(138, 208, 255, 255));
for (int p = 0; p < Math.Min(22, prevLines.Count); p++)
{
Raylib.DrawText(Cut(prevLines[p]!.ToString()!, 96), (int)bx, (int)by + 66 + p * 20, 14, Color.RayWhite);
}
}
}
else if (w.Id == "downloads")
{
Btn(bx, by, 148, "+ Download RFC", m, click, () => { Download("ietf.org", dlDir, dls, out toast); toastTimer = 3f; Play(sDone, sfx); });
Btn(bx + 156, by, 148, "+ Download Site", m, click, () => { Download("https://example.com", dlDir, dls, out toast); toastTimer = 3f; Play(sDone, sfx); });
for (int d = 0; d < Math.Min(8, dls.Count); d++)
{
DlItem it = (DlItem)dls[dls.Count - 1 - d]!;
Rectangle card = new Rectangle(bx, by + 44 + d * 52, bw, 44);
Raylib.DrawRectangleRounded(card, 0.2f, 6, new Color(34, 44, 66, 235));
Raylib.DrawText(Cut(it.Name, 44) + "  |  " + it.Status + " (" + it.Bytes + " B)", (int)card.X + 12, (int)card.Y + 14, 14, it.Err ? new Color(255, 128, 128, 255) : Color.RayWhite);
}
}
else if (w.Id == "system")
{
Raylib.DrawText("BC Engine 11 Pro  |  Build 26100", (int)bx, (int)by + 8, 16, Color.RayWhite);
Raylib.DrawText("PC: " + Environment.MachineName + "  |  Cores: " + Environment.ProcessorCount + "  |  FPS: " + Raylib.GetFPS(), (int)bx, (int)by + 42, 15, new Color(190, 214, 248, 255));
Raylib.DrawText("RAM: " + (Environment.WorkingSet / (1024 * 1024)) + " MB  |  Screen: " + sw + "x" + sh, (int)bx, (int)by + 74, 15, new Color(190, 214, 248, 255));
Btn(bx, by + 116, 130, "Blue Bloom", m, click, () => { theme = 0; });
Btn(bx + 138, by + 116, 130, "Violet Bloom", m, click, () => { theme = 1; });
Btn(bx + 276, by + 116, 136, "Emerald Bloom", m, click, () => { theme = 2; });
Btn(bx + 420, by + 116, 110, "Toggle F11", m, click, () => { Raylib.ToggleFullscreen(); });
}
else if (w.Id == "console")
{
Raylib.DrawRectangle((int)bx, (int)by, (int)bw, (int)bh, new Color(10, 14, 22, 255));
int vis = Math.Max(1, (int)((bh - 36) / 20));
int st = Math.Max(0, termLines.Count - vis);
for (int l = st; l < termLines.Count; l++)
{
Raylib.DrawText(Cut(termLines[l]!.ToString()!, 98), (int)bx + 10, (int)by + 10 + (l - st) * 20, 14, new Color(136, 242, 166, 255));
}
if (w == top)
{
termInput = TypeText(termInput, 110);
if (Raylib.IsKeyPressed(KeyboardKey.Enter))
{
string cmd = termInput.Trim();
termInput = "";
termLines.Add("BC> " + cmd);
Exec(cmd, ref curDir, dlDir, ref entries, dls, termLines, wins, ref theme, ref stage, ref progress);
}
}
Raylib.DrawText("BC> " + termInput + (((int)(clock * 2f) % 2 == 0) ? "_" : ""), (int)bx + 10, (int)(by + bh - 24), 14, Color.RayWhite);
}
}
startAnim += ((startOpen ? 1f : 0f) - startAnim) * Math.Min(1f, dt * 15f);
if (startAnim > 0.03f)
{
float mx = (sw - 300) * 0.5f;
float my = sh - 310 + (1f - startAnim) * 16f;
Raylib.DrawRectangleRounded(new Rectangle(mx, my, 300, 250), 0.05f, 10, new Color(20, 28, 46, 248));
Btn(mx + 16, my + 18, 268, "BC Chrome", m, click, () => { Focus(wins, "browser"); startOpen = false; });
Btn(mx + 16, my + 54, 268, "BC Explorer", m, click, () => { Focus(wins, "files"); entries = LoadDir(curDir); startOpen = false; });
Btn(mx + 16, my + 90, 268, "BC Downloads", m, click, () => { Focus(wins, "downloads"); startOpen = false; });
Btn(mx + 16, my + 126, 268, "BC Terminal", m, click, () => { Focus(wins, "console"); startOpen = false; });
Btn(mx + 16, my + 162, 268, "BC System", m, click, () => { Focus(wins, "system"); startOpen = false; });
Btn(mx + 16, my + 198, 268, "Replay Setup", m, click, () => { stage = OsStage.Install; progress = 0f; startOpen = false; });
}
if (toastTimer > 0f && toast.Length > 0)
{
Raylib.DrawRectangleRounded(new Rectangle(sw - 320, sh - 96, 304, 34), 0.25f, 8, new Color(24, 34, 56, 242));
Raylib.DrawText(Cut(toast, 36), sw - 308, sh - 86, 14, Color.RayWhite);
}
Raylib.DrawRectangle(0, sh - 52, sw, 52, new Color(15, 21, 34, 238));
float dx = sw * 0.5f - 245;
Btn(dx, sh - 40, 46, "BC", m, click, () => { startOpen = !startOpen; Play(sClick, sfx); });
Btn(dx + 52, sh - 40, 74, "Chrome", m, click, () => { Focus(wins, "browser"); startOpen = false; });
Btn(dx + 132, sh - 40, 78, "Explorer", m, click, () => { Focus(wins, "files"); entries = LoadDir(curDir); startOpen = false; });
Btn(dx + 216, sh - 40, 90, "Downloads", m, click, () => { Focus(wins, "downloads"); startOpen = false; });
Btn(dx + 312, sh - 40, 78, "Terminal", m, click, () => { Focus(wins, "console"); startOpen = false; });
Btn(dx + 396, sh - 40, 70, "System", m, click, () => { Focus(wins, "system"); startOpen = false; });
Btn(dx + 472, sh - 40, 44, "F11", m, click, () => { Raylib.ToggleFullscreen(); });
Btn(sw - 138, sh - 40, 56, sfx ? "SFX" : "Mute", m, click, () => { sfx = !sfx; });
Raylib.DrawText(DateTime.Now.ToString("HH:mm"), sw - 68, sh - 33, 16, Color.RayWhite);
}
Raylib.EndDrawing();
}
Raylib.UnloadSound(sClick);
Raylib.UnloadSound(sOpen);
Raylib.UnloadSound(sDone);
Raylib.UnloadSound(sBoot);
Raylib.UnloadTexture(wall0);
Raylib.UnloadTexture(wall1);
Raylib.UnloadTexture(wall2);
Raylib.CloseAudioDevice();
Raylib.CloseWindow();
}
[DllImport("user32.dll")]
    static extern IntPtr SetParent(IntPtr hWndChild, IntPtr hWndNewParent);

    [DllImport("user32.dll")]
    static extern bool MoveWindow(IntPtr hWnd, int x, int y, int nWidth, int nHeight, bool bRepaint);

    static IntPtr EmbeddedBrowserHwnd = IntPtr.Zero;
    static Process? EmbeddedBrowserProc = null;

    static string FixUrl(string raw)
    {
        string s = raw.Trim();
        while (s.StartsWith("https://https://", StringComparison.OrdinalIgnoreCase)) s = s.Substring(8);
        while (s.StartsWith("http://http://", StringComparison.OrdinalIgnoreCase)) s = s.Substring(7);
        string startFile = Path.Combine(Directory.GetCurrentDirectory(), "BCSystem", "startpage.html");
        if (s.Length == 0 || s == "bc://newtab" || s == "https://example.com") return new Uri(startFile).AbsoluteUri;
        if (s.StartsWith("file://", StringComparison.OrdinalIgnoreCase)) return s;
        if (!s.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !s.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            if (s.Contains(" ") || !s.Contains(".")) return "https://google.com" + Uri.EscapeDataString(s);
            s = "https://" + s;
        }
        return s;
    }

    static unsafe Sound MakeTone(float freq, float sec, float amp)
{
int sr = 22050;
int n = Math.Max(1, (int)(sr * sec));
IntPtr mem = Marshal.AllocHGlobal(n * 2);
short* p = (short*)mem;
for (int i = 0; i < n; i++)
{
p[i] = (short)Math.Clamp(MathF.Sin(2f * MathF.PI * freq * (i / (float)sr)) * amp * (1f - i / (float)n) * 32767f, -32768f, 32767f);
}
Sound s = Raylib.LoadSoundFromWave(new Wave { FrameCount = (uint)n, SampleRate = (uint)sr, SampleSize = 16, Channels = 1, Data = p });
Marshal.FreeHGlobal(mem);
return s;
}
static unsafe Sound MakeChord(float f1, float f2, float f3, float sec, float amp)
{
int sr = 22050;
int n = Math.Max(1, (int)(sr * sec));
IntPtr mem = Marshal.AllocHGlobal(n * 2);
short* p = (short*)mem;
for (int i = 0; i < n; i++)
{
float t = i / (float)sr;
float w = (MathF.Sin(2f * MathF.PI * f1 * t) + MathF.Sin(2f * MathF.PI * f2 * t) + MathF.Sin(2f * MathF.PI * f3 * t)) / 3f;
p[i] = (short)Math.Clamp(w * amp * MathF.Sin(MathF.PI * i / n) * 32767f, -32768f, 32767f);
}
Sound s = Raylib.LoadSoundFromWave(new Wave { FrameCount = (uint)n, SampleRate = (uint)sr, SampleSize = 16, Channels = 1, Data = p });
Marshal.FreeHGlobal(mem);
return s;
}
static void Play(Sound s, bool on)
{
if (on) Raylib.PlaySound(s);
}
static Texture2D MakeWall(int w, int h, Color bg, Color a, Color b)
{
Image img = Raylib.GenImageColor(w, h, bg);
for (int y = 0; y < h; y++)
{
float ny = y / (float)h - 0.56f;
for (int x = 0; x < w; x++)
{
float nx = x / (float)w - 0.5f;
float d = MathF.Sqrt(nx * nx * 1.15f + (ny + MathF.Sin(nx * 5f) * 0.08f) * (ny + MathF.Sin(nx * 5f) * 0.08f) * 2.2f);
float p = Math.Clamp(1f - d * 1.9f, 0f, 1f);
float c = Math.Clamp(1f - d * 3.2f, 0f, 1f);
Raylib.ImageDrawPixel(ref img, x, y, new Color((byte)Math.Clamp(bg.R + a.R * p * 0.65f + b.R * c * 0.45f, 0, 255), (byte)Math.Clamp(bg.G + a.G * p * 0.65f + b.G * c * 0.45f, 0, 255), (byte)Math.Clamp(bg.B + a.B * p * 0.72f + b.B * c * 0.5f, 0, 255), (byte)255));
}
}
Texture2D tex = Raylib.LoadTextureFromImage(img);
Raylib.UnloadImage(img);
return tex;
}
static void DrawWall(Texture2D t, int sw, int sh)
{
Raylib.DrawTexturePro(t, new Rectangle(0, 0, t.Width, t.Height), new Rectangle(0, 0, sw, sh), Vector2.Zero, 0f, Color.White);
}
static void DrawLogo(float cx, float cy, float s, Color c)
{
float g = Math.Max(2f, s * 0.16f);
Raylib.DrawRectangleRounded(new Rectangle(cx - s - g * 0.5f, cy - s - g * 0.5f, s, s), 0.14f, 4, c);
Raylib.DrawRectangleRounded(new Rectangle(cx + g * 0.5f, cy - s - g * 0.5f, s, s), 0.14f, 4, c);
Raylib.DrawRectangleRounded(new Rectangle(cx - s - g * 0.5f, cy + g * 0.5f, s, s), 0.14f, 4, c);
Raylib.DrawRectangleRounded(new Rectangle(cx + g * 0.5f, cy + g * 0.5f, s, s), 0.14f, 4, c);
}
static void DrawIcon(float x, float y, string label, int k, Vector2 m, bool click, Action act)
{
Rectangle box = new Rectangle(x, y, 80, 76);
if (Raylib.CheckCollisionPointRec(m, box))
{
Raylib.DrawRectangleRounded(box, 0.16f, 6, new Color(255, 255, 255, 42));
if (click) act();
}
if (k == 1)
{
Raylib.DrawCircleV(new Vector2(x + 40, y + 28), 17f, new Color(234, 67, 53, 255));
Raylib.DrawCircleV(new Vector2(x + 40, y + 28), 11f, new Color(251, 188, 5, 255));
Raylib.DrawCircleV(new Vector2(x + 40, y + 28), 6f, new Color(66, 133, 244, 255));
}
else
{
Raylib.DrawRectangleRounded(new Rectangle(x + 21, y + 12, 38, 28), 0.2f, 4, k == 0 ? new Color(250, 206, 92, 255) : new Color(54, 112, 198, 255));
}
Raylib.DrawText(label, (int)x + 8, (int)y + 50, 13, Color.RayWhite);
}
static void Btn(float x, float y, float w, string label, Vector2 m, bool click, Action act)
{
Rectangle r = new Rectangle(x, y, w, 28);
bool h = Raylib.CheckCollisionPointRec(m, r);
Raylib.DrawRectangleRounded(r, 0.25f, 6, h ? new Color(72, 112, 174, 255) : new Color(42, 54, 78, 255));
Raylib.DrawText(label, (int)x + 8, (int)y + 7, 13, Color.RayWhite);
if (h && click) act();
}
static void Focus(ArrayList wins, string id)
{
for (int i = 0; i < wins.Count; i++)
{
WinBox w = (WinBox)wins[i]!;
if (w.Id == id) { w.Open = true; wins.RemoveAt(i); wins.Add(w); return; }
}
}
static ArrayList LoadDir(string dir)
{
ArrayList list = new ArrayList();
try
{
foreach (string d in Directory.GetDirectories(dir)) list.Add("[DIR] " + Path.GetFileName(d));
foreach (string f in Directory.GetFiles(dir)) list.Add("[FIL] " + Path.GetFileName(f));
}
catch (Exception ex) { list.Add("[FIL] " + ex.Message); }
return list;
}
static void LoadPreview(string path, out string title, ArrayList lines)
{
title = Path.GetFileName(path);
lines.Clear();
try
{
var raw = File.ReadAllLines(path);
for (int i = 0; i < Math.Min(40, raw.Length); i++) lines.Add(raw.GetValue(i)!.ToString()!);
}
catch (Exception ex) { lines.Add(ex.Message); }
}
static void LoadWeb(WebTab tab, string rawUrl, bool saveHist)
    {
        string url = FixUrl(rawUrl);
        if (saveHist && !tab.Home && tab.Url != url) { tab.Back.Add(tab.Url); tab.Fwd.Clear(); }
        tab.Home = false;
        tab.Url = url;
        tab.Title = url.StartsWith("file://") ? "BC Chrome" : url.Replace("https://", "").Replace("http://", "");
        tab.Loading = false;
        tab.Status = "Embedded Chromium: " + url;
        OpenChrome(url);
    }

    static void Download(string rawUrl, string dlDir, ArrayList dls, out string toast)
{
string url = FixUrl(rawUrl);
string name = "file_" + DateTime.Now.ToString("HHmmss") + ".html";
try
{
string seg = Path.GetFileName(new Uri(url).LocalPath);
if (!string.IsNullOrWhiteSpace(seg) && seg.Contains(".")) name = seg;
}
catch { }
string dest = Path.Combine(dlDir, name);
DlItem item = new DlItem(name);
dls.Add(item);
toast = "Downloading " + name;
Task.Run(async () =>
{
try
{
using Stream src = await Http.GetStreamAsync(url);
using FileStream dst = File.Create(dest);
await src.CopyToAsync(dst);
item.Bytes = dst.Length;
item.Done = true;
item.Status = "Completed";
}
catch (Exception ex) { item.Err = true; item.Status = ex.Message; }
});
}
static unsafe IntPtr GetHostHwnd()
    {
        return new IntPtr(Raylib.GetWindowHandle());
    }

    static void OpenChrome(string url)
    {
        string target = FixUrl(url);
        try
        {
            if (EmbeddedBrowserProc != null && !EmbeddedBrowserProc.HasExited)
            {
                EmbeddedBrowserProc.Kill();
                EmbeddedBrowserProc.Dispose();
                EmbeddedBrowserProc = null;
            }
        }
        catch { }

        string p1 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Google", "Chrome", "Application", "chrome.exe");
        string p2 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Google", "Chrome", "Application", "chrome.exe");
        string p3 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Google", "Chrome", "Application", "chrome.exe");
        string e1 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft", "Edge", "Application", "msedge.exe");
        string e2 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Microsoft", "Edge", "Application", "msedge.exe");
        string exe = File.Exists(p1) ? p1 : (File.Exists(p2) ? p2 : (File.Exists(p3) ? p3 : (File.Exists(e1) ? e1 : (File.Exists(e2) ? e2 : ""))));
        if (exe.Length == 0) return;

        string prof = Path.Combine(Directory.GetCurrentDirectory(), "BCSystem", "ChromeProfile");
        Directory.CreateDirectory(prof);
        IntPtr hostHwnd = GetHostHwnd();
        int bw = Math.Max(640, Raylib.GetScreenWidth() - 180);
        int bh = Math.Max(400, Raylib.GetScreenHeight() - 190);

        string args = "--app=\"" + target + "\" --user-data-dir=\"" + prof + "\" --no-first-run --disable-features=TranslateUI --window-size=" + bw + "," + bh;
        Process proc = Process.Start(new ProcessStartInfo { FileName = exe, Arguments = args, UseShellExecute = false })!;
        EmbeddedBrowserProc = proc;

        Task.Run(async () =>
        {
            for (int i = 0; i < 40; i++)
            {
                await Task.Delay(120);
                if (proc.HasExited) return;
                proc.Refresh();
                if (proc.MainWindowHandle != IntPtr.Zero)
                {
                    EmbeddedBrowserHwnd = proc.MainWindowHandle;
                    SetParent(EmbeddedBrowserHwnd, hostHwnd);
                    MoveWindow(EmbeddedBrowserHwnd, 122, 130, bw, bh, true);
                    return;
                }
            }
        });
    }

    static string TypeText(string s, int max)
{
int ch = Raylib.GetCharPressed();
while (ch > 0)
{
if (ch >= 32 && ch <= 126 && s.Length < max) s += (char)ch;
ch = Raylib.GetCharPressed();
}
if (Raylib.IsKeyPressed(KeyboardKey.Backspace) && s.Length > 0) s = s.Substring(0, s.Length - 1);
return s;
}
static void Exec(string cmd, ref string curDir, string dlDir, ref ArrayList entries, ArrayList dls, ArrayList lines, ArrayList wins, ref int theme, ref OsStage stage, ref float progress)
{
if (string.IsNullOrWhiteSpace(cmd)) return;
string lo = cmd.ToLowerInvariant();
if (lo == "help") lines.Add("ls, cd DIR, cd .., mkdir NAME, touch NAME, rm NAME, cat FILE, dl URL, chrome URL, f11, theme, reboot, clear");
else if (lo == "ls") { entries = LoadDir(curDir); for (int i = 0; i < Math.Min(12, entries.Count); i++) lines.Add("  " + entries[i]); }
else if (lo == "cd ..") { var p = Directory.GetParent(curDir); if (p != null) { curDir = p.FullName; entries = LoadDir(curDir); } }
else if (lo.StartsWith("cd ")) { string n = Path.Combine(curDir, cmd.Substring(3).Trim()); if (Directory.Exists(n)) { curDir = n; entries = LoadDir(curDir); } }
else if (lo.StartsWith("mkdir ")) { Directory.CreateDirectory(Path.Combine(curDir, cmd.Substring(6).Trim())); entries = LoadDir(curDir); }
else if (lo.StartsWith("touch ")) { File.WriteAllText(Path.Combine(curDir, cmd.Substring(6).Trim()), ""); entries = LoadDir(curDir); }
else if (lo.StartsWith("rm ")) { string p = Path.Combine(curDir, cmd.Substring(3).Trim()); if (File.Exists(p)) File.Delete(p); else if (Directory.Exists(p)) Directory.Delete(p, true); entries = LoadDir(curDir); }
else if (lo.StartsWith("cat ")) { string p = Path.Combine(curDir, cmd.Substring(4).Trim()); if (File.Exists(p)) lines.Add(Cut(File.ReadAllText(p).Replace("\n", " "), 95)); }
else if (lo.StartsWith("dl ")) { Download(cmd.Substring(3).Trim(), dlDir, dls, out string msg); lines.Add(msg); Focus(wins, "downloads"); }
else if (lo.StartsWith("chrome ")) { OpenChrome(FixUrl(cmd.Substring(7).Trim())); }
else if (lo == "f11") Raylib.ToggleFullscreen();
else if (lo == "theme") theme = (theme + 1) % 3;
else if (lo == "reboot") { stage = OsStage.Install; progress = 0f; }
else if (lo == "ip") { try { lines.Add("BC IP: " + Http.GetStringAsync("https://ipify.org").GetAwaiter().GetResult().Trim()); } catch (Exception ex) { lines.Add("IP error: " + ex.Message); } }
        else if (lo == "clear") lines.Clear();
else lines.Add("Unknown: " + cmd);
}
static string Cut(string s, int n) => s.Length <= n ? s : s.Substring(0, Math.Max(0, n - 3)) + "...";
static string CutStart(string s, int n) => s.Length <= n ? s : "..." + s.Substring(s.Length - Math.Max(1, n - 3));
}
