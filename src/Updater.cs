using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace WarpSpeedChic
{
    class Release
    {
        public Version Version;
        public string Url;
        public string Sha256;
    }

    // The only code in the app that uses the network, and it only talks to GitHub.
    static class Updater
    {
        public const string ReleasesPage = "https://github.com/renanlims/WarpSpeedChic/releases/latest";
        const string LatestRelease = "https://api.github.com/repos/renanlims/WarpSpeedChic/releases/latest";
        const string DownloadPrefix = "https://github.com/renanlims/WarpSpeedChic/releases/download/";
        const string AssetName = "WarpSpeedChic.exe";

        class Client : WebClient
        {
            public Client()
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                Headers[HttpRequestHeader.UserAgent] = "WarpSpeedChic";
            }

            protected override WebRequest GetWebRequest(Uri address)
            {
                var request = base.GetWebRequest(address);
                request.Timeout = 10000;
                return request;
            }
        }

        class ReleaseData
        {
            public string tag_name;
            public List<AssetData> assets;
        }

        class AssetData
        {
            public string name;
            public string digest;
            public string browser_download_url;
        }

        // Null when offline or when there is no usable release.
        public static Release Check()
        {
            try
            {
                using (var client = new Client()) return ParseRelease(client.DownloadString(LatestRelease));
            }
            catch (WebException) { return null; }
        }

        public static void Download(string url, string file)
        {
            using (var client = new Client()) client.DownloadFile(url, file);
        }

        public static Release ParseRelease(string json)
        {
            ReleaseData data;
            try { data = new JavaScriptSerializer().Deserialize<ReleaseData>(json); }
            catch (ArgumentException) { return null; }
            catch (InvalidOperationException) { return null; }
            if (data == null || data.tag_name == null || data.assets == null) return null;

            Version version;
            var asset = data.assets.FirstOrDefault(a => a != null && a.name == AssetName);
            if (asset == null || !Version.TryParse(data.tag_name.TrimStart('v'), out version)) return null;
            var hash = Regex.Match(asset.digest ?? "", "^sha256:([0-9a-fA-F]{64})$");
            if (!hash.Success || !(asset.browser_download_url ?? "").StartsWith(DownloadPrefix, StringComparison.Ordinal)) return null;
            return new Release { Version = version, Url = asset.browser_download_url, Sha256 = hash.Groups[1].Value };
        }

        public static bool IsNewer(Release release, Version current)
        {
            // "1.2.0" and "1.2.0.0" are the same release, but Version treats a missing part as lower.
            return release != null && release.Version > new Version(current.Major, current.Minor, Math.Max(0, current.Build));
        }

        // Throws and leaves the program as it was if anything goes wrong.
        public static void Install(Release release, string exePath, Action<string, string> download)
        {
            var fresh = exePath + ".new";
            var old = exePath + ".old";
            try
            {
                download(release.Url, fresh);
                if (!HashOf(fresh).Equals(release.Sha256, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("The download does not match the published release.");
                File.Delete(old);
                File.Move(exePath, old); // Windows lets a running program be renamed, but not overwritten
                try { File.Move(fresh, exePath); }
                catch
                {
                    File.Move(old, exePath);
                    throw;
                }
            }
            finally { File.Delete(fresh); }
        }

        public static void CleanUp(string exePath)
        {
            foreach (var leftover in new[] { exePath + ".old", exePath + ".new" })
            {
                try { File.Delete(leftover); }
                catch (IOException) { } // the old version may still be closing; the next start gets it
                catch (UnauthorizedAccessException) { }
            }
        }

        static string HashOf(string file)
        {
            using (var sha = SHA256.Create())
            using (var stream = File.OpenRead(file))
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
        }
    }
}
