using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows;

namespace StillNotch
{
    internal static class Updates
    {
        private const string AssetName = "StillNotch.exe";
        private const string StagePrefix = ".stillnotch-update-";
        private const string HelperName = "Updater.exe";
        private const int MaxMetadata = 512 * 1024;
        private const int MaxAsset = 20 * 1024 * 1024;

        internal sealed class StagedUpdate
        {
            internal string Folder;
            internal string Digest;

            internal void Start(bool restart)
            {
                string helper = Path.Combine(Folder, HelperName);
                File.Copy(Program.Exe, helper, true);

                string filename = Path.GetFileName(Program.Exe);
                string processId = Process.GetCurrentProcess().Id.ToString(CultureInfo.InvariantCulture);
                string arguments = "--apply-update " + processId + " \"" + filename + "\" " + Digest;
                if (restart)
                    arguments += " --restart";
                Process.Start(new ProcessStartInfo(helper, arguments) { UseShellExecute = false });
            }
        }

        internal static StagedUpdate Download()
        {
            if (string.IsNullOrEmpty(ReleaseChannel.Repository))
                throw new InvalidOperationException("No release channel configured.");

            var api = new Uri("https://api.github.com/repos/" + ReleaseChannel.Repository + "/releases/latest");
            Dictionary<string, object> release;
            using (var response = Request(api).GetResponse())
            using (var stream = response.GetResponseStream())
            using (var body = new MemoryStream())
            {
                CopyLimited(stream, body, MaxMetadata);
                string json = System.Text.Encoding.UTF8.GetString(body.ToArray());
                release = new JavaScriptSerializer { MaxJsonLength = MaxMetadata }
                    .Deserialize<Dictionary<string, object>>(json);
            }

            string tag = (string)release["tag_name"];
            Version version;
            if (!Regex.IsMatch(tag, @"\Av\d+\.\d+\.\d+\z") ||
                !Version.TryParse(tag.Substring(1) + ".0", out version))
                throw new InvalidDataException("The update version is invalid.");
            if (version <= Program.Version)
                return null;

            foreach (Dictionary<string, object> asset in (IEnumerable)release["assets"])
            {
                if (!Equals(asset["name"], AssetName))
                    continue;

                string digest = asset["digest"] as string;
                string download = asset["browser_download_url"] as string;
                string expected = "https://github.com/" + ReleaseChannel.Repository + "/releases/download/" + tag + "/" + AssetName;
                if (digest == null || !Regex.IsMatch(digest, @"\Asha256:[0-9a-fA-F]{64}\z") ||
                    !string.Equals(download, expected, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Release verification data is missing or invalid.");

                return Stage(new Uri(download), digest.Substring(7), version);
            }

            throw new InvalidDataException("No Windows executable is attached to this release.");
        }

        private static StagedUpdate Stage(Uri url, string digest, Version version)
        {
            string folder = Path.Combine(Path.GetDirectoryName(Program.Exe), StagePrefix + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            string payload = Path.Combine(folder, AssetName);
            try
            {
                using (var response = Request(url).GetResponse())
                {
                    if (!TrustedAssetHost(response.ResponseUri))
                        throw new InvalidDataException("Unexpected download host.");
                    using (var stream = response.GetResponseStream())
                    using (var file = File.Create(payload))
                        CopyLimited(stream, file, MaxAsset);
                }

                if (!MatchesDigest(payload, digest) || AssemblyName.GetAssemblyName(payload).Version != version)
                    throw new InvalidDataException("The downloaded update did not pass verification.");
                return new StagedUpdate { Folder = folder, Digest = digest };
            }
            catch
            {
                DeleteStage(folder);
                throw;
            }
        }

        internal static void Apply(string[] args)
        {
            string folder = Path.GetDirectoryName(Program.Exe);
            if (!Regex.IsMatch(Path.GetFileName(folder), @"\A\.stillnotch-update-[0-9a-f]{32}\z") ||
                !string.Equals(Path.GetFileName(Program.Exe), HelperName, StringComparison.OrdinalIgnoreCase))
                return;

            string filename = args[2];
            if (filename != Path.GetFileName(filename) || !filename.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                return;

            string destination = Path.Combine(Path.GetDirectoryName(folder), filename);
            string payload = Path.Combine(folder, AssetName);
            try
            {
                Process original = FindProcess(int.Parse(args[1], CultureInfo.InvariantCulture));
                using (original)
                {
                    if (original != null && !original.WaitForExit(30000))
                        throw new IOException("StillNotch is still running.");
                }

                if (!MatchesDigest(payload, args[3]))
                    throw new InvalidDataException("The update did not pass final verification.");

                if (AssemblyName.GetAssemblyName(payload).Version > AssemblyName.GetAssemblyName(destination).Version)
                    File.Replace(payload, destination, Path.Combine(folder, "Previous.exe"));
                if (args.Length == 5 && args[4] == "--restart")
                    Process.Start(new ProcessStartInfo(destination) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not finish the update.\n\n" + ex.Message,
                    "StillNotch", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        internal static void CleanOldStages()
        {
            try
            {
                foreach (string folder in Directory.EnumerateDirectories(Path.GetDirectoryName(Program.Exe), StagePrefix + "*"))
                {
                    var info = new DirectoryInfo(folder);
                    if (Regex.IsMatch(info.Name, @"\A\.stillnotch-update-[0-9a-f]{32}\z") &&
                        (info.Attributes & FileAttributes.ReparsePoint) == 0 &&
                        info.CreationTimeUtc < DateTime.UtcNow.AddDays(-1))
                        DeleteStage(folder);
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private static void DeleteStage(string folder)
        {
            try
            {
                File.Delete(Path.Combine(folder, HelperName));
                File.Delete(Path.Combine(folder, AssetName));
                File.Delete(Path.Combine(folder, "Previous.exe"));
                Directory.Delete(folder);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private static Process FindProcess(int processId)
        {
            try { return Process.GetProcessById(processId); }
            catch (ArgumentException) { return null; }
        }

        private static bool MatchesDigest(string file, string expected)
        {
            using (var stream = File.OpenRead(file))
            using (var sha = SHA256.Create())
            {
                string actual = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
                return string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);
            }
        }

        private static bool TrustedAssetHost(Uri url)
        {
            return url.Scheme == Uri.UriSchemeHttps &&
                (url.Host == "github.com" || url.Host == "release-assets.githubusercontent.com" ||
                 url.Host == "objects.githubusercontent.com");
        }

        private static HttpWebRequest Request(Uri uri)
        {
            var request = (HttpWebRequest)WebRequest.Create(uri);
            request.UserAgent = "StillNotch/" + Program.Version.ToString(3);
            request.Timeout = 12000;
            request.ReadWriteTimeout = 12000;
            return request;
        }

        private static void CopyLimited(Stream source, Stream destination, int limit)
        {
            var buffer = new byte[8192];
            int total = 0;
            int read;
            while ((read = source.Read(buffer, 0, buffer.Length)) != 0)
            {
                total += read;
                if (total > limit)
                    throw new InvalidDataException("The download exceeds the size limit.");
                destination.Write(buffer, 0, read);
            }
        }
    }
}

