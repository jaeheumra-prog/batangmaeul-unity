using System;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace BatangMaeul
{
    // Only stable releases and their version-matched installer in this repository are eligible.
    public sealed class WindowsUpdate
    {
        const string Repo = "jaeheumra-prog/batangmaeul-unity";
        const long MaxSize = 512L * 1024 * 1024;
        static readonly HttpClient Client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            Timeout = Timeout.InfiniteTimeSpan
        };

        public string VersionText { get; }
        public string FileName { get; }
        readonly Uri download;
        readonly string sha256;
        readonly long size;

        WindowsUpdate(Version version, string name, Uri url, string hash, long bytes)
        {
            VersionText = version.ToString();
            FileName = name;
            download = url;
            sha256 = hash;
            size = bytes;
        }

        public static async Task<WindowsUpdate> Check(string installed, CancellationToken token)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(8));
            using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.github.com/repos/" + Repo + "/releases/latest");
            request.Headers.UserAgent.ParseAdd("BatangMaeul-Updater/1.0");
            using var response = await Client.SendAsync(request, timeout.Token);
            response.EnsureSuccessStatusCode();
            return FromRelease(JObject.Parse(await response.Content.ReadAsStringAsync()), installed);
        }

        public static WindowsUpdate FromRelease(JObject release, string installed)
        {
            if ((bool?)release["draft"] != false || (bool?)release["prerelease"] != false) return null;
            var tag = (string)release["tag_name"];
            if (tag == null || !tag.StartsWith("v", StringComparison.Ordinal) ||
                !Version.TryParse(tag.Substring(1), out var latest) || tag != "v" + latest ||
                !Version.TryParse(installed, out var current) || latest <= current) return null;

            string name = "BatangMaeul-Setup-x64-" + tag + ".exe";
            string url = "https://github.com/" + Repo + "/releases/download/" + tag + "/" + name;
            foreach (var asset in release["assets"] as JArray ?? new JArray())
            {
                if ((string)asset["name"] != name || (string)asset["browser_download_url"] != url) continue;
                string digest = (string)asset["digest"];
                long bytes = (long?)asset["size"] ?? 0;
                if (digest == null || digest.Length != 71 || !digest.StartsWith("sha256:", StringComparison.Ordinal)
                    || bytes < 1 || bytes > MaxSize) continue;
                string hash = digest.Substring(7);
                if (!Array.TrueForAll(hash.ToCharArray(), Uri.IsHexDigit)) continue;
                return new WindowsUpdate(latest, name, new Uri(url), hash, bytes);
            }
            return null;
        }

        static bool TrustedDownload(Uri uri)
        {
            return uri.IsAbsoluteUri && uri.Scheme == "https" && uri.IsDefaultPort && uri.UserInfo.Length == 0 &&
                (uri.Host == "github.com" || uri.Host == "release-assets.githubusercontent.com" ||
                 uri.Host == "objects.githubusercontent.com");
        }

        async Task<HttpResponseMessage> OpenDownload(CancellationToken token)
        {
            Uri target = download;
            for (int redirects = 0; redirects <= 5 && TrustedDownload(target); redirects++)
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, target);
                request.Headers.UserAgent.ParseAdd("BatangMaeul-Updater/1.0");
                var response = await Client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
                if (response.StatusCode == System.Net.HttpStatusCode.OK) return response;
                using (response)
                {
                    if ((int)response.StatusCode < 300 || (int)response.StatusCode >= 400 ||
                        response.Headers.Location == null) break;
                    target = new Uri(target, response.Headers.Location);
                }
            }
            throw new IOException("설치 파일을 내려받을 수 없습니다.");
        }

        public async Task<string> Download(string cache, IProgress<float> progress, CancellationToken token)
        {
            Directory.CreateDirectory(cache);
            string destination = Path.Combine(cache, FileName);
            string partial = Path.Combine(cache, Guid.NewGuid().ToString("N") + ".partial");
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                timeout.CancelAfter(TimeSpan.FromMinutes(5));
                using var response = await OpenDownload(timeout.Token).ConfigureAwait(false);
                using var input = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
                using var hash = SHA256.Create();
                long received = 0;
                byte[] buffer = new byte[81920];
                using (var file = new FileStream(partial, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    int count;
                    while ((count = await input.ReadAsync(buffer, 0, buffer.Length, timeout.Token).ConfigureAwait(false)) > 0)
                    {
                        received += count;
                        if (received > size) throw new InvalidDataException();
                        hash.TransformBlock(buffer, 0, count, buffer, 0);
                        await file.WriteAsync(buffer, 0, count, timeout.Token).ConfigureAwait(false);
                        progress?.Report((float)received / size);
                    }
                }
                hash.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
                string actual = BitConverter.ToString(hash.Hash).Replace("-", "");
                if (received != size || !string.Equals(actual, sha256, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("설치 파일 검증에 실패했습니다.");

                // Preserve Windows' normal downloaded-app checks when opening the installer.
                MarkInternetDownload(partial);
                if (File.Exists(destination)) File.Replace(partial, destination, null);
                else File.Move(partial, destination);
                return destination;
            }
            finally { if (File.Exists(partial)) File.Delete(partial); }
        }

        void MarkInternetDownload(string path)
        {
            // Unity's Mono FileStream rejects NTFS stream names. Use the Windows file API.
            IntPtr handle = CreateFileW(path + ":Zone.Identifier", 0x40000000, 0, IntPtr.Zero, 2, 0, IntPtr.Zero);
            if (handle == new IntPtr(-1)) throw new IOException("다운로드 출처를 저장할 수 없습니다.");
            try
            {
                byte[] zone = Encoding.ASCII.GetBytes("[ZoneTransfer]\r\nZoneId=3\r\nHostUrl=" + download.AbsoluteUri + "\r\n");
                if (!WriteFile(handle, zone, zone.Length, out int written, IntPtr.Zero) || written != zone.Length)
                    throw new IOException("다운로드 출처를 저장할 수 없습니다.");
            }
            finally { CloseHandle(handle); }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        static extern IntPtr CreateFileW(string file, uint access, uint share, IntPtr security,
            uint disposition, uint flags, IntPtr template);
        [DllImport("kernel32.dll", ExactSpelling = true)]
        static extern bool WriteFile(IntPtr file, byte[] data, int size, out int written, IntPtr overlapped);
        [DllImport("kernel32.dll", ExactSpelling = true)]
        static extern bool CloseHandle(IntPtr handle);
    }
}
