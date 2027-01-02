using System;
using System.Linq;
using System.Threading;
using System.Windows;
using Forms = System.Windows.Forms;

namespace MBar
{
    public partial class App : Application
    {
        const string Id = "Mondiro.MBar";
        Mutex _mutex;
        EventWaitHandle _show, _quit, _check;
        TaskbarEngine _engine;
        Forms.NotifyIcon _tray;
        Forms.ToolStripMenuItem _toggle;
        MainWindow _win;

        public Settings Settings { get; private set; }
        public static new App Current => (App)Application.Current;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            bool quitArg = e.Args.Contains("--quit");
            _show = new EventWaitHandle(false, EventResetMode.AutoReset, Id + ".show");
            _quit = new EventWaitHandle(false, EventResetMode.AutoReset, Id + ".quit");
            _check = new EventWaitHandle(false, EventResetMode.AutoReset, Id + ".check");
            _mutex = new Mutex(true, Id, out bool first);
            if (!first)
            {
                if (quitArg)
                {
                    _quit.Set();
                    try { if (_mutex.WaitOne(8000)) _mutex.ReleaseMutex(); } catch (AbandonedMutexException) { }
                }
                else if (e.Args.Contains("--check")) _check.Set();
                else _show.Set();
                Shutdown();
                return;
            }
            if (quitArg) { Shutdown(); return; }

            Settings = Settings.Load(out bool firstRun);
            if (firstRun) { Settings.AutoStart = true; Settings.Save(); }

            // chỉ với bản đã cài (có trình gỡ cạnh exe)
            var exe = System.Reflection.Assembly.GetExecutingAssembly().Location;
            if (System.IO.File.Exists(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(exe), "unins000.exe"))) StartMenuShortcut.Ensure("M Bar", exe);

            _engine = new TaskbarEngine(Settings);
            BuildTray();
            Listen(_show, ShowWindow);
            Listen(_quit, Quit);
            Listen(_check, async () => { try { await Diagnostics.Record(Settings, 10, null); } catch (Exception x) { Log.Write(x.ToString()); } });
            SessionEnding += (o, a) => Settings.Save();
            if (!e.Args.Contains("--tray")) ShowWindow();
        }

        void Listen(WaitHandle h, Action a) =>
            ThreadPool.RegisterWaitForSingleObject(h, (o, t) => Dispatcher.BeginInvoke(a), null, -1, false);

        void BuildTray()
        {
            var menu = new Forms.ContextMenuStrip();
            menu.Items.Add("Mở cài đặt", null, (o, a) => ShowWindow());
            _toggle = new Forms.ToolStripMenuItem("", null, (o, a) => { Settings.Enabled = !Settings.Enabled; Changed(); _win?.Sync(); });
            menu.Items.Add(_toggle);
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("Thoát M Bar", null, (o, a) => Quit());
            menu.Opening += (o, a) => _toggle.Text = Settings.Enabled ? "Trả về taskbar gốc" : "Bật lại M Bar";
            _tray = new Forms.NotifyIcon
            {
                Icon = new System.Drawing.Icon(typeof(App).Assembly.GetManifestResourceStream("icon.ico"), Forms.SystemInformation.SmallIconSize),
                Text = "M Bar",
                ContextMenuStrip = menu,
                Visible = true
            };
            _tray.MouseClick += (o, a) => { if (a.Button == Forms.MouseButtons.Left) ShowWindow(); };
        }

        void ShowWindow()
        {
            if (_win == null)
            {
                _win = new MainWindow();
                _win.Closed += (o, a) => _win = null;
            }
            _win.Show();
            if (_win.WindowState == WindowState.Minimized) _win.WindowState = WindowState.Normal;
            _win.Activate();
        }

        /// <summary>Gọi mỗi khi người dùng đổi thiết lập.</summary>
        public void Changed()
        {
            _engine.Apply(Settings);
            Settings.Save();
        }

        public void Quit()
        {
            if (_engine == null) return;
            var e = _engine; _engine = null;
            Settings.Save();
            try { e.Stop(); } catch { }
            _tray.Visible = false;
            _tray.Dispose();
            _mutex.ReleaseMutex();
            Shutdown();
        }
    }
}
