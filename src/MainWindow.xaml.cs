using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace MBar
{
    public partial class MainWindow : Window
    {
        static readonly (string hex, string name)[] Palette = { ("#101114", "Đen"), ("#F0F1F4", "Trắng"), ("#1C3A6E", "Xanh đậm"), ("#6E181E", "Đỏ đậm") };
        static readonly string[] AppColors = { "#9A7BFF", "#31A8FF", "#2FD07A", "#F4C542", "#E8825A", "#D9DCE2", "#4A90E2", "#F0647A", "#FFB347", "#37AEE2" };

        Settings S => App.Current.Settings;
        bool _syncing;
        Updater.Release _release;

        public MainWindow()
        {
            InitializeComponent();
            foreach (var (hex, name) in Palette)
            {
                var r = new RadioButton { Style = (Style)FindResource("Swatch"), Background = Brush(hex), Tag = hex, ToolTip = name, GroupName = "c" };
                System.Windows.Automation.AutomationProperties.SetName(r, name);
                r.Checked += (o, e) => Edit(() => S.Color = hex);
                Colors.Children.Add(r);
            }
            for (int i = 0; i < AppColors.Length; i++)
            {
                var g = new Grid { Width = 36 };
                g.Children.Add(new Border { Width = 20, Height = 20, CornerRadius = new CornerRadius(5), Background = Brush(AppColors[i]) });
                if (i % 3 == 0) g.Children.Add(new Border { Height = 2, Margin = new Thickness(4, 0, 4, 0), VerticalAlignment = VerticalAlignment.Bottom, Background = Brush("#8CC8FF") });
                PvApps.Children.Add(g);
            }
            PvClock.Text = DateTime.Now.ToString("h:mm tt\nM/d/yyyy", System.Globalization.CultureInfo.InvariantCulture);

            Bind(CStart, v => S.CenterStart = v); Bind(CApps, v => S.CenterApps = v); Bind(CTray, v => S.CenterTray = v);
            Bind(Solid, v => S.SolidWhenMaximized = v); Bind(MenuC, v => S.MenuCenter = v); Bind(Trim, v => S.TrimSides = v); Bind(All, v => S.AllMonitors = v);
            Auto.Click += (o, e) => { try { Settings.AutoStart = Auto.IsChecked == true; } catch { Auto.IsChecked = Settings.AutoStart; } };
            Gap.ValueChanged += (o, e) => Edit(() => S.Gap = (int)Gap.Value);
            Off.ValueChanged += (o, e) => Edit(() => S.Offset = (int)Off.Value);
            Op.ValueChanged += (o, e) => Edit(() => S.Transparency = (int)Op.Value);
            Rad.ValueChanged += (o, e) => Edit(() => S.Corner = (int)Rad.Value);
            Off.MouseDoubleClick += (o, e) => Off.Value = 0;
            KClear.Checked += (o, e) => Edit(() => S.Blur = false);
            KBlur.Checked += (o, e) => Edit(() => S.Blur = true);

            Sync();
            Loaded += (o, e) => Draw(false);
        }

        static SolidColorBrush Brush(string hex) => new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        void Bind(CheckBox c, Action<bool> set) => c.Click += (o, e) => Edit(() => set(c.IsChecked == true));

        void Edit(Action a)
        {
            if (_syncing) return;
            a();
            S.Enabled = true;   // chỉnh gì là M Bar hoạt động lại ngay
            App.Current.Changed();
            Draw(true);
        }

        /// <summary>Đưa thiết lập lên giao diện.</summary>
        public void Sync()
        {
            _syncing = true;
            CStart.IsChecked = S.CenterStart; CApps.IsChecked = S.CenterApps; CTray.IsChecked = S.CenterTray;
            Solid.IsChecked = S.SolidWhenMaximized; All.IsChecked = S.AllMonitors; Auto.IsChecked = Settings.AutoStart;
            Gap.Value = S.Gap; Off.Value = S.Offset; Op.Value = S.Transparency;
            Trim.IsChecked = S.TrimSides; MenuC.IsChecked = S.MenuCenter; Rad.Value = S.Corner;
            KClear.IsChecked = !S.Blur; KBlur.IsChecked = S.Blur;
            foreach (RadioButton r in Colors.Children) r.IsChecked = string.Equals((string)r.Tag, S.Color, StringComparison.OrdinalIgnoreCase);
            _syncing = false;
            Draw(true);
        }

        void Draw(bool animate)
        {
            GapV.Text = S.Gap + " px";
            OffV.Text = S.Offset == 0 ? "Chính giữa" : (S.Offset < 0 ? "Trái " : "Phải ") + Math.Abs(S.Offset) + "%";
            RadV.Text = S.Corner + " px";
            Rad.IsEnabled = S.TrimSides; Rad.Opacity = S.TrimSides ? 1 : .4;
            OpV.Text = S.Transparency + "%";
            Status.Text = S.Enabled ? "Đang chạy" : "Đang dùng taskbar gốc";
            Toggle.Content = S.Enabled ? "Trả về taskbar gốc" : "Bật lại M Bar";

            var s = S.Enabled ? S : new Settings { CenterStart = false, CenterApps = false, CenterTray = false, Transparency = 0, TrimSides = false };
            PvApps.UpdateLayout(); PvTray.UpdateLayout();
            double w = Pv.ActualWidth;
            if (w > 0)
            {
                var p = BarLayout.Compute(w, PvStart.ActualWidth, PvApps.ActualWidth, PvTray.ActualWidth, s, 1);
                Slide(PvStart, p.Start, animate); Slide(PvApps, p.Apps, animate); Slide(PvTray, p.Tray, animate);
                Geometry clip = null;
                if (s.TrimSides)
                {
                    var g = new GeometryGroup { FillRule = FillRule.Nonzero };
                    foreach (var q in p.Segments(w, PvStart.ActualWidth, PvApps.ActualWidth, PvTray.ActualWidth, s, 1))
                        g.Children.Add(new RectangleGeometry(new Rect(q.Left, 0, q.Right - q.Left, 44 + s.Corner), s.Corner, s.Corner));
                    clip = g;
                }
                PvBack.Clip = clip;
            }

            bool solid = s.SolidWhenMaximized && MaxWin.Visibility == Visibility.Visible;
            double op = solid ? 1 : 1 - s.Transparency / 100.0;
            var c = (Color)ColorConverter.ConvertFromString(s.Color);
            c.A = (byte)Math.Round(255 * op);
            PvBg.Background = new SolidColorBrush(c);
            PvBlur.Visibility = s.Blur ? Visibility.Visible : Visibility.Collapsed;
            PvLogo.Fill = Brushes.White;
            foreach (var x in PvTray.Children)
                if (x is Path path) path.Stroke = Brushes.White; else if (x is TextBlock t) t.Foreground = Brushes.White;
        }

        static void Slide(FrameworkElement e, double x, bool animate)
        {
            if (!animate || !SystemParameters.ClientAreaAnimation) { e.BeginAnimation(Canvas.LeftProperty, null); Canvas.SetLeft(e, x); return; }
            if (double.IsNaN(Canvas.GetLeft(e))) Canvas.SetLeft(e, x);
            e.BeginAnimation(Canvas.LeftProperty, new DoubleAnimation(x, TimeSpan.FromMilliseconds(350)) { EasingFunction = new QuinticEase() });
        }

        void Close_Click(object o, RoutedEventArgs e) => Close();
        void Min_Click(object o, RoutedEventArgs e) => WindowState = WindowState.Minimized;

        void Peek_Click(object o, RoutedEventArgs e)
        {
            bool show = MaxWin.Visibility != Visibility.Visible;
            MaxWin.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            Peek.Content = show ? "Thu nhỏ cửa sổ" : "Thử phóng to cửa sổ";
            Draw(false);
        }

        async void Check_Click(object o, RoutedEventArgs e)
        {
            Check.IsEnabled = false;
            try
            {
                Status.Text = "Đang ghi. Bạn kéo thử một cửa sổ bất kỳ qua lại trong 10 giây.";
                var text = await Diagnostics.Record(S, 10, n => Check.Content = "Đang ghi " + n);
                bool copied = true;
                try { Clipboard.SetDataObject(text, true); } catch (System.Runtime.InteropServices.ExternalException) { copied = false; }
                Status.Text = copied ? "Đã copy báo cáo. Dán (Ctrl+V) vào khung chat để gửi." : "Đã lưu báo cáo, copy từ cửa sổ Notepad vừa mở.";
                Process.Start("notepad.exe", "\"" + Diagnostics.FilePath + "\"");
            }
            catch (Exception x)
            {
                Log.Write(x.ToString());
                Status.Text = "Không ghi được báo cáo. Bấm Kiểm tra lỗi để thử lại.";
            }
            Check.Content = "Kiểm tra lỗi";
            Check.IsEnabled = true;
        }

        void Toggle_Click(object o, RoutedEventArgs e)
        {
            S.Enabled = !S.Enabled;
            App.Current.Changed();
            Draw(true);
        }

        async void Upd_Click(object o, RoutedEventArgs e)
        {
            Upd.IsEnabled = false;
            Latest.Visibility = Install.Visibility = Visibility.Collapsed;
            UpdSpin.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 360, TimeSpan.FromSeconds(.8)) { RepeatBehavior = RepeatBehavior.Forever });
            try
            {
                _release = await Updater.Check();
                UpdIcon.Stroke = (Brush)FindResource("Green");
                if (_release == null)
                {
                    Latest.Visibility = Visibility.Visible;
                    var pop = new DoubleAnimation(0, 1, TimeSpan.FromSeconds(.32)) { EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut } };
                    Latest.RenderTransform.BeginAnimation(ScaleTransform.ScaleXProperty, pop);
                    Latest.RenderTransform.BeginAnimation(ScaleTransform.ScaleYProperty, pop);
                    Upd.ToolTip = "Kiểm tra cập nhật · Đã là bản mới nhất";
                    Status.Text = "Phiên bản " + Updater.Current;
                }
                else
                {
                    Install.Content = "Cập nhật lên " + _release.Version;
                    Install.IsEnabled = true;
                    Install.Visibility = Visibility.Visible;
                    Upd.ToolTip = "Có bản mới " + _release.Version;
                    Status.Text = "Có bản mới " + _release.Version + ", đang dùng " + Updater.Current;
                }
            }
            catch (Exception)
            {
                UpdIcon.Stroke = (Brush)FindResource("Text");
                Status.Text = "Không kiểm tra được bản cập nhật. Kiểm tra mạng rồi thử lại.";
            }
            UpdSpin.BeginAnimation(RotateTransform.AngleProperty, null);
            Upd.IsEnabled = true;
        }

        async void Install_Click(object o, RoutedEventArgs e)
        {
            Install.IsEnabled = Upd.IsEnabled = false;
            try
            {
                var file = await Updater.Download(_release, p => Install.Content = "Đang tải " + p + "%");
                Process.Start(new ProcessStartInfo(file, "/SILENT /SUPPRESSMSGBOXES /NORESTART") { UseShellExecute = true });
                App.Current.Quit();
            }
            catch (Exception)
            {
                Install.Content = "Thử tải lại";
                Install.IsEnabled = Upd.IsEnabled = true;
                Status.Text = "Chưa tải được bản cập nhật. Kiểm tra mạng rồi thử lại.";
            }
        }
    }
}
