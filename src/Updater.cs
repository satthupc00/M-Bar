using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace MBar
{
    /// <summary>Kiểm tra và tải bản mới từ GitHub Releases. Chỉ chạy khi người dùng bấm nút.</summary>
    public static class Updater
    {
        public class Release { public Version Version; public string Url, Sha256; }

        const string Api = "https://api.github.com/repos/satthupc00/M-Bar/releases/latest";
        static readonly HttpClient Http = Create();

        static HttpClient Create()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var c = new HttpClient();
            c.DefaultRequestHeaders.UserAgent.ParseAdd("M-Bar");
            return c;
        }

        public static Version Current
        {
            get { var v = typeof(Updater).Assembly.GetName().Version; return new Version(v.Major, v.Minor, v.Build); }
        }

        /// <returns>Bản mới, hoặc null nếu đang dùng bản mới nhất.</returns>
        public static async Task<Release> Check()
        {
            var json = await Http.GetStringAsync(Api);
            var o = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(json);
            var v = Version.Parse(((string)o["tag_name"]).TrimStart('v'));
            if (v <= Current) return null;
            var asset = ((IEnumerable)o["assets"]).Cast<Dictionary<string, object>>()
                .First(a => ((string)a["name"]).EndsWith(".exe", StringComparison.OrdinalIgnoreCase));
            var digest = asset.TryGetValue("digest", out var d) ? d as string : null;
            if (digest == null || !digest.StartsWith("sha256:")) throw new InvalidDataException("Thiếu mã kiểm tra");
            return new Release { Version = v, Url = (string)asset["browser_download_url"], Sha256 = digest.Substring(7) };
        }

        public static async Task<string> Download(Release r, Action<int> progress)
        {
            var dir = Path.Combine(Path.GetTempPath(), "M Bar " + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            var file = Path.Combine(dir, "M-Bar-Setup.exe");
            using (var res = await Http.GetAsync(r.Url, HttpCompletionOption.ResponseHeadersRead))
            {
                res.EnsureSuccessStatusCode();
                long total = res.Content.Headers.ContentLength ?? 0, done = 0;
                using (var src = await res.Content.ReadAsStreamAsync())
                using (var dst = File.Create(file))
                {
                    var buf = new byte[81920];
                    int n;
                    while ((n = await src.ReadAsync(buf, 0, buf.Length)) > 0)
                    {
                        await dst.WriteAsync(buf, 0, n);
                        done += n;
                        if (total > 0) progress((int)(done * 100 / total));
                    }
                }
            }
            using (var sha = SHA256.Create())
            using (var f = File.OpenRead(file))
                if (!BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "").Equals(r.Sha256, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("File tải về bị lỗi");
            return file;
        }
    }
}
