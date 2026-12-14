using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine.Networking;

namespace BatangMaeul
{
    public sealed class VillageApi
    {
#if ELF_MEETING_LAB
        public const string PublicAddress = "http://127.0.0.1:18146";
#else
        public const string PublicAddress = "https://13.51.242.46";
#endif
        readonly string address;
        public string Token { private get; set; }
#if ELF_MEETING_LAB
        internal string MeetingSession => Token;
#endif
        string refreshToken;
        DateTime renewAt = DateTime.MaxValue;
        readonly SemaphoreSlim renewal = new SemaphoreSlim(1, 1);
        public event Action LoginExpired;

        public VillageApi(string baseAddress = PublicAddress)
        {
            var uri = new Uri(baseAddress);
            bool secure = uri.Scheme == "https";
#if UNITY_EDITOR || ELF_NETWORK_QA || ELF_MEETING_LAB
            secure |= uri.Scheme == "http" && uri.IsLoopback;
#endif
            if (!secure) throw new ArgumentException("HTTPS 주소가 필요합니다.");
            address = baseAddress.TrimEnd('/') + "/api/v1";
        }

        public void SetSession(JToken auth)
        {
            refreshToken = (string)auth["refresh_token"];
            SetAccess(auth);
        }

        void SetAccess(JToken auth)
        {
            Token = (string)auth["access_token"];
            int seconds = (int)auth["expires_in"];
            renewAt = DateTime.UtcNow.AddSeconds(seconds - Math.Min(60, seconds / 4));
        }

        void Expire()
        {
            if (Token == null) return;
            Token = refreshToken = null;
            LoginExpired?.Invoke();
        }

        UnityWebRequest JsonRequest(string method, string path, object body)
        {
            var req = new UnityWebRequest(address + path, method);
            req.downloadHandler = new DownloadHandlerBuffer();
            if (body != null)
            {
                req.uploadHandler = new UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(body)));
                req.SetRequestHeader("Content-Type", "application/json");
            }
            return req;
        }

        public async Task<JToken> Json(string method, string path, object body = null)
        {
            bool anonymous = path == "/auth/login" || path == "/auth/register";
            using var req = await Request(() => JsonRequest(method, path, body), !anonymous);
            return JToken.Parse(req.downloadHandler.text);
        }

        public async Task Upload(string path, string file, string requestId)
        {
            using var response = await Request(() => {
                var req = new UnityWebRequest(address + path, "POST");
                req.uploadHandler = new UploadHandlerFile(file);
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/octet-stream");
                req.SetRequestHeader("X-File-Name", Uri.EscapeDataString(Path.GetFileName(file)));
                req.SetRequestHeader("Idempotency-Key", requestId);
                return req;
            }, true, 180);
        }

        public async Task Download(string path, string temporary)
        {
            using var response = await Request(() => new UnityWebRequest(address + path, "GET") {
                downloadHandler = new DownloadHandlerFile(temporary) { removeFileOnAbort = true }
            }, true, 180);
        }

        sealed class Unauthorized : IOException
        {
            public Unauthorized(string message) : base(message) { }
        }

        async Task Renew(string rejected = null)
        {
            if (refreshToken == null) return;
            await renewal.WaitAsync();
            try
            {
                if (refreshToken == null || (DateTime.UtcNow < renewAt && (rejected == null || rejected != Token))) return;
                string session = refreshToken;
                using var req = JsonRequest("POST", "/auth/refresh", new { refresh_token = session });
                try { await Send(req, null, 20); }
                catch (Unauthorized) { if (session == refreshToken) Expire(); throw; }
                if (session == refreshToken) SetAccess(JToken.Parse(req.downloadHandler.text));
            }
            finally { renewal.Release(); }
        }

        async Task<UnityWebRequest> Request(Func<UnityWebRequest> create, bool authenticated, int timeout = 20)
        {
            if (authenticated && DateTime.UtcNow >= renewAt) await Renew();
            for (int attempt = 0; ; attempt++)
            {
                string access = authenticated ? Token : null;
                if (authenticated && access == null) throw new IOException("로그인해 주세요.");
                var req = create();
                try { await Send(req, access, timeout); return req; }
                catch (Unauthorized)
                {
                    req.Dispose();
                    if (!authenticated) throw;
                    if (attempt == 0 && refreshToken != null) { await Renew(access); continue; }
                    if (access == Token) Expire();
                    throw;
                }
                catch { req.Dispose(); throw; }
            }
        }

        static async Task Send(UnityWebRequest req, string access, int timeout)
        {
            req.timeout = timeout;
            req.redirectLimit = 0;
            if (access != null) req.SetRequestHeader("Authorization", "Bearer " + access);
            var operation = req.SendWebRequest();
            while (!operation.isDone) await Task.Yield();
            if (req.result == UnityWebRequest.Result.Success) return;
            string detail = req.error;
            if (req.downloadHandler is DownloadHandlerBuffer buffer)
            {
                try
                {
                    var reason = JObject.Parse(buffer.text)["detail"];
                    if (reason is JArray) throw new IOException("입력한 내용을 확인해 주세요.");
                    detail = (string)reason ?? detail;
                    if (detail == "invalid_credentials") throw new IOException("아이디 또는 비밀번호를 확인해 주세요.");
                    if (detail == "username_taken") throw new IOException("이미 사용 중인 아이디입니다.");
                }
                catch (JsonException) { }
            }
            if (req.responseCode == 401) throw new Unauthorized("로그인 세션이 만료됐어요.");
            throw new IOException("서버 요청 실패 (" + req.responseCode + ") " + detail);
        }
    }
}
