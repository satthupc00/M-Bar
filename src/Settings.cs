using System;
using System.IO;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace MBar
{
    public class Settings
    {
        public bool Enabled { get; set; } = true;
        public bool CenterStart { get; set; } = true;
        public bool CenterApps { get; set; } = true;
        public bool CenterTray { get; set; } = true;
        public int Gap { get; set; } = 24;
        public int Offset { get; set; } = 0;
        public bool Blur { get; set; } = false;
        public int Transparency { get; set; } = 70;
        public string Color { get; set; } = "#101114";
        public bool SolidWhenMaximized { get; set; } = true;
        public bool TrimSides { get; set; } = true;
        public int Corner { get; set; } = 10;
        public bool MenuCenter { get; set; } = true;
        public bool AllMonitors { get; set; } = true;

        static string FilePath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "M Bar", "settings.json");

        public Settings Clone() => (Settings)MemberwiseClone();

        public static Settings Load(out bool firstRun)
        {
            firstRun = !File.Exists(FilePath);
            try
            {
                if (!firstRun)
                {
                    var s = new JavaScriptSerializer().Deserialize<Settings>(File.ReadAllText(FilePath));
                    if (s != null)
                    {
                        s.Gap = Clamp(s.Gap, 0, 120);
                        s.Offset = Clamp(s.Offset, -100, 100);
                        s.Corner = Clamp(s.Corner, 0, 20);
                        s.Transparency = Clamp(s.Transparency, 0, 100);
                        System.Windows.Media.ColorConverter.ConvertFromString(s.Color);
                        return s;
                    }
                }
            }
            catch { /* file hỏng: dùng mặc định */ }
            return new Settings();
        }

        static int Clamp(int v, int a, int b) => Math.Max(a, Math.Min(b, v));

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                var tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, new JavaScriptSerializer().Serialize(this));
                File.Copy(tmp, FilePath, true);
                File.Delete(tmp);
            }
            catch { }
        }

        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        public static bool AutoStart
        {
            get { using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k?.GetValue("M Bar") != null; }
            set
            {
                using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
                    if (value) k.SetValue("M Bar", "\"" + System.Reflection.Assembly.GetExecutingAssembly().Location + "\" --tray");
                    else k.DeleteValue("M Bar", false);
            }
        }
    }
}
