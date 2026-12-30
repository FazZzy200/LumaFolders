using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using F = System.Windows.Forms;
using Path = System.IO.Path;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;

[ComVisible(true), Guid("00000001-0000-0000-C000-000000000046"),
 InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface LFactory
{
    [PreserveSig]
    int CreateInstance(IntPtr outer, ref Guid iid, out IntPtr obj);
    [PreserveSig]
    int LockServer(int yes);
}
[ComVisible(true), Guid("00000122-0000-0000-C000-000000000046"),
 InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface LDrop
{
    [PreserveSig]
    int DragEnter([MarshalAs(UnmanagedType.Interface)] System.Runtime.InteropServices.ComTypes.IDataObject d,
                  int keys, long pt, ref int effect);
    [PreserveSig]
    int DragOver(int keys, long pt, ref int effect);
    [PreserveSig]
    int DragLeave();
    [PreserveSig]
    int Drop([MarshalAs(UnmanagedType.Interface)] System.Runtime.InteropServices.ComTypes.IDataObject d,
             int keys, long pt, ref int effect);
}
[ComImport, Guid("b63ea76d-1f85-456f-a19c-48159efa858b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface ShellItems
{
    void Bind();
    void Props();
    void Desc();
    void Attributes();
    void GetCount(out uint n);
    void GetItemAt(uint i, [MarshalAs(UnmanagedType.Interface)] out ShellEntry entry);
}
[ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface ShellEntry
{
    void Bind();
    void Parent();
    void GetDisplayName(uint sigdn, [MarshalAs(UnmanagedType.LPWStr)] out string path);
}
[ComVisible(true), ClassInterface(ClassInterfaceType.None)]
public class Verb : LFactory, LDrop
{
    public static Action<string[]> OnFiles;
    [DllImport("ole32.dll")]
    static extern int CoRegisterClassObject(ref Guid id, [MarshalAs(UnmanagedType.IUnknown)] object o,
                                            uint ctx, uint flags, out uint reg);
    [DllImport("ole32.dll")]
    static extern int CoRevokeClassObject(uint reg);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern uint DragQueryFile(IntPtr h, uint i, System.Text.StringBuilder buf, int n);
    static uint cookie;
    public static void Register()
    {
        Guid g = new Guid("7A472908-6F5E-4426-8D47-2746C7306BBC");
        int r = CoRegisterClassObject(ref g, new Verb(), 4, 1, out cookie);
        if (r != 0)
            File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "verb.log"), r.ToString());
    }
    public static void Stop()
    {
        if (cookie != 0)
            CoRevokeClassObject(cookie);
    }
    public int CreateInstance(IntPtr outer, ref Guid iid, out IntPtr obj)
    {
        var u = Marshal.GetIUnknownForObject(new Verb());
        try
        {
            return Marshal.QueryInterface(u, ref iid, out obj);
        }
        finally
        {
            Marshal.Release(u);
        }
    }
    public int LockServer(int yes)
    {
        return 0;
    }
    public int DragEnter(System.Runtime.InteropServices.ComTypes.IDataObject d, int k, long p, ref int e)
    {
        e = 1;
        return 0;
    }
    public int DragOver(int k, long p, ref int e)
    {
        e = 1;
        return 0;
    }
    public int DragLeave()
    {
        return 0;
    }
    [DllImport("ole32.dll")]
    static extern void ReleaseStgMedium(ref System.Runtime.InteropServices.ComTypes.STGMEDIUM m);
    [DllImport("shell32.dll", PreserveSig = false)]
    static extern void SHCreateShellItemArrayFromDataObject(
        [MarshalAs(UnmanagedType.Interface)] System.Runtime.InteropServices.ComTypes.IDataObject data,
        ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out ShellItems list);
    static string[] Paths(System.Runtime.InteropServices.ComTypes.IDataObject d)
    {
        Guid iid = typeof(ShellItems).GUID;
        ShellItems list;
        SHCreateShellItemArrayFromDataObject(d, ref iid, out list);
        uint count;
        list.GetCount(out count);
        if (count == 0)
            throw new IOException("Пустое выделение");
        var files = new List<string>();
        for (uint i = 0; i < count; i++)
        {
            ShellEntry entry;
            list.GetItemAt(i, out entry);
            string path;
            entry.GetDisplayName(0x80058000u, out path);
            files.Add(path);
        }
        return files.ToArray();
    }
    public int Drop(System.Runtime.InteropServices.ComTypes.IDataObject d, int k, long p, ref int e)
    {
        try
        {
            try
            {
                string[] paths = Paths(d);
                OnFiles(paths);
                e = 1;
                return 0;
            }
            catch (Exception)
            {
            }
            var fmt = new System.Runtime.InteropServices.ComTypes.FORMATETC {
                cfFormat = 15, dwAspect = System.Runtime.InteropServices.ComTypes.DVASPECT.DVASPECT_CONTENT,
                lindex = -1, tymed = System.Runtime.InteropServices.ComTypes.TYMED.TYMED_HGLOBAL
            };
            System.Runtime.InteropServices.ComTypes.STGMEDIUM m;
            d.GetData(ref fmt, out m);
            var files = new List<string>();
            try
            {
                uint count = DragQueryFile(m.unionmember, uint.MaxValue, null, 0);
                for (uint i = 0; i < count; i++)
                {
                    var b = new System.Text.StringBuilder(32768);
                    if (DragQueryFile(m.unionmember, i, b, b.Capacity) > 0)
                        files.Add(b.ToString());
                }
            }
            finally
            {
                ReleaseStgMedium(ref m);
            }
            OnFiles(files.ToArray());
            e = 1;
            return 0;
        }
        catch (Exception x)
        {
            File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "verb.log"), x.ToString());
            OnFiles(new string[0]);
            e = 0;
            return 0;
        }
    }
}

class Luma : Window
{

    readonly Dictionary<string, Point> coords = new Dictionary<string, Point>();
    readonly Dictionary<string, Window> floats = new Dictionary<string, Window>();
    string expanded = "";
    bool ready = false, queued = false;
    static string commonDesk = Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);
    static bool Same(string a, string b)
    {
        return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }
    static bool OnDesk(string p)
    {
        return Same(Path.GetDirectoryName(p), desktop) || Same(Path.GetDirectoryName(p), commonDesk);
    }
    static string Free(string dir, string name)
    {
        string to = Path.Combine(dir, name);
        for (int i = 2; Exists(to); i++)
            to = Path.Combine(dir, Path.GetFileNameWithoutExtension(name) + " (" + i + ")" +
                                       Path.GetExtension(name));
        return to;
    }
    void RefreshIcons()
    {
        try
        {
            dynamic s = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
            object loc = 0, empty = null;
            int h = 0;
            dynamic d = s.Windows().FindWindowSW(ref loc, ref empty, 8, out h, 1);
            d.Refresh();
        }
        catch
        {
            SHChangeNotify(0x1000, 5, desktop, IntPtr.Zero);
        }
    }
    void Put(int id)
    {
        if (coords.ContainsKey(ids[id]))
            return;
        var area = F.Screen.PrimaryScreen.WorkingArea;
        for (int y = 10; y < area.Height - 193; y += 207)
            for (int x = 86; x < area.Width - 230; x += 244)
            {
                var r = new Rect(x, y, 230, 193);
                if (y > area.Height - 630 && x < 400)
                    continue;
                if (!coords.Values.Any(p => r.IntersectsWith(new Rect(p.X, p.Y, 230, 193))))
                {
                    coords[ids[id]] = new Point(x, y);
                    return;
                }
            }
        coords[ids[id]] = new Point(90, 10);
    }
    void QueueTiles()
    {
        if (!ready || closing || queued)
            return;
        queued = true;
        Dispatcher.BeginInvoke(new Action(() =>
                                          {
                                              queued = false;
                                              if (!closing)
                                                  SyncTiles();
                                          }));
    }
    void SyncTiles()
    {
        foreach (var key in floats.Keys.ToArray())
            if (!ids.Contains(key) || !coords.ContainsKey(key))
            {
                floats[key].Close();
                floats.Remove(key);
            }
        foreach (string key in coords.Keys.ToArray())
        {
            int id = ids.IndexOf(key);
            if (id < 0)
                continue;
            Window w;
            if (!floats.TryGetValue(key, out w))
            {
                w = new Window { WindowStyle = WindowStyle.None,
                                 AllowsTransparency = true,
                                 Background = Brushes.Transparent,
                                 ResizeMode = ResizeMode.NoResize,
                                 ShowInTaskbar = false,
                                 ShowActivated = false,
                                 UseLayoutRounding = true,
                                 FontFamily = FontFamily };
                floats.Add(key, w);
                w.Deactivated += (o, e) =>
                {
                    if (!moving && !closing)
                        Lower(w);
                };
                w.PreviewKeyDown += (o, e) =>
                {
                    if (e.Key == Key.Escape)
                    {
                        expanded = "";
                        QueueTiles();
                    }
                };
                w.Closing += (o, e) =>
                {
                    if (!closing && coords.ContainsKey(key) && ids.Contains(key))
                    {
                        e.Cancel = true;
                        coords.Remove(key);
                        Save();
                    }
                };
            }
            bool big = expanded == key;
            w.Title = "Luma · " + titles[id];
            w.Width = big ? 392 : 230;
            w.Height = big ? 404 : 193;
            var pos = coords[key];
            var monitor =
                F.Screen.FromPoint(new System.Drawing.Point((int)pos.X + 32, (int)pos.Y + 32)).WorkingArea;
            w.Left = Math.Max(monitor.Left, Math.Min(pos.X, monitor.Right - w.Width));
            w.Top = Math.Max(monitor.Top, Math.Min(pos.Y, monitor.Bottom - w.Height));
            var surface =
                new Border { CornerRadius = new CornerRadius(25), BorderBrush = B(accents[id], .64),
                             BorderThickness = new Thickness(1),
                             Background = new LinearGradientBrush(C(themes[theme]), C("#0C101A"), 75),
                             ContextMenu = Options(id) };
            var glow = new Border { CornerRadius = new CornerRadius(24), Background = Glass(id, false),
                                    Padding = new Thickness(12, 9, 12, 10) };
            var layout = new DockPanel();
            glow.Child = layout;
            surface.Child = glow;
            var head = new DockPanel { Height = 34, Background = Brushes.Transparent,
                                       Margin = new Thickness(2, 0, 1, 6) };
            DockPanel.SetDock(head, Dock.Top);
            layout.Children.Add(head);
            var glyph = Glyph(symbols[id], 17, accents[id]);
            glyph.Margin = new Thickness(1, 0, 9, 0);
            head.Children.Add(glyph);
            var expand = Button(Glyph(big ? "\uE70E" : "\uE70D", 14),
                                () =>
                                {
                                    expanded = big ? "" : key;
                                    QueueTiles();
                                },
                                big ? "Свернуть" : "Открыть папку");
            expand.Width = 30;
            expand.Height = 30;
            DockPanel.SetDock(expand, Dock.Right);
            head.Children.Add(expand);
            if (counts)
            {
                var count = T(items[id].Count.ToString(), 12, accents[id], true);
                count.Margin = new Thickness(5, 0, 10, 0);
                DockPanel.SetDock(count, Dock.Right);
                head.Children.Add(count);
            }
            head.Children.Add(T(titles[id], 16, "#FFFFFF", true));
            head.Cursor = Cursors.SizeAll;
            head.ToolTip = "Перетащите на другую плитку, чтобы поменять местами. Shift — объединить";
            head.MouseLeftButtonDown += (o, e) =>
            {
                if (moving)
                    return;
                double x = w.Left, y = w.Top;
                moving = true;
                try
                {
                    w.DragMove();
                }
                catch (InvalidOperationException)
                {
                }
                finally
                {
                    moving = false;
                }
                if (Math.Abs(w.Left - x) + Math.Abs(w.Top - y) < 4)
                {
                    expanded = big ? "" : key;
                    QueueTiles();
                    return;
                }
                var center = new Point(w.Left + w.Width / 2, w.Top + w.Height / 2);
                foreach (var kv in floats.ToArray())
                    if (kv.Key != key &&
                        new Rect(kv.Value.Left, kv.Value.Top, kv.Value.Width, kv.Value.Height)
                            .Contains(center))
                    {
                        expanded = "";
                        int dest = ids.IndexOf(kv.Key);
                        if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0)
                            Merge(id, dest);
                        else
                            Exchange(id, dest, true);
                        return;
                    }
                coords[key] = new Point(Math.Round(w.Left), Math.Round(w.Top));
                Save();
                Lower(w);
            };
            if (big)
                layout.Children.Add(Inside(id));
            else
            {
                var cells = new UniformGrid { Columns = 3, Rows = 2 };
                foreach (string path in items[id].Take(6))
                {
                    string p = path;
                    var cell = Button(Picture(p, 39), () => Open(p), Display(p));
                    cell.CornerRadius = new CornerRadius(15);
                    cell.Margin = new Thickness(3);
                    AttachDrag(cell, p, id);
                    cells.Children.Add(cell);
                }
                if (items[id].Count == 0)
                {
                    var hint = T("Перетащите сюда\nярлыки", 15, "#DFE6FF", true);
                    hint.HorizontalAlignment = HorizontalAlignment.Center;
                    hint.TextAlignment = TextAlignment.Center;
                    layout.Children.Add(hint);
                }
                else
                    layout.Children.Add(cells);
            }
            DropOn(surface, id);
            w.Content = surface;
            if (!w.IsVisible)
                w.Show();
            Lower(w);
        }
    }
    static void Lower(Window w)
    {
        var h = new WindowInteropHelper(w).Handle;
        if (h != IntPtr.Zero)
            SetWindowPos(h, new IntPtr(1), 0, 0, 0, 0, 0x13);
    }
    void ReturnOne(string p, int id)
    {
        if (!Exists(p))
        {
            items[id].Remove(p);
            return;
        }
        if (!OnDesk(p))
        {
            if (IsLink(p) && p.StartsWith(library + "\\", StringComparison.OrdinalIgnoreCase))
            {
                File.Move(p, Free(desktop, Path.GetFileName(p)));
            }
            else if (IsLink(p))
            {
                File.Copy(p, Free(desktop, Path.GetFileName(p)));
            }
            else
            {
                dynamic ws = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                dynamic link = ws.CreateShortcut(Free(desktop, Path.GetFileName(p) + ".lnk"));
                link.TargetPath = p;
                link.Save();
            }
        }
        items[id].Remove(p);
    }
    void ReturnAndSave(string path, int id)
    {
        try
        {
            ReturnOne(path, id);
            Save();
            Render(page);
            RefreshIcons();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Не удалось вернуть ярлык");
        }
    }
    void DeleteFolder(int id)
    {
        if (items[id].Count > 0 &&
            MessageBox.Show("Удалить папку «" + titles[id] +
                                ("» и вернуть ярлыки на рабочий стол?\n\nДля файлов и проектов будут " +
                                 "созданы ярлыки. Сами файлы останутся на месте."),
                            "Удалить папку", MessageBoxButton.YesNo, MessageBoxImage.Question,
                            MessageBoxResult.No) != MessageBoxResult.Yes)
            return;
        try
        {
            foreach (string p in items[id].ToArray())
                ReturnOne(p, id);
            expanded = "";
            RemoveGroup(id);
            RefreshIcons();
        }
        catch (Exception ex)
        {
            Save();
            Render(-1);
            RefreshIcons();
            MessageBox.Show("Не все ярлыки удалось вернуть. Папка сохранена.\n" + ex.Message, "Мои папки");
        }
    }
    void ImportOne(string path, int id)
    {
        if (!Exists(path))
            return;
        if (IsLink(path) && OnDesk(path))
        {
            string dir = Path.Combine(library, "Ярлыки", ids[id]);
            Directory.CreateDirectory(dir);
            string stored = Free(dir, Path.GetFileName(path));
            try
            {
                File.Move(path, stored);
            }
            catch (Exception e)
            {
                MessageBox.Show(e.Message, "Ярлык оставлен на рабочем столе");
                return;
            }
            foreach (var list in items)
                list.RemoveAll(s => Same(s, path));
            path = stored;
        }
        AddPath(path, id);
    }
    [DllImport("user32.dll")]
    static extern IntPtr WindowFromPoint(System.Drawing.Point p);
    [DllImport("user32.dll")]
    static extern IntPtr GetParent(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int GetClassName(IntPtr h, System.Text.StringBuilder buf, int n);
    static bool DesktopBelow()
    {
        var win = WindowFromPoint(F.Cursor.Position);
        var b = new System.Text.StringBuilder(260);
        for (int j = 0; j < 5 && win != IntPtr.Zero; j++)
        {
            GetClassName(win, b, 260);
            if (b.ToString() == "Progman" || b.ToString() == "WorkerW")
                return true;
            win = GetParent(win);
        }
        return false;
    }
    void AttachDrag(Border cell, string p, int id)
    {
        cell.AllowDrop = true;
        var stroke = cell.BorderBrush;
        var thickness = cell.BorderThickness;
        cell.DragOver += (o, e) =>
        {
            if (e.Data.GetDataPresent("LumaEntry"))
            {
                cell.BorderBrush = B(accents[id], 1);
                cell.Background = B(accents[id], .33);
            }
        };
        cell.DragLeave += (o, e) =>
        {
            cell.BorderBrush = stroke;
            cell.BorderThickness = thickness;
            cell.Background = B("#FFFFFF", .055);
        };
        cell.Drop += (o, e) =>
        {
            cell.BorderBrush = stroke;
            cell.BorderThickness = thickness;
            cell.Background = B("#FFFFFF", .055);
            if (e.Data.GetDataPresent("LumaEntry") &&
                SwapEntries(id, e.Data.GetData("LumaEntry") as string, p))
            {
                e.Effects = DragDropEffects.Copy;
                e.Handled = true;
            }
        };
        Point anchor = new Point();
        bool armed = false;
        cell.PreviewMouseLeftButtonDown += (o, e) =>
        {
            anchor = e.GetPosition(cell);
            armed = cell.CaptureMouse();
        };
        cell.LostMouseCapture += (o, e) => armed = false;
        cell.PreviewMouseLeftButtonUp += (o, e) =>
        {
            armed = false;
            cell.ReleaseMouseCapture();
        };
        cell.MouseMove += (o, e) =>
        {
            if (moving || !armed || e.LeftButton != MouseButtonState.Pressed ||
                (e.GetPosition(cell) - anchor).Length < 6)
                return;
            armed = false;
            cell.ReleaseMouseCapture();
            moving = true;
            bool back = false;
            var ghost =
                new Popup { AllowsTransparency = true, IsHitTestVisible = false, StaysOpen = true,
                            Placement = PlacementMode.AbsolutePoint,
                            Child = new Border { Child = Picture(p, 40), Margin = new Thickness(4),
                                                 Width = 57, Height = 57, BorderBrush = B(accents[id], .9),
                                                 BorderThickness = new Thickness(1),
                                                 CornerRadius = new CornerRadius(15),
                                                 Background = B(themes[theme], .94) } };
            var matrix = PresentationSource.FromVisual(cell).CompositionTarget.TransformFromDevice;
            Action follow = () =>
            {
                var cur = F.Cursor.Position;
                ghost.HorizontalOffset = cur.X * matrix.M11 + 10;
                ghost.VerticalOffset = cur.Y * matrix.M22 + 10;
            };
            follow();
            ghost.IsOpen = true;
            cell.Opacity = .3;
            QueryContinueDragEventHandler query = (s, q) =>
            {
                if (!q.EscapePressed && (q.KeyStates & DragDropKeyStates.LeftMouseButton) == 0 &&
                    DesktopBelow())
                {
                    back = true;
                    q.Action = DragAction.Cancel;
                    q.Handled = true;
                }
            };
            GiveFeedbackEventHandler feedback = (s, f) =>
            {
                follow();
                if (f.Effects == DragDropEffects.None && DesktopBelow())
                {
                    f.UseDefaultCursors = false;
                    Mouse.SetCursor(Cursors.Arrow);
                    f.Handled = true;
                }
            };
            cell.QueryContinueDrag += query;
            cell.GiveFeedback += feedback;
            try
            {
                DragDrop.DoDragDrop(cell, new DataObject("LumaEntry", p), DragDropEffects.Copy);
            }
            finally
            {
                ghost.IsOpen = false;
                cell.Opacity = 1;
                moving = false;
                cell.QueryContinueDrag -= query;
                cell.GiveFeedback -= feedback;
                Mouse.SetCursor(Cursors.Arrow);
            }
            if (back && id < items.Length && items[id].Contains(p))
                ReturnAndSave(p, id);
        };
    }

    List<string> ids = new List<string>(), pins = new List<string>();
    string[] pending = new string[0];
    string location = "";
    string Exe
    {
        get {
            return Path.Combine(root, "Luma.exe");
        }
    }
    static bool IsLink(string path)
    {
        return new[] { ".lnk", ".url" }.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);
    }
    void Front()
    {
        Show();
        ShowWindow(handle, 4);
        Activate();
        Topmost = true;
        Topmost = false;
        Activate();
    }
    void Selection(string[] files)
    {
        var list = files.Where(p => File.Exists(p) && IsLink(p) && PinId(p) < 0)
                       .Distinct(StringComparer.OrdinalIgnoreCase)
                       .ToArray();
        if (list.Length == 0)
        {
            MessageBox.Show("Не удалось получить ярлыки. Выделите ярлыки .lnk или .url и повторите попытку.",
                            "Мои папки");
            return;
        }
        if (list.Length != files.Length)
        {
            MessageBox.Show(
                "Выберите только ярлыки .lnk или .url. Папки Luma можно объединить перетаскиванием.",
                "Мои папки");
            return;
        }
        string common = Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);
        var dirs = list.Select(Path.GetDirectoryName).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        location = dirs.Length == 1 && !dirs[0].Equals(common, StringComparison.OrdinalIgnoreCase) ? dirs[0]
                                                                                                   : desktop;
        pending = list;
        edit = -1;
        Front();
        Render(-3);
    }
    int PinId(string path)
    {
        if (!path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) || !File.Exists(path))
            return -1;
        try
        {
            dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic l = sh.CreateShortcut(path);
            if (!string.Equals((string)l.TargetPath, Exe, StringComparison.OrdinalIgnoreCase))
                return -1;
            string arg = l.Arguments;
            return arg.StartsWith("--open ") ? ids.IndexOf(arg.Substring(7)) : -1;
        }
        catch
        {
            return -1;
        }
    }
    void DrawIcon(int id, string file)
    {
        var grid = new UniformGrid { Rows = 2, Columns = 2, Margin = new Thickness(24) };
        foreach (var p in items[id].Take(4))
            grid.Children.Add(Picture(p, 88));
        if (items[id].Count == 0)
        {
            var mark = Glyph(symbols[id], 114);
            mark.TextAlignment = TextAlignment.Center;
            grid.Rows = 1;
            grid.Columns = 1;
            grid.Children.Add(mark);
        }
        var visual = new Border { Width = 256,
                                  Height = 256,
                                  Background = new LinearGradientBrush(C(accents[id]), C("#222D4B"), 65),
                                  CornerRadius = new CornerRadius(57),
                                  BorderThickness = new Thickness(5),
                                  BorderBrush = B("#FFFFFF", .48),
                                  Child = grid };
        visual.Measure(new Size(256, 256));
        visual.Arrange(new Rect(0, 0, 256, 256));
        visual.UpdateLayout();
        var bmp = new RenderTargetBitmap(256, 256, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(visual);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using (var ms = new MemoryStream())
        {
            enc.Save(ms);
            using (var bw = new BinaryWriter(File.Create(file)))
            {
                bw.Write(new byte[] { 0, 0, 1, 0, 1, 0, 0, 0, 0, 0, 1, 0, 32, 0 });
                bw.Write((int)ms.Length);
                bw.Write(22);
                bw.Write(ms.ToArray());
            }
        }
    }
    void Pin(int id, string folder)
    {
        string safe =
            new string(titles[id].Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c).ToArray())
                .Trim(' ', '.');
        if (safe.Length == 0)
            safe = "Luma";
        var path = Path.Combine(folder, safe + ".lnk");
        for (int i = 2; Exists(path); i++)
            path = Path.Combine(folder, safe + " (" + i + ").lnk");
        string icon = Path.Combine(root, ids[id] + ".ico");
        DrawIcon(id, icon);
        dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic link = sh.CreateShortcut(path);
        link.TargetPath = Exe;
        link.WorkingDirectory = root;
        link.Arguments = "--open " + ids[id];
        link.IconLocation = icon + ",0";
        link.Description = "Папка Luma · " + titles[id];
        link.Save();
        pins[id] = path;
    }
    void UpdateIcon(int id)
    {
        if (string.IsNullOrEmpty(pins[id]) || PinId(pins[id]) != id)
            return;
        try
        {
            DrawIcon(id, Path.Combine(root, ids[id] + ".ico"));
            SHChangeNotify(0x2000, 5, pins[id], IntPtr.Zero);
        }
        catch
        {
        }
    }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern void SHChangeNotify(int what, uint flags, string path, IntPtr unused);
    bool Collect(int index)
    {
        if (pending.Length == 0)
        {
            Put(index);
            return true;
        }
        var changed = new Dictionary<string, string>();
        string store = Path.Combine(library, "Ярлыки", ids[index]);
        try
        {
            Directory.CreateDirectory(store);
            foreach (string p in pending)
            {
                if (!File.Exists(p))
                    throw new IOException("Ярлык уже перемещён: " + p);
                string to = Path.Combine(store, Path.GetFileName(p));
                if (p.StartsWith(library + "\\", StringComparison.OrdinalIgnoreCase))
                {
                    items[index].Add(p);
                    continue;
                }
                for (int j = 2; Exists(to); j++)
                    to = Path.Combine(store, Path.GetFileNameWithoutExtension(p) + " (" + j + ")" +
                                                 Path.GetExtension(p));
                File.Move(p, to);
                changed.Add(p, to);
                items[index].Add(to);
            }
            Put(index);
            RefreshIcons();
            foreach (var kv in changed)
                for (int j = 0; j < index; j++)
                    items[j].RemoveAll(p => string.Equals(p, kv.Key, StringComparison.OrdinalIgnoreCase));
            pending = new string[0];
            return true;
        }
        catch (Exception e)
        {
            foreach (var pair in changed)
                try
                {
                    if (!Exists(pair.Key))
                        File.Move(pair.Value, pair.Key);
                }
                catch
                {
                }
            items[index].Clear();
            MessageBox.Show("Не удалось собрать ярлыки. Проверьте доступ к папке.\n" + e.Message + "\n" +
                                store,
                            "Мои папки");
            return false;
        }
    }
    void Merge(int src, int dest)
    {
        if (src == dest || src < 0 || dest < 0 || src >= items.Length || dest >= items.Length)
            return;
        try
        {
            var srcLink = pins[src];
            if (PinId(srcLink) == src)
            {
                string archive = Path.Combine(root, "Объединённые");
                Directory.CreateDirectory(archive);
                File.Move(srcLink, Path.Combine(archive, Guid.NewGuid().ToString("N") + ".lnk"));
            }
        }
        catch (Exception e)
        {
            MessageBox.Show(e.Message, "Объединение");
            return;
        }
        foreach (var p in items[src])
            if (!items[dest].Contains(p, StringComparer.OrdinalIgnoreCase))
                items[dest].Add(p);
        items[src].Clear();
        pins[src] = "";
        int target = dest > src ? dest - 1 : dest;
        RemoveGroup(src);
        UpdateIcon(target);
        focusId = target;
        Render(-1);
    }
    void HandleOpen(string[] args)
    {
        if (args.Length < 2 || args[0] != "--open")
            return;
        int dest = ids.IndexOf(args[1]);
        if (dest < 0)
            return;
        if (args.Length == 3)
        {
            int src = PinId(args[2]);
            if (src >= 0)
            {
                pins[src] = args[2];
                Merge(src, dest);
                dest = ids.IndexOf(args[1]);
            }
        }
        Front();
        Render(dest);
    }
    static void Forward(string[] args)
    {
        if (args.Length < 2 || args[0] != "--open")
            return;
        var p = Path.Combine(root, "open-" + Guid.NewGuid().ToString("N"));
        File.WriteAllLines(p + ".tmp", args);
        File.Move(p + ".tmp", p + ".req");
    }
    void Listen()
    {
        var poll = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        poll.Tick += (o, e) =>
        {
            foreach (var p in Directory.GetFiles(root, "open-*.req"))
                try
                {
                    var args = File.ReadAllLines(p);
                    File.Delete(p);
                    HandleOpen(args);
                }
                catch (Exception err)
                {
                    File.WriteAllText(Path.Combine(root, "request.log"), err.Message);
                }
        };
        poll.Start();
    }

    static string library =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Luma Folders");
    string[] palette = { "#8F9CFF", "#52E1CB", "#FFBC75", "#C89AFF",
                         "#78C9FF", "#FF8CAC", "#B6E780", "#FFD666" };
    string[] marks = { "\uE7FC", "\uE8BD", "\uE90F", "\uE838", "\uE8F1", "\uE734", "\uE8D6", "\uE896" };
    bool counts = true, animations = true, stay = false;
    int edit = -1, focusId = -1;
    static bool Exists(string p)
    {
        return Directory.Exists(p) || File.Exists(p);
    }
    static string root = AppDomain.CurrentDomain.BaseDirectory,
                  desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
    static string config = Path.Combine(root, "groups.txt");
    static string[] titles = { "Лаунчеры", "Общение", "Инструменты", "Проекты", "Разное" };
    static string[] accents = { "#8F9CFF", "#52E1CB", "#FFBC75", "#C89AFF", "#78C9FF" };
    static string[] themes = { "#242D4A", "#123A39", "#39284B", "#292B32" };
    static string[] symbols = { "\uE7FC", "\uE8BD", "\uE90F", "\uE838", "\uE8F1" };
    List<string>[] items = Enumerable.Range(0, 5).Select(i => new List<string>()).ToArray();
    int[] order = { 0, 1, 2, 3, 4 };
    int theme = 0, page = -1;
    double alpha = .13;
    Dictionary<string, ImageSource> cache =
        new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);
    F.NotifyIcon tray = new F.NotifyIcon();
    IntPtr handle;
    bool moving = false, manual = false, closing = false;
    Grid main = new Grid();
    Border paper = new Border();
    Point start;
    [DllImport("user32.dll")]
    static extern bool SetWindowPos(IntPtr h, IntPtr z, int x, int y, int w, int ht, uint flags);
    [DllImport("user32.dll")]
    static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")]
    static extern bool IsIconic(IntPtr h);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr SHGetFileInfo(string path, uint attr, out Sfi info, uint size, uint flags);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Sfi
    {
        public IntPtr icon;
        public int index;
        public uint attributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
        public string type;
    }
    [DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr h);
    static Color C(string s)
    {
        return (Color)ColorConverter.ConvertFromString(s);
    }
    static SolidColorBrush B(string s, double opacity = 1)
    {
        return new SolidColorBrush(C(s)) { Opacity = opacity };
    }
    static TextBlock T(string s, double size, string color = "#F6F8FF", bool bold = false)
    {
        return new TextBlock { Text = s,
                               FontSize = size,
                               Foreground = B(color),
                               FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
                               VerticalAlignment = VerticalAlignment.Center,
                               TextTrimming = TextTrimming.CharacterEllipsis };
    }
    static TextBlock Glyph(string s, double size, string color = "#E5EBFF")
    {
        var t = T(s, size, color);
        t.FontFamily = new FontFamily("Segoe MDL2 Assets");
        t.HorizontalAlignment = HorizontalAlignment.Center;
        return t;
    }
    Border Button(UIElement child, Action a, string tip = null)
    {
        var b = new Border { Child = child, CornerRadius = new CornerRadius(10),
                             Background = B("#FFFFFF", .055), Cursor = Cursors.Hand, ToolTip = tip };
        b.MouseEnter += (o, e) => b.Background = B("#FFFFFF", .16);
        b.MouseLeave += (o, e) => b.Background = B("#FFFFFF", .055);
        b.MouseLeftButtonDown += (o, e) =>
        {
            start = e.GetPosition(this);
            e.Handled = true;
        };
        b.MouseLeftButtonUp += (o, e) =>
        {
            e.Handled = true;
            if ((start - e.GetPosition(this)).Length < 6)
                a();
        };
        return b;
    }
    FrameworkElement Picture(string path, int size)
    {
        string name = Path.GetFileName(path);
        ImageSource src;
        if (!cache.TryGetValue(path, out src))
        {
            Sfi info;
            SHGetFileInfo(path, 0, out info, (uint)Marshal.SizeOf(typeof(Sfi)), 0x100);
            if (info.icon != IntPtr.Zero)
            {
                try
                {
                    src = Imaging.CreateBitmapSourceFromHIcon(info.icon, Int32Rect.Empty,
                                                              BitmapSizeOptions.FromEmptyOptions());
                    src.Freeze();
                    cache[path] = src;
                }
                finally
                {
                    DestroyIcon(info.icon);
                }
            }
        }
        var im = new Image { Width = size, Height = size, Source = src, Margin = new Thickness(2) };
        RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality);
        return im;
    }

    void Save()
    {
        var rows =
            new List<string> { "L2 " + theme + " " + (int)Math.Round(alpha * 100) + " " +
                               string.Join(",", order) + " " + counts + " " + animations + " " + stay };
        for (int i = 0; i < titles.Length; i++)
        {
            rows.Add("P " + ids[i] + " " + pins[i]);
            rows.Add("G " + accents[i] + " " + symbols[i] + " " + titles[i]);
            foreach (var p in items[i])
                rows.Add("I " + i + " " + p);
        }
        foreach (var entry in coords)
            rows.Add("T " + entry.Key + " " + (int)entry.Value.X + " " + (int)entry.Value.Y);
        File.WriteAllLines(config + ".new", rows);
        if (File.Exists(config))
            File.Replace(config + ".new", config, config + ".bak");
        else
            File.Move(config + ".new", config);
        QueueTiles();
    }
    void LoadGroups()
    {
        if (!File.Exists(config))
        {
            foreach (var name in titles)
            {
                ids.Add(Guid.NewGuid().ToString("N"));
                pins.Add("");
            }
            Save();
            return;
        }
        var rows = File.ReadAllLines(config);
        var h = rows[0].Split(' ');
        if (h[0] == "L2")
        {
            theme = int.Parse(h[1]);
            alpha = int.Parse(h[2]) / 100.0;
            order = h[3].Split(',').Where(v => v.Length > 0).Select(int.Parse).ToArray();
            counts = bool.Parse(h[4]);
            animations = bool.Parse(h[5]);
            stay = bool.Parse(h[6]);
            var gs =
                rows.Where(l => l.StartsWith("G ")).Select(l => l.Split(new char[] { ' ' }, 4)).ToArray();
            titles = gs.Select(g => g[3]).ToArray();
            accents = gs.Select(g => g[1]).ToArray();
            symbols = gs.Select(g => g[2]).ToArray();
            items = gs.Select(g => new List<string>()).ToArray();
            foreach (var line in rows.Where(l => l.StartsWith("I ")))
            {
                var a = line.Split(new char[] { ' ' }, 3);
                items[int.Parse(a[1])].Add(a[2]);
            }
        }
        else
        {
            theme = int.Parse(h[0]);
            alpha = int.Parse(h[1]) / 100.0;
            order = h[2].Split(',').Select(int.Parse).ToArray();
            foreach (var line in rows.Skip(1))
                items[int.Parse(line.Substring(0, 1))].Add(line.Substring(2));
        }
        foreach (var line in rows.Where(l => l.StartsWith("P ")))
        {
            var a = line.Split(new char[] { ' ' }, 3);
            ids.Add(a[1]);
            pins.Add(a[2]);
        }
        while (ids.Count < titles.Length)
        {
            ids.Add(Guid.NewGuid().ToString("N"));
            pins.Add("");
        }
        foreach (string line in rows.Where(l => l.StartsWith("T ")))
        {
            var a = line.Split(' ');
            if (ids.Contains(a[1]))
                coords[a[1]] = new Point(int.Parse(a[2]), int.Parse(a[3]));
        }
        for (int i = 0; i < ids.Count; i++)
            if (!string.IsNullOrEmpty(pins[i]) && OnDesk(pins[i]))
            {
                if (PinId(pins[i]) == i)
                {
                    string archive = Path.Combine(root, "Прежние значки");
                    Directory.CreateDirectory(archive);
                    File.Move(pins[i], Free(archive, Path.GetFileName(pins[i])));
                }
                pins[i] = "";
                Put(i);
            }
        Save();
    }
    string place = Path.Combine(root, "placement.txt");
    void SavePlace()
    {
        File.WriteAllText(place, manual ? ((int)Left) + " " + ((int)Top) : "auto");
    }
    void RestorePlace()
    {
        if (!File.Exists(place))
            return;
        var parts = File.ReadAllText(place).Split(' ');
        int x, y;
        if (parts.Length != 2 || !int.TryParse(parts[0], out x) || !int.TryParse(parts[1], out y))
            return;
        var m = PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice;
        if (F.Screen.AllScreens.Any(
                s => s.WorkingArea.Contains(new System.Drawing.Rectangle(
                    (int)(x * m.M11), (int)(y * m.M22), (int)(Width * m.M11), (int)(Height * m.M22)))))
        {
            Left = x;
            Top = y;
            manual = true;
        }
    }
    void PositionPanel()
    {
        var area = F.Screen.PrimaryScreen.WorkingArea;
        var m = PresentationSource.FromVisual(this).CompositionTarget.TransformFromDevice;
        Left = area.Left * m.M11;
        Top = area.Bottom * m.M22 - Height;
        Bottom();
    }
    void Bottom()
    {
        if (handle != IntPtr.Zero)
            SetWindowPos(handle, new IntPtr(1), 0, 0, 0, 0, 0x13);
    }
    void Paint()
    {
        paper.Background = new LinearGradientBrush(C(themes[theme]), C("#0C101A"), 68);
    }
    static string StartupLink
    {
        get {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup),
                                "Luma Folders.lnk");
        }
    }
    void SetStartup(bool enable)
    {
        dynamic w = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic link = w.CreateShortcut(StartupLink);
        if (File.Exists(StartupLink) &&
            !String.Equals((string)link.TargetPath, Exe, StringComparison.OrdinalIgnoreCase))
            throw new IOException("Имя ярлыка уже занято.");
        if (enable)
        {
            link.TargetPath = Exe;
            link.Arguments = "--startup";
            link.WorkingDirectory = root;
            link.IconLocation = Exe + ",0";
            link.Save();
        }
        else if (File.Exists(StartupLink))
            File.Delete(StartupLink);
    }
    public Luma()
    {
        LoadGroups();
        Verb.OnFiles = files => Dispatcher.BeginInvoke(new Action(() => Selection(files)));
        Verb.Register();
        Listen();
        Title = "Luma Folders";
        Width = 392;
        Height = 428;
        ShowInTaskbar = false;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowActivated = false;
        UseLayoutRounding = true;
        FontFamily = new FontFamily("Segoe UI");
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        paper.CornerRadius = new CornerRadius(23);
        paper.BorderThickness = new Thickness(1);
        paper.BorderBrush = B("#E8F0FF", .21);
        paper.Child = main;
        paper.ContextMenu = Options(-1);
        Content = paper;
        Paint();
        SourceInitialized += (o, e) =>
        {
            handle = new WindowInteropHelper(this).Handle;
            PositionPanel();
            RestorePlace();
        };
        Loaded += (o, e) =>
        {
            ready = true;
            Bottom();
            Render(-1);
            QueueTiles();
        };
        Deactivated += (o, e) =>
        {
            if (!moving && !closing)
                Bottom();
        };
        PreviewKeyDown += (o, e) =>
        {
            if (e.Key == Key.Escape)
            {
                if (grab != null)
                {
                    var b = grab.tile;
                    EndLift(false);
                    b.ReleaseMouseCapture();
                    e.Handled = true;
                }
                else
                    Render(-1);
            }
        };
        Closed += (o, e) =>
        {
            closing = true;
            foreach (var w in floats.Values.ToArray())
                w.Close();
            Verb.Stop();
            tray.Visible = false;
            tray.Dispose();
        };
        tray.Icon =
            System.Drawing.Icon.ExtractAssociatedIcon(Process.GetCurrentProcess().MainModule.FileName);
        tray.Text = "Luma Folders";
        var menu = new F.ContextMenuStrip();
        menu.Items.Add("Показать папки", null,
                       (o, e) =>
                       {
                           manual = false;
                           Show();
                           PositionPanel();
                           Render(-1);
                       });
        menu.Items.Add("Создать папку", null, (o, e) => NewFolder());
        menu.Items.Add("Скрыть панель", null, (o, e) => Hide());
        menu.Items.Add("Настройки", null,
                       (o, e) =>
                       {
                           Show();
                           Render(-2);
                       });
        menu.Items.Add("Автозапуск при входе", null,
                       (o, e) =>
                       {
                           var toggle = (F.ToolStripMenuItem)o;
                           try
                           {
                               SetStartup(!toggle.Checked);
                               toggle.Checked = File.Exists(StartupLink);
                           }
                           catch (Exception err)
                           {
                               MessageBox.Show(err.Message);
                           }
                       });
        ((F.ToolStripMenuItem)menu.Items[menu.Items.Count - 1]).Checked = File.Exists(StartupLink);
        menu.Items.Add("Выйти", null, (o, e) => Close());
        tray.ContextMenuStrip = menu;
        tray.Visible = true;
        tray.DoubleClick += (o, e) =>
        {
            if (IsVisible)
                Hide();
            else
            {
                Show();
                Bottom();
            }
        };
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        timer.Tick += (o, e) =>
        {
            if (moving || closing)
                return;
            foreach (var w in floats.Values.ToArray())
            {
                var wh = new WindowInteropHelper(w).Handle;
                if (IsIconic(wh))
                {
                    ShowWindow(wh, 4);
                    Lower(w);
                }
            }
            if (!IsVisible)
                return;
            if (IsIconic(handle))
            {
                ShowWindow(handle, 4);
                Bottom();
            }
            if (!manual)
            {
                var r = F.Screen.PrimaryScreen.WorkingArea;
                var m = PresentationSource.FromVisual(this).CompositionTarget.TransformFromDevice;
                if (Math.Abs(Top + Height - r.Bottom * m.M22) > 1)
                    PositionPanel();
            }
        };
        timer.Start();
    }
    void Render(int target)
    {
        if (grab != null)
        {
            var lifted = grab.tile;
            EndLift(false);
            lifted.ReleaseMouseCapture();
        }
        if (target < -4 || target >= titles.Length)
            target = -1;
        if (target != -3)
            pending = new string[0];
        page = target;
        main.Children.Clear();
        if (target >= 0 && target < titles.Length)
        {
            var glow = new EllipseGeometry(new Point(120, 92), 102, 74);
            var light = new System.Windows.Shapes.Path {
                Data = glow, Fill = B(accents[target], .24), IsHitTestVisible = false,
                Effect = new System.Windows.Media.Effects.BlurEffect { Radius = 85 }
            };
            main.Children.Add(light);
            main.Clip = new RectangleGeometry(new Rect(0, 0, 390, 426), 22, 22);
        }
        var grid = new Grid { Margin = new Thickness(14, 10, 14, 14) };
        main.Children.Add(grid);
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(44) });
        grid.RowDefinitions.Add(new RowDefinition());
        var header = new DockPanel { Margin = new Thickness(4, 0, 4, 8), Background = Brushes.Transparent };
        grid.Children.Add(header);
        if (page != -1)
        {
            var back = Button(Glyph("\uE72B", 15), () => Render(-1), "Назад");
            back.Width = 34;
            back.Margin = new Thickness(0, 0, 10, 0);
            header.Children.Add(back);
        }
        var settings = Button(Glyph(page == -2 ? "\uE711" : "\uE713", 16), () => Render(page == -2 ? -1 : -2),
                              page == -2 ? "Закрыть" : "Настройки");
        settings.Width = 34;
        DockPanel.SetDock(settings, Dock.Right);
        header.Children.Add(settings);
        if (page == -1)
        {
            var logo = Glyph("\uE80A", 19, "#A6C0FF");
            logo.Margin = new Thickness(1, 0, 10, 0);
            header.Children.Add(logo);
        }
        if (page == -1)
        {
            var add = Button(Glyph("\uE710", 16), () => Edit(-1), "Создать папку");
            add.Width = 34;
            add.Margin = new Thickness(0, 0, 7, 0);
            DockPanel.SetDock(add, Dock.Right);
            header.Children.Add(add);
        }
        if (page >= 0)
        {
            int selected = page;
            var editBtn = Button(Glyph("\uE70F", 15), () => Edit(selected), "Изменить папку");
            editBtn.Width = 34;
            editBtn.Margin = new Thickness(0, 0, 7, 0);
            DockPanel.SetDock(editBtn, Dock.Right);
            header.Children.Add(editBtn);
        }
        var title = T(page == -1   ? "Мои папки"
                      : page == -2 ? "Настройки"
                      : page == -3 ? (edit < 0 ? "Новая папка" : "Изменить папку")
                      : page == -4 ? "Где хранить файлы?"
                                   : titles[page],
                      18, "#F6F8FF", true);
        header.Children.Add(title);
        header.MouseLeftButtonDown += (o, e) =>
        {
            if (e.ClickCount == 2)
            {
                manual = false;
                SavePlace();
                PositionPanel();
                return;
            }
            moving = true;
            try
            {
                double xx = Left, yy = Top;
                DragMove();
                if (Math.Abs(xx - Left) + Math.Abs(yy - Top) > 3)
                {
                    manual = true;
                    SavePlace();
                }
            }
            finally
            {
                moving = false;
                Bottom();
            }
        };
        header.ToolTip = "Перетащите за заголовок • Двойной щелчок вернёт панель на место";
        FrameworkElement body = page == -1   ? Home()
                                : page == -2 ? Settings()
                                : page == -3 ? Editor()
                                : page == -4 ? TransferView()
                                             : Inside(page);
        Grid.SetRow(body, 1);
        grid.Children.Add(body);
        if (!animations || moving)
            return;
        body.RenderTransformOrigin = new Point(.5, .5);
        var scale = new ScaleTransform();
        body.RenderTransform = scale;
        var anim = new DoubleAnimation(.935, 1, TimeSpan.FromMilliseconds(225)) {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, anim);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, anim);
        body.BeginAnimation(OpacityProperty, new DoubleAnimation(.24, 1, TimeSpan.FromMilliseconds(175)));
    }

    Brush Glass(int id, bool hot)
    {
        var b = new LinearGradientBrush();
        b.StartPoint = new Point(0, 0);
        b.EndPoint = new Point(.95, 1);
        var c = C(accents[id]);
        c.A = (byte)(255 * Math.Min(.8, alpha + (hot ? .20 : .08)));
        b.GradientStops.Add(new GradientStop(c, 0));
        c.A = (byte)(255 * alpha * .37);
        b.GradientStops.Add(new GradientStop(c, 1));
        return b;
    }

    static T ParentOf<T>(DependencyObject child)
        where T : DependencyObject
    {
        while (child != null)
        {
            if (child is T)
                return (T)child;
            child = VisualTreeHelper.GetParent(child);
        }
        return null;
    }
    static DoubleAnimation Ease(double from, double to, int ms)
    {
        return new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(ms)) {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            FillBehavior = FillBehavior.Stop
        };
    }
    void Slide(Border b, double dx, double dy, int ms = 165)
    {
        var old = b.RenderTransform as TranslateTransform;
        double x = old == null ? 0 : old.X, y = old == null ? 0 : old.Y;
        var t = new TranslateTransform(dx, dy);
        b.RenderTransform = t;
        if (!animations)
            return;
        t.BeginAnimation(TranslateTransform.XProperty, Ease(x, dx, ms));
        t.BeginAnimation(TranslateTransform.YProperty, Ease(y, dy, ms));
    }
    class Pickup
    {
        public Grid grid;
        public Border tile, slot, other;
        public int id, over;
        public Point anchor, home;
        public ScrollViewer view;
        public Dictionary<Border, Rect> boxes = new Dictionary<Border, Rect>();
        public bool merge;
    }
    Pickup grab;
    long lastScroll;
    void BeginLift(Grid grid, Border tile, int id, Point anchor)
    {
        if (grab != null)
            return;
        var d = grab = new Pickup {
            grid = grid, tile = tile, id = id, anchor = anchor, view = ParentOf<ScrollViewer>(grid),
            over = id
        };
        moving = true;
        foreach (Border b in grid.Children.OfType<Border>().Where(b => b.Tag is int))
        {
            Point corner = b.TranslatePoint(new Point(), grid);
            var shift = b.RenderTransform as TranslateTransform;
            if (shift != null)
                corner -= new Vector(shift.X, shift.Y);
            d.boxes[b] = new Rect(corner, b.RenderSize);
        }
        d.home = d.boxes[tile].Location;
        var slot = d.slot = new Border { Margin = new Thickness(5),
                                         CornerRadius = new CornerRadius(18),
                                         Background = B(accents[id], .10),
                                         BorderBrush = B(accents[id], .70),
                                         BorderThickness = new Thickness(1.5),
                                         IsHitTestVisible = false };
        Panel.SetZIndex(slot, -1);
        grid.Children.Add(slot);
        Slot(d, tile);
        Panel.SetZIndex(tile, 20);
        tile.BorderBrush = B(accents[id], .96);
        tile.Background = new LinearGradientBrush(C(themes[theme]), C("#171D32"), 62);
        tile.Opacity = .96;
        tile.Cursor = Cursors.SizeAll;
        if (animations)
            tile.Effect =
                new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 20, Direction = 270,
                                                                    ShadowDepth = 6, Opacity = .48 };
        CompositionTarget.Rendering += FollowEdge;
    }
    void FollowEdge(object o, EventArgs e)
    {
        var d = grab;
        if (d == null || d.view == null || d.view.ScrollableHeight <= 0 || !d.grid.IsLoaded)
            return;
        Point v = Mouse.GetPosition(d.view);
        if (v.X < 0 || v.X > d.view.ActualWidth || v.Y < 0 || v.Y > d.view.ActualHeight)
            return;
        if (DateTime.UtcNow.Ticks - lastScroll < 150000)
            return;
        double z = v.Y < 24 ? -6 : v.Y > d.view.ActualHeight - 24 ? 6 : 0;
        if (z == 0)
            return;
        lastScroll = DateTime.UtcNow.Ticks;
        d.view.ScrollToVerticalOffset(d.view.VerticalOffset + z);
        TrackLift(Mouse.GetPosition(d.grid), (Keyboard.Modifiers & ModifierKeys.Shift) != 0);
    }
    static void Slot(Pickup d, Border b)
    {
        Grid.SetRow(d.slot, Grid.GetRow(b));
        Grid.SetColumn(d.slot, Grid.GetColumn(b));
        Grid.SetColumnSpan(d.slot, Grid.GetColumnSpan(b));
    }
    void TrackLift(Point pt, bool merge)
    {
        var d = grab;
        if (d == null)
            return;
        var tile = d.tile;
        Vector delta = pt - d.home - (d.anchor - new Point());
        double dx = Math.Max(-d.home.X, Math.Min(d.grid.ActualWidth - tile.ActualWidth - d.home.X, delta.X));
        double dy =
            Math.Max(-d.home.Y, Math.Min(d.grid.ActualHeight - tile.ActualHeight - d.home.Y, delta.Y));
        tile.RenderTransform = new TranslateTransform(dx, dy);
        Border other = null;
        foreach (var pair in d.boxes)
        {
            var box = pair.Value;
            box.Inflate(4, 4);
            if (pair.Key != tile && box.Contains(pt))
            {
                other = pair.Key;
                break;
            }
        }
        if (d.other == other && merge == d.merge)
            return;
        if (d.other != null)
        {
            Slide(d.other, 0, 0);
            d.other.BorderBrush = B(accents[d.over], .34);
        }
        d.other = other;
        d.over = other == null ? d.id : (int)other.Tag;
        d.merge = merge;
        Slot(d, other ?? tile);
        if (other != null)
        {
            var dist = d.home - d.boxes[other].Location;
            if (merge)
            {
                other.BorderBrush = B("#FFCF82");
                tile.Opacity = .68;
            }
            else
            {
                tile.Opacity = .96;
                Slide(other, dist.X, dist.Y);
            }
        }
        else
            tile.Opacity = .96;
    }
    void EndLift(bool accept)
    {
        var d = grab;
        if (d == null)
            return;
        grab = null;
        moving = false;
        CompositionTarget.Rendering -= FollowEdge;
        var tile = d.tile;
        var b = d.other;
        tile.Effect = null;
        tile.Opacity = 1;
        tile.BorderBrush = B(accents[d.id], .34);
        tile.Background = Glass(d.id, false);
        tile.Cursor = Cursors.Hand;
        Panel.SetZIndex(tile, 0);
        d.grid.Children.Remove(d.slot);
        if (b != null)
            b.BorderBrush = B(accents[d.over], .34);
        if (!accept || b == null)
        {
            Slide(tile, 0, 0);
            if (b != null)
                Slide(b, 0, 0);
            return;
        }
        if (d.merge)
        {
            Merge(d.id, d.over);
            return;
        }
        int i = Array.IndexOf(order, d.id), j = Array.IndexOf(order, d.over);
        if (i < 0 || j < 0)
        {
            Slide(tile, 0, 0);
            Slide(b, 0, 0);
            return;
        }
        order[i] = d.over;
        order[j] = d.id;
        Vector dist = d.boxes[b].Location - d.home;
        var aShift = tile.RenderTransform as TranslateTransform;
        var bShift = b.RenderTransform as TranslateTransform;
        Grid.SetColumn(tile, j % 2);
        Grid.SetRow(tile, j / 2);
        Grid.SetColumn(b, i % 2);
        Grid.SetRow(b, i / 2);
        tile.RenderTransform = new TranslateTransform((aShift == null ? 0 : aShift.X) - dist.X,
                                                      (aShift == null ? 0 : aShift.Y) - dist.Y);
        b.RenderTransform = new TranslateTransform((bShift == null ? 0 : bShift.X) + dist.X,
                                                   (bShift == null ? 0 : bShift.Y) + dist.Y);
        Slide(tile, 0, 0, 145);
        Slide(b, 0, 0, 145);
        Save();
    }
    void HookLift(Grid grid, Border tile, int id)
    {
        tile.Tag = id;
        tile.ToolTip = null;
        tile.Focusable = true;
        Point anchor = new Point(), initial = new Point();
        bool held = false;
        tile.PreviewMouseLeftButtonDown += (o, e) =>
        {
            if (moving)
                return;
            tile.FocusVisualStyle = null;
            tile.Focus();
            anchor = e.GetPosition(tile);
            initial = e.GetPosition(grid);
            held = tile.CaptureMouse();
            e.Handled = true;
        };
        tile.MouseMove += (o, e) =>
        {
            if (!held || e.LeftButton != MouseButtonState.Pressed)
                return;
            var pt = e.GetPosition(grid);
            if (grab == null && (pt - initial).Length >= 5)
                BeginLift(grid, tile, id, anchor);
            if (grab != null)
                TrackLift(pt, (Keyboard.Modifiers & ModifierKeys.Shift) != 0);
        };
        tile.PreviewMouseLeftButtonUp += (o, e) =>
        {
            e.Handled = true;
            if (!held)
                return;
            held = false;
            var pt = e.GetPosition(grid);
            bool drag = grab != null;
            if (drag)
            {
                var v = grab.view;
                var local = e.GetPosition(v);
                bool inside =
                    local.X >= 0 && local.Y >= 0 && local.X < v.ActualWidth && local.Y < v.ActualHeight;
                if (inside)
                    TrackLift(pt, (Keyboard.Modifiers & ModifierKeys.Shift) != 0);
                EndLift(inside);
            }
            tile.ReleaseMouseCapture();
            if (!drag && (pt - initial).Length < 5)
                Render(id);
        };
        tile.LostMouseCapture += (o, e) =>
        {
            held = false;
            if (grab != null && grab.tile == tile)
                EndLift(false);
        };
        tile.MouseEnter += (o, e) =>
        {
            if (grab != null && grab.tile == tile)
                tile.Background = new LinearGradientBrush(C(themes[theme]), C("#171D32"), 62);
        };
        tile.MouseLeave += (o, e) =>
        {
            if (grab != null && grab.tile == tile)
                tile.Background = new LinearGradientBrush(C(themes[theme]), C("#171D32"), 62);
        };
    }

    FrameworkElement Home()
    {
        if (order.Length == 0)
            return Choice("Создать папку", () => Edit(-1), true);
        var g = new Grid();
        for (int i = 0; i < 2; i++)
            g.ColumnDefinitions.Add(new ColumnDefinition());
        for (int i = 0; i < (order.Length + 1) / 2; i++)
            g.RowDefinitions.Add(
                new RowDefinition { Height = new GridLength(order.Length <= 4 ? 134 : 119) });
        for (int n = 0; n < order.Length; n++)
        {
            int id = order[n];
            bool wide = false;
            var tile = Button(new Grid(), () => Render(id));
            tile.CornerRadius = new CornerRadius(19);
            tile.Margin = new Thickness(4);
            tile.BorderBrush = B(accents[id], .34);
            tile.BorderThickness = new Thickness(1);
            tile.Background = Glass(id, false);
            tile.MouseEnter += (o, e) => tile.Background = Glass(id, true);
            tile.MouseLeave += (o, e) => tile.Background = Glass(id, false);
            Grid.SetRow(tile, n / 2);
            Grid.SetColumn(tile, n % 2);
            if (wide)
                Grid.SetColumnSpan(tile, 2);
            g.Children.Add(tile);
            var inner = (Grid)tile.Child;
            inner.Margin = new Thickness(12, 9, 12, 9);
            var label = new DockPanel { VerticalAlignment =
                                            wide ? VerticalAlignment.Center : VerticalAlignment.Bottom };
            if (wide)
                label.Margin = new Thickness(117, 0, 2, 0);
            var badge = new Border { Child = T(items[id].Count.ToString(), 11, accents[id], true),
                                     CornerRadius = new CornerRadius(9), Background = B("#030616", .29),
                                     Padding = new Thickness(7, 2, 7, 2) };
            DockPanel.SetDock(badge, Dock.Right);
            if (counts)
                label.Children.Add(badge);
            label.Children.Add(T(titles[id], 14, "#FFFFFF", true));
            inner.Children.Add(label);
            var preview = new UniformGrid { Rows = wide ? 1 : 2,
                                            Columns = wide ? 3 : 2,
                                            Width = wide ? 102 : 74,
                                            Height = wide ? 36 : 72,
                                            HorizontalAlignment =
                                                wide ? HorizontalAlignment.Left : HorizontalAlignment.Center,
                                            VerticalAlignment =
                                                wide ? VerticalAlignment.Center : VerticalAlignment.Top };
            foreach (var p in items[id].Take(wide ? 3 : 4))
                preview.Children.Add(Picture(p, order.Length > 5 ? 24 : 28));
            if (items[id].Count == 0)
            {
                var empty = Glyph(symbols[id], 34, accents[id]);
                empty.Margin = wide ? new Thickness(0, 0, 215, 0) : new Thickness(0, 0, 0, 22);
                inner.Children.Add(empty);
            }
            else
                inner.Children.Add(preview);
            if (!wide)
            {
                var mark = Glyph(symbols[id], 14, accents[id]);
                mark.VerticalAlignment = VerticalAlignment.Top;
                mark.HorizontalAlignment = HorizontalAlignment.Left;
                mark.Margin = new Thickness(0, 3, 0, 0);
                inner.Children.Add(mark);
            }
            HookLift(g, tile, id);
            DropOn(tile, id);
            tile.ContextMenu = Options(id);
            if (focusId == id)
            {
                focusId = -1;
                tile.Loaded += (o, e) => tile.BringIntoView();
            }
        }
        if (order.Length > 6)
            g.Margin = new Thickness(0, 0, 10, 0);
        return Slim(new ScrollViewer { Content = g }, false, "#ADC6FF");
    }
    void AddPath(string path, int id)
    {
        if (!File.Exists(path) && !Directory.Exists(path))
            return;
        foreach (var list in items)
            list.RemoveAll(s => string.Equals(s, path, StringComparison.OrdinalIgnoreCase));
        items[id].Add(path);
    }

    FrameworkElement Slim(ScrollViewer view, bool horizontal, string tint)
    {
        view.HorizontalScrollBarVisibility =
            horizontal ? ScrollBarVisibility.Hidden : ScrollBarVisibility.Disabled;
        view.VerticalScrollBarVisibility =
            horizontal ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Hidden;
        var grid = new Grid();
        grid.Children.Add(view);
        var rail = new Grid { Background = Brushes.Transparent, Cursor = Cursors.Hand,
                              Visibility = Visibility.Collapsed };
        var line = new Border { CornerRadius = new CornerRadius(4), Background = B("#E0EBFF", .10) };
        var pill = new Border { CornerRadius = new CornerRadius(4), Background = B(tint, .65) };
        if (horizontal)
        {
            rail.Height = 12;
            rail.VerticalAlignment = VerticalAlignment.Bottom;
            rail.Margin = new Thickness(6, 0, 6, 0);
            line.Height = 3;
            pill.Height = 4;
            pill.HorizontalAlignment = HorizontalAlignment.Left;
        }
        else
        {
            rail.Width = 12;
            rail.HorizontalAlignment = HorizontalAlignment.Right;
            rail.Margin = new Thickness(0, 6, 0, 6);
            line.Width = 3;
            pill.Width = 4;
            pill.VerticalAlignment = VerticalAlignment.Top;
        }
        rail.Children.Add(line);
        rail.Children.Add(pill);
        grid.Children.Add(rail);
        double span = 0, limit = 0, offset = 0, grab = 0;
        bool pressed = false;
        Action update = () =>
        {
            double track = Math.Max(0, (horizontal ? grid.ActualWidth : grid.ActualHeight) - 12);
            double visible = horizontal ? view.ViewportWidth : view.ViewportHeight;
            limit = horizontal ? view.ScrollableWidth : view.ScrollableHeight;
            if (track < 1 || limit < 1 || visible < 1)
            {
                rail.Visibility = Visibility.Collapsed;
                return;
            }
            rail.Visibility = Visibility.Visible;
            double length = Math.Min(track, Math.Max(30, Math.Round(track * visible / (visible + limit))));
            span = track - length;
            offset = Math.Round(span * (horizontal ? view.HorizontalOffset : view.VerticalOffset) / limit);
            if (horizontal)
            {
                pill.Width = length;
                pill.Margin = new Thickness(offset, 0, 0, 0);
            }
            else
            {
                pill.Height = length;
                pill.Margin = new Thickness(0, offset, 0, 0);
            }
        };
        view.ScrollChanged += (o, e) => update();
        grid.SizeChanged += (o, e) => update();
        grid.Loaded += (o, e) => update();
        Action<double> scroll = v =>
        {
            if (horizontal)
                view.ScrollToHorizontalOffset(v);
            else
                view.ScrollToVerticalOffset(v);
        };
        Func<Point, double> along = p => horizontal ? p.X : p.Y;
        Action<double> seek = x =>
        {
            if (span > 0)
                scroll(Math.Max(0, Math.Min(limit, (x - grab) * limit / span)));
        };
        Action<bool> highlight = active =>
        {
            pill.Background = B(tint, active ? 1 : .65);
            if (horizontal)
                pill.Height = active ? 6 : 4;
            else
                pill.Width = active ? 6 : 4;
        };
        rail.MouseEnter += (o, e) => highlight(true);
        rail.MouseLeave += (o, e) =>
        {
            if (!pressed)
                highlight(false);
        };
        rail.MouseLeftButtonDown += (o, e) =>
        {
            double x = along(e.GetPosition(rail));
            grab = pill.IsMouseOver ? x - offset : (horizontal ? pill.Width : pill.Height) / 2;
            pressed = rail.CaptureMouse();
            seek(x);
            e.Handled = true;
        };
        rail.MouseMove += (o, e) =>
        {
            if (pressed)
                seek(along(e.GetPosition(rail)));
        };
        rail.MouseLeftButtonUp += (o, e) =>
        {
            pressed = false;
            rail.ReleaseMouseCapture();
            highlight(rail.IsMouseOver);
            e.Handled = true;
        };
        rail.LostMouseCapture += (o, e) =>
        {
            pressed = false;
            highlight(rail.IsMouseOver);
        };
        grid.PreviewMouseWheel += (o, e) =>
        {
            if (limit > 0)
            {
                scroll((horizontal ? view.HorizontalOffset : view.VerticalOffset) -
                       (horizontal ? 55 : 48) * e.Delta / 120.0);
                e.Handled = true;
            }
        };
        long last = 0;
        grid.PreviewDragOver += (o, e) =>
        {
            if (limit < 1 || DateTime.UtcNow.Ticks - last < 750000)
                return;
            double z = along(e.GetPosition(grid)), max = horizontal ? grid.ActualWidth : grid.ActualHeight;
            if (z < 16 || z > max - 16)
            {
                scroll((horizontal ? view.HorizontalOffset : view.VerticalOffset) + (z < 16 ? -14 : 14));
                last = DateTime.UtcNow.Ticks;
            }
        };
        return grid;
    }
    void Exchange(int a, int b, bool windows)
    {
        if (a == b || !order.Contains(a) || !order.Contains(b))
            return;
        if (windows && coords.ContainsKey(ids[a]) && coords.ContainsKey(ids[b]))
        {
            Point old = coords[ids[a]];
            coords[ids[a]] = coords[ids[b]];
            coords[ids[b]] = old;
        }
        else
        {
            int i = Array.IndexOf(order, a), j = Array.IndexOf(order, b);
            order[i] = b;
            order[j] = a;
            focusId = a;
        }
        Save();
        Render(page);
    }
    bool SwapEntries(int id, string a, string b)
    {
        int x = items[id].IndexOf(a), y = items[id].IndexOf(b);
        if (x < 0 || y < 0)
            return false;
        if (x != y)
        {
            items[id][x] = b;
            items[id][y] = a;
            Save();
            UpdateIcon(id);
            Render(page);
        }
        return true;
    }

    void DropOn(Border panel, int id)
    {
        panel.AllowDrop = true;
        panel.DragOver += (o, e) =>
        {
            e.Effects = e.Data.GetDataPresent("LumaTile") ? DragDropEffects.Move
                        : (e.Data.GetDataPresent("LumaEntry") || e.Data.GetDataPresent(DataFormats.FileDrop))
                            ? DragDropEffects.Copy
                            : DragDropEffects.None;
            e.Handled = true;
        };
        panel.DragEnter += (o, e) => panel.BorderBrush = B("#FFFFFF", .9);
        panel.DragLeave += (o, e) => panel.BorderBrush = B(accents[id], .34);
        panel.Drop += (o, e) =>
        {
            e.Handled = true;
            if (e.Data.GetDataPresent("LumaTile"))
            {
                int src;
                if (int.TryParse(e.Data.GetData("LumaTile") as string, out src) && order.Contains(src))
                {
                    if ((e.KeyStates & DragDropKeyStates.ShiftKey) != 0)
                        Merge(src, id);
                    else
                        Exchange(src, id, false);
                    return;
                }
            }
            else if (e.Data.GetDataPresent("LumaEntry"))
            {
                AddPath((string)e.Data.GetData("LumaEntry"), id);
                e.Effects = DragDropEffects.Copy;
            }
            else if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                foreach (string p in (string[])e.Data.GetData(DataFormats.FileDrop))
                {
                    int src = PinId(p);
                    if (src >= 0)
                    {
                        pins[src] = p;
                        Merge(src, id);
                        return;
                    }
                    ImportOne(p, id);
                }
                RefreshIcons();
                e.Effects = DragDropEffects.Copy;
            }
            Save();
            UpdateIcon(id);
            Render(page);
        };
    }
    string Display(string p)
    {
        string name = Path.GetFileName(p);
        return IsLink(p) ? Path.GetFileNameWithoutExtension(p) : name;
    }
    void Open(string p)
    {
        try
        {
            Process.Start(new ProcessStartInfo(p) { UseShellExecute = true,
                                                    WorkingDirectory = Path.GetDirectoryName(p) });
            if (!stay)
                Render(-1);
            Bottom();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Luma Folders");
        }
    }
    FrameworkElement Inside(int id)
    {
        var body = new DockPanel { Margin = new Thickness(4) };
        var bar = new StackPanel { Orientation = Orientation.Horizontal };
        var strip = Slim(new ScrollViewer { Content = bar }, true, accents[id]);
        strip.Height = order.Length > 6 ? 62 : 51;
        DockPanel.SetDock(strip, Dock.Bottom);
        body.Children.Add(strip);
        for (int j = 0; j < order.Length; j++)
        {
            int dest = order[j];
            var target = Button(Glyph(symbols[dest], 19, accents[dest]), () => Render(dest),
                                titles[dest] + " • Перетащите сюда значок");
            target.Width = order.Length <= 5 ? 61 : 50;
            target.Margin = new Thickness(3, 6, 3, order.Length > 6 ? 13 : 2);
            target.BorderThickness = new Thickness(1);
            target.BorderBrush = B(accents[dest], id == dest ? .85 : .22);
            DropOn(target, dest);
            bar.Children.Add(target);
        }
        var hint = T("Тяните на значок для обмена или в папку внизу", 12, "#ACB6CB");
        hint.Margin = new Thickness(4, 4, 0, 0);
        DockPanel.SetDock(hint, Dock.Bottom);
        body.Children.Add(hint);
        var sc = new ScrollViewer();
        body.Children.Add(Slim(sc, false, accents[id]));
        var wrap = new WrapPanel { Margin = new Thickness(0, 0, 11, 0) };
        sc.Content = wrap;
        var host = new Border { Child = body, Background = Brushes.Transparent };
        DropOn(host, id);
        if (items[id].Count == 0)
        {
            var message = new StackPanel { Margin = new Thickness(0, 42, 0, 0) };
            message.Children.Add(Glyph(symbols[id], 46, accents[id]));
            var tip = T("Перетащите сюда файлы или ярлыки", 15);
            tip.HorizontalAlignment = HorizontalAlignment.Center;
            tip.Margin = new Thickness(0, 16, 0, 10);
            message.Children.Add(tip);
            var tip2 = T("Ярлыки рабочего стола перейдут в папку", 12, "#BCC9DD");
            tip2.HorizontalAlignment = HorizontalAlignment.Center;
            message.Children.Add(tip2);
            sc.Content = message;
        }
        foreach (string path in items[id])
        {
            string p = path;
            var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            stack.Children.Add(Picture(p, 36));
            var name = T(Display(p), 12);
            name.Margin = new Thickness(3, 6, 3, 0);
            name.TextAlignment = TextAlignment.Center;
            name.TextWrapping = TextWrapping.Wrap;
            name.Height = 34;
            stack.Children.Add(name);
            var cell = Button(stack, () => Open(p), p);
            cell.Width = 104;
            cell.Height = 106;
            cell.Margin = new Thickness(3);
            cell.CornerRadius = new CornerRadius(15);
            wrap.Children.Add(cell);
            AttachDrag(cell, p, id);
            var menu = new ContextMenu();
            var show = new MenuItem { Header = "Показать в Проводнике" };
            show.Click += (o, e) => Process.Start("explorer.exe", "/select,\"" + p + "\"");
            menu.Items.Add(show);
            var move = new MenuItem { Header = "Переместить в папку" };
            foreach (int idx in order)
            {
                int dest = idx;
                if (dest == id)
                    continue;
                var mi = new MenuItem { Header = titles[dest] };
                mi.Click += (o, e) =>
                {
                    AddPath(p, dest);
                    Save();
                    Render(id);
                };
                move.Items.Add(mi);
            }
            menu.Items.Add(move);
            var remove = new MenuItem { Header = "Вернуть на рабочий стол" };
            remove.Click += (o, e) => ReturnAndSave(p, id);
            menu.Items.Add(remove);
            cell.ContextMenu = menu;
        }
        return host;
    }

    void Edit(int id)
    {
        pending = new string[0];
        edit = id;
        Render(-3);
    }
    void NewFolder()
    {
        Show();
        Activate();
        Edit(-1);
    }
    ContextMenu Options(int id)
    {
        var cm = new ContextMenu { Background = B("#182136"), Foreground = Brushes.White,
                                   BorderBrush = B("#42516C"), Padding = new Thickness(5) };
        Action<string, Action> add = (s, a) =>
        {
            var m = new MenuItem { Header = s, Padding = new Thickness(9, 7, 14, 7), FontSize = 14 };
            m.Click += (o, e) => a();
            cm.Items.Add(m);
        };
        add("Создать папку", () => NewFolder());
        if (id >= 0)
        {
            add("Название, цвет и значок", () =>
                                           {
                                               Front();
                                               Edit(id);
                                           });
            if (order.Length > 1)
            {
                var sub = new MenuItem { Header = "Поменять местами с", FontSize = 14,
                                         Padding = new Thickness(9, 7, 14, 7) };
                foreach (int j in order)
                {
                    int d = j;
                    if (d == id)
                        continue;
                    var item = new MenuItem { Header = titles[d], Foreground = B("#141D31") };
                    item.Click += (o, e) => Exchange(id, d, false);
                    sub.Items.Add(item);
                }
                cm.Items.Add(sub);
            }
            if (coords.ContainsKey(ids[id]))
                add("Убрать плитку с рабочего стола", () =>
                                                      {
                                                          coords.Remove(ids[id]);
                                                          Save();
                                                      });
            else
                add("Показать плиткой на рабочем столе", () =>
                                                         {
                                                             Put(id);
                                                             Save();
                                                         });
            add("Удалить папку", () => DeleteFolder(id));
        }
        add("Настройки", () =>
                         {
                             Front();
                             Render(-2);
                         });
        return cm;
    }
    void RemoveGroup(int id)
    {
        if (items[id].Count != 0)
            return;
        if (PinId(pins[id]) == id)
        {
            try
            {
                File.Move(pins[id], Path.Combine(root, Guid.NewGuid().ToString("N") + ".lnk"));
            }
            catch
            {
                return;
            }
        }
        coords.Remove(ids[id]);
        ids.RemoveAt(id);
        pins.RemoveAt(id);
        order = order.Where(n => n != id).Select(n => n > id ? n - 1 : n).ToArray();
        accents = accents.Where((x, i) => i != id).ToArray();
        titles = titles.Where((x, i) => i != id).ToArray();
        symbols = symbols.Where((x, i) => i != id).ToArray();
        items = items.Where((x, i) => i != id).ToArray();
        Save();
        Render(-1);
    }
    Border Choice(string s, Action a, bool active = false)
    {
        var text = T(s, 13, active ? "#101827" : "#E3EAFB", true);
        text.HorizontalAlignment = HorizontalAlignment.Center;
        var b = Button(text, a);
        b.Margin = new Thickness(2);
        b.Height = 36;
        if (active)
        {
            b.Background = B("#B5D3FF");
            b.MouseLeave += (o, e) => b.Background = B("#B5D3FF");
            b.MouseEnter += (o, e) => b.Background = B("#D9EBFF");
        }
        return b;
    }
    TextBlock Section(string title)
    {
        var t = T(title, 13, "#C0CDE4", true);
        t.Margin = new Thickness(3, 8, 0, 6);
        return t;
    }
    FrameworkElement Editor()
    {
        int id = edit;
        int color =
            id < 0 ? titles.Length % palette.Length : Math.Max(0, Array.IndexOf(palette, accents[id]));
        int icon = id < 0 ? 5 : Math.Max(0, Array.IndexOf(marks, symbols[id]));
        var box = new StackPanel { Margin = new Thickness(6, 0, 6, 0) };
        var input = new TextBox { Text = id < 0 ? (titles.Contains("Новая папка")
                                                       ? "Новая папка " + (titles.Length + 1)
                                                       : "Новая папка")
                                                : titles[id],
                                  MaxLength = 30,
                                  FontSize = 16,
                                  Foreground = Brushes.White,
                                  CaretBrush = Brushes.White,
                                  Background = Brushes.Transparent,
                                  BorderThickness = new Thickness(0),
                                  VerticalContentAlignment = VerticalAlignment.Center };
        var row = new DockPanel();
        var emblem = Glyph(marks[icon], 22, palette[color]);
        emblem.HorizontalAlignment = HorizontalAlignment.Stretch;
        emblem.TextAlignment = TextAlignment.Center;
        emblem.Width = 44;
        row.Children.Add(emblem);
        row.Children.Add(input);
        box.Children.Add(Section("Название"));
        box.Children.Add(new Border { Child = row, Background = B("#060C17", .5),
                                      CornerRadius = new CornerRadius(11), BorderBrush = B("#AFCBFF", .5),
                                      BorderThickness = new Thickness(1), Height = 46 });
        var colors = new UniformGrid { Rows = 1, Height = 44 };
        var icons = new UniformGrid { Rows = 1, Height = 44 };
        Action update = null;
        update = () =>
        {
            emblem.Text = marks[icon];
            emblem.Foreground = B(palette[color]);
            colors.Children.Clear();
            icons.Children.Clear();
            for (int j = 0; j < palette.Length; j++)
            {
                int k = j;
                var dot = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(14),
                                       Background = B(palette[k]) };
                if (color == k)
                    dot.Child = Glyph("\uE73E", 14, "#141B32");
                var b = Button(dot, () =>
                                    {
                                        color = k;
                                        update();
                                    });
                b.Margin = new Thickness(2);
                colors.Children.Add(b);
                var pick = Button(Glyph(marks[k], 17, k == icon ? palette[color] : "#ECF1FF"), () =>
                                                                                               {
                                                                                                   icon = k;
                                                                                                   update();
                                                                                               });
                pick.Margin = new Thickness(2);
                pick.BorderThickness = new Thickness(1);
                pick.BorderBrush = k == icon ? B(palette[color]) : Brushes.Transparent;
                icons.Children.Add(pick);
            }
        };
        update();
        box.Children.Add(Section("Цвет папки"));
        box.Children.Add(colors);
        box.Children.Add(Section("Значок"));
        box.Children.Add(icons);
        var msg = T(pending.Length == 0 ? (id < 0 ? "Плитка появится на рабочем столе" : "")
                                        : "Выбрано ярлыков: " + pending.Length + "  ·  Перенести в Luma",
                    12, "#C1CFFC");
        msg.Height = 31;
        box.Children.Add(msg);
        Action commit = () =>
        {
            string value = input.Text.Trim();
            if (value.Length == 0)
            {
                msg.Text = "Введите название";
                return;
            }
            if (order.Any(n =>
                              n != id && string.Equals(titles[n], value, StringComparison.OrdinalIgnoreCase)))
            {
                msg.Text = "Папка с таким названием уже есть";
                return;
            }
            int index = id;
            if (index < 0)
            {
                index = titles.Length;
                ids.Add(Guid.NewGuid().ToString("N"));
                pins.Add("");
                Array.Resize(ref titles, index + 1);
                Array.Resize(ref accents, index + 1);
                Array.Resize(ref symbols, index + 1);
                Array.Resize(ref items, index + 1);
                items[index] = new List<string>();
                order = order.Concat(new[] { index }).ToArray();
            }
            titles[index] = value;
            accents[index] = palette[color];
            symbols[index] = marks[icon];
            if (id < 0 && !Collect(index))
            {
                RemoveGroup(index);
                return;
            }
            UpdateIcon(index);
            focusId = index;
            Save();
            Render(-1);
        };
        var actions = new UniformGrid { Rows = 1 };
        actions.Children.Add(Choice("Отмена", () => Render(-1)));
        actions.Children.Add(Choice(id < 0 ? "Создать" : "Сохранить", commit, true));
        box.Children.Add(actions);
        input.Loaded += (o, e) =>
        {
            input.Focus();
            Keyboard.Focus(input);
            input.SelectAll();
        };
        input.KeyDown += (o, e) =>
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                commit();
            }
        };
        return box;
    }
    FrameworkElement Settings()
    {
        var panel = new StackPanel { Margin = new Thickness(4, 0, 4, 0) };
        if (order.Length > 0)
        {
            var sample = new DockPanel { Margin = new Thickness(12, 0, 12, 0) };
            var m = Glyph(symbols[order[0]], 24, accents[order[0]]);
            m.Width = 38;
            sample.Children.Add(m);
            if (counts)
            {
                var total = T(items[order[0]].Count.ToString(), 15, accents[order[0]], true);
                DockPanel.SetDock(total, Dock.Right);
                sample.Children.Add(total);
            }
            sample.Children.Add(T(titles[order[0]], 15, "#FFFFFF", true));
            panel.Children.Add(new Border { Child = sample, CornerRadius = new CornerRadius(14), Height = 50,
                                            Background = Glass(order[0], false),
                                            BorderBrush = B(accents[order[0]], .4),
                                            BorderThickness = new Thickness(1) });
        }
        Action<string, string[], int, Action<int>> options = (s, names, idx, fn) =>
        {
            panel.Children.Add(Section(s));
            var group = new UniformGrid { Rows = 1 };
            for (int i = 0; i < names.Length; i++)
            {
                int j = i;
                group.Children.Add(Choice(names[i],
                                          () =>
                                          {
                                              fn(j);
                                              Paint();
                                              Save();
                                              Render(-2);
                                          },
                                          idx == i));
            }
            panel.Children.Add(group);
        };
        options("Оформление", new[] { "Ночь", "Хвоя", "Сирень", "Графит" }, theme, i => theme = i);
        options("Плитки", new[] { "Лёгкие", "Мягкие", "Яркие" },
                alpha < .11   ? 0
                : alpha < .23 ? 1
                              : 2,
                i => alpha = new[] { .08, .16, .34 }[i]);
        var switches = new UniformGrid { Rows = 1, Margin = new Thickness(0, 8, 0, 0) };
        switches.Children.Add(Choice((counts ? "✓ " : "") + "Счётчики",
                                     () =>
                                     {
                                         counts = !counts;
                                         Save();
                                         Render(-2);
                                     },
                                     counts));
        switches.Children.Add(Choice((animations ? "✓ " : "") + "Анимация",
                                     () =>
                                     {
                                         animations = !animations;
                                         Save();
                                         Render(-2);
                                     },
                                     animations));
        panel.Children.Add(switches);
        panel.Children.Add(
            Choice(stay ? "После запуска оставлять папку открытой" : "После запуска возвращаться к папкам",
                   () =>
                   {
                       stay = !stay;
                       Save();
                       Render(-2);
                   }));
        var more = new UniformGrid { Rows = 1 };
        more.Children.Add(Choice("Мои файлы", () => Render(-4)));
        more.Children.Add(Choice("Вернуть панель", () =>
                                                   {
                                                       manual = false;
                                                       SavePlace();
                                                       PositionPanel();
                                                       Render(-1);
                                                   }));
        more.Children.Add(Choice("Выйти", () => Close()));
        panel.Children.Add(more);
        return panel;
    }
    FrameworkElement TransferView()
    {
        var p = new StackPanel { Margin = new Thickness(5) };
        p.Children.Add(Section("Ярлыки в папках Luma"));
        var desc = T("Чтобы вернуть ярлык на рабочий стол, откройте папку, нажмите правой кнопкой на " +
                     "значок и выберите «Вернуть на рабочий стол».",
                     14);
        desc.TextWrapping = TextWrapping.Wrap;
        desc.LineHeight = 22;
        desc.Margin = new Thickness(3, 8, 3, 14);
        p.Children.Add(desc);
        p.Children.Add(Choice("Открыть папку ярлыков", () =>
                                                       {
                                                           Directory.CreateDirectory(library);
                                                           Open(library);
                                                       }));
        p.Children.Add(Choice("Назад", () => Render(-2)));
        return p;
    }
    [STAThread]
    static void Main(string[] args)
    {
        bool own;
        using (var mutex = new System.Threading.Mutex(true, "Local\\LumaFolders_Instance", out own))
        {
            bool create = args.Contains("--new");
            if (!own)
            {
                if (args.Length > 1 && args[0] == "--open")
                {
                    Forward(args);
                    return;
                }
                try
                {
                    using (var signal = System.Threading.EventWaitHandle.OpenExisting(
                               create ? "Local\\LumaFolders_new" : "Local\\LumaFolders_show")) signal.Set();
                }
                catch (System.Threading.WaitHandleCannotBeOpenedException)
                {
                }
                return;
            }
            try
            {
                var signalShow = new System.Threading.EventWaitHandle(
                    false, System.Threading.EventResetMode.AutoReset, "Local\\LumaFolders_show");
                var app = new Application();
                var l = new Luma();
                var watch = System.Threading.ThreadPool.RegisterWaitForSingleObject(
                    signalShow,
                    (a, b) => l.Dispatcher.BeginInvoke(new Action(() =>
                                                                  {
                                                                      l.Show();
                                                                      l.Render(-1);
                                                                      l.Bottom();
                                                                  })),
                    null, -1, false);
                var newSignal = new System.Threading.EventWaitHandle(
                    false, System.Threading.EventResetMode.AutoReset, "Local\\LumaFolders_new");
                var newWatch = System.Threading.ThreadPool.RegisterWaitForSingleObject(
                    newSignal, (a, b) => l.Dispatcher.BeginInvoke(new Action(() => l.NewFolder())), null, -1,
                    false);
                if (create)
                    l.Loaded += (o, e) => l.NewFolder();
                if (args.Length > 1 && args[0] == "--open")
                    l.Loaded += (o, e) => l.HandleOpen(args);
                app.Run(l);
            }
            catch (Exception ex)
            {
                File.WriteAllText(Path.Combine(root, "error.log"), ex.ToString());
            }
        }
    }
}
