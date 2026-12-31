using System;
using System.IO;

namespace MBar
{
    /// <summary>Nhật ký ngắn để tìm lỗi, nằm cạnh file thiết lập. Mỗi lần chạy ghi tối đa 200 dòng.</summary>
    static class Log
    {
        static readonly string FilePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "M Bar", "log.txt");
        static readonly object Lock = new object();
        static int _lines;
        static string _last;

        public static void Write(string s)
        {
            lock (Lock)
            {
                if (s == _last || _lines >= 200) return;
                _last = s;
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                    var line = DateTime.Now.ToString("HH:mm:ss.fff ") + s + Environment.NewLine;
                    if (_lines++ == 0) File.WriteAllText(FilePath, line); else File.AppendAllText(FilePath, line);
                }
                catch { }
            }
        }
    }
}
