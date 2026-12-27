using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Web.Script.Serialization;

namespace PinyinTelex
{
    sealed class Update { public Version Version; public string Url, Sha256; }

    /// <summary>Tìm bản mới trên GitHub Releases, tải về cạnh file đang chạy rồi thay thế.</summary>
    static class Updater
    {
        const string Repo = "duongcongnha/PinyinTelex";
        const string Asset = "PinyinTelex.exe";

        public static Version Current { get { return Short(Assembly.GetExecutingAssembly().GetName().Version); } }

        static Version Short(Version v) { return new Version(v.Major, v.Minor, Math.Max(v.Build, 0)); }
        static string NewFile(string exe) { return Path.ChangeExtension(exe, ".new.exe"); }
        static string OldFile(string exe) { return Path.ChangeExtension(exe, ".old.exe"); }

        /// <summary>Null nếu đang dùng bản mới nhất. Lỗi mạng thì ném ngoại lệ.</summary>
        public static Update Check(Version current)
        {
            string json;
            using (var web = Client()) json = web.DownloadString("https://api.github.com/repos/" + Repo + "/releases/latest");
            var release = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(json);

            Version version;
            if (!Version.TryParse(((string)release["tag_name"]).TrimStart('v'), out version)) return null;
            version = Short(version);
            if (version <= current) return null;

            foreach (Dictionary<string, object> asset in (object[])release["assets"])
            {
                if ((string)asset["name"] != Asset) continue;
                object digest;
                asset.TryGetValue("digest", out digest);
                string url = (string)asset["browser_download_url"], sha = digest as string;
                if (sha == null || !sha.StartsWith("sha256:") ||
                    !url.StartsWith("https://github.com/" + Repo + "/releases/download/", StringComparison.OrdinalIgnoreCase))
                    break;
                return new Update { Version = version, Url = url, Sha256 = sha.Substring(7) };
            }
            throw new InvalidDataException("Bản " + version + " chưa có file tải về hợp lệ.");
        }

        /// <summary>Tải về và kiểm tra, chưa đụng tới file đang chạy.</summary>
        public static void Download(Update update, string exe)
        {
            byte[] data;
            using (var web = Client()) data = web.DownloadData(update.Url);
            string hash;
            using (var sha = SHA256.Create()) hash = BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "");
            if (!hash.Equals(update.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("File tải về không khớp mã kiểm tra.");

            string file = NewFile(exe);
            File.WriteAllBytes(file, data);
            var name = AssemblyName.GetAssemblyName(file);
            // sai số phiên bản thì cập nhật xong vẫn thấy có bản mới, lặp mãi
            if (name.Name != "PinyinTelex" || Short(name.Version) != update.Version)
            {
                File.Delete(file);
                throw new InvalidDataException("File tải về không đúng phiên bản " + update.Version + ".");
            }
        }

        /// <summary>Windows cho đổi tên file exe đang chạy, nên không cần chương trình phụ.</summary>
        public static void Install(string exe)
        {
            File.Delete(OldFile(exe));
            File.Move(exe, OldFile(exe));
            try { File.Move(NewFile(exe), exe); }
            catch { File.Move(OldFile(exe), exe); throw; }
        }

        /// <summary>Bản mới không mở được: trả lại bản cũ.</summary>
        public static void Rollback(string exe)
        {
            File.Delete(exe);
            File.Move(OldFile(exe), exe);
        }

        public static void Cleanup(string exe)
        {
            foreach (string file in new[] { OldFile(exe), NewFile(exe) })
                try { File.Delete(file); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
        }

        static WebClient Client()
        {
            var web = new WebClient { Encoding = System.Text.Encoding.UTF8 };
            web.Headers[HttpRequestHeader.UserAgent] = "PinyinTelex";       // GitHub bắt buộc có
            return web;
        }
    }
}
