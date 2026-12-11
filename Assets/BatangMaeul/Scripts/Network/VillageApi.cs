using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine.Networking;

namespace BatangMaeul
{
    public sealed class VillageApi
    {
        public const string PublicAddress = "https://13.51.242.46";
        readonly string address;
        public string Token { private get; set; }
        public event Action LoginExpired;

        public VillageApi(string baseAddress = PublicAddress)
        {
            var uri = new Uri(baseAddress);
            bool secure = uri.Scheme == "https";
#if UNITY_EDITOR || ELF_NETWORK_QA
            secure |= uri.Scheme == "http" && uri.IsLoopback;
#endif
            if (!secure) throw new ArgumentException("HTTPS 주소가 필요합니다.");
            address = baseAddress.TrimEnd('/') + "/api/v1";
        }

        public async Task<JToken> Json(string method, string path, object body = null)
        {
            using var req = new UnityWebRequest(address + path, method);
            req.downloadHandler = new DownloadHandlerBuffer();
            if (body != null)
            {
                req.uploadHandler = new UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(body)));
                req.SetRequestHeader("Content-Type", "application/json");
            }
            await Send(req);
            return JToken.Parse(req.downloadHandler.text);
        }

        public async Task Upload(string path, string file, string requestId)
        {
            using var req = new UnityWebRequest(address + path, "POST");
            req.uploadHandler = new UploadHandlerFile(file);
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/octet-stream");
            req.SetRequestHeader("X-File-Name", Uri.EscapeDataString(Path.GetFileName(file)));
            req.SetRequestHeader("Idempotency-Key", requestId);
            await Send(req, 180);
        }

        public async Task Download(string path, string temporary)
        {
            using var req = new UnityWebRequest(address + path, "GET");
            req.downloadHandler = new DownloadHandlerFile(temporary) { removeFileOnAbort = true };
            await Send(req, 180);
        }

        async Task Send(UnityWebRequest req, int timeout = 20)
        {
            req.timeout = timeout;
            req.redirectLimit = 0;
            if (!string.IsNullOrEmpty(Token)) req.SetRequestHeader("Authorization", "Bearer " + Token);
            var operation = req.SendWebRequest();
            while (!operation.isDone) await Task.Yield();
            if (req.result == UnityWebRequest.Result.Success) return;
            if (req.responseCode == 401 && !string.IsNullOrEmpty(Token)) LoginExpired?.Invoke();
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
            throw new IOException("서버 요청 실패 (" + req.responseCode + ") " + detail);
        }
    }
}
