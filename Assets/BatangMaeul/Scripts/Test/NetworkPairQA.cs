#if ELF_NETWORK_QA || UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace BatangMaeul
{
    public sealed class NetworkPairQA : MonoBehaviour
    {
        ServerTeamLink team;
        string shared;
        string role;

        async void Start()
        {
#if ELF_NETWORK_QA
            try { await Run(Environment.GetEnvironmentVariable("ELF_QA_ROLE")); Application.Quit(0); }
            catch(Exception e) { Debug.LogError("NetworkPairQA: " + e.Message); Application.Quit(1); }
#else
            await Task.CompletedTask;
#endif
        }

        public async Task Run(string participant)
        {
            try
            {
                role = participant;
                shared = Environment.GetEnvironmentVariable("ELF_QA_DIR");
                var url = new Uri("http://127.0.0.1:8010");
                var api = new VillageApi(url.ToString());
                var user = new { username = Guid.NewGuid().ToString("N").Substring(0, 8), password = Guid.NewGuid().ToString("N") };
                await api.Json("POST", "/auth/register", user);
                var auth = await api.Json("POST", "/auth/login", user);
                api.Token = (string)auth["access_token"];
                int id;
                string code;
                if (role == "A")
                {
                    var row = await api.Json("POST", "/teams", new {team_name="Network QA", size=2});
                    code = (string)row["invite_code"];
                    id = (int)row["team_id"];
                    File.WriteAllText(Path.Combine(shared,"invite.tmp"), code);
                    File.Move(Path.Combine(shared,"invite.tmp"),Path.Combine(shared,"invite"));
                }
                else
                {
                    await Wait(() => File.Exists(Path.Combine(shared,"invite")), "invite");
                    code = File.ReadAllText(Path.Combine(shared,"invite"));
                    id = (int)(await api.Json("POST","/teams/join",new {invite_code=code}))["team_id"];
                }
                team = gameObject.AddComponent<ServerTeamLink>();
                await team.Connect(api,id,code);
                await Wait(() => team.Members.Count == 2, "roster");
                if (role == "A") await Sender(); else await Receiver();
                File.WriteAllText(Path.Combine(shared,role+".pass"),"PASS");
            }
            finally { if (team != null) team.enabled = false; }
        }

        async Task Sender()
        {
            var peer = team.Members.Single(m => !m.IsMe);
            team.SetMyStatus("read",DateTime.Now.AddMinutes(30));
            team.SetMyFocusMode(true);
            team.SendMail(peer.Id,"note","안녕하세요");
            team.PostNotice("점검");
            team.AddSchedule("meeting","회의",DateTime.Now.AddHours(1),30);
            string file = Path.Combine(shared,"parcel.txt");
            File.WriteAllText(file,"택배 내용");
            var error = team.TrySendParcel(peer.Id,file);
            if(error != null) throw new Exception(error);
            var start = DateTime.Now;
            team.SaveTogether(new BatangMaeul.Shared.TogetherProgress {Seconds=75,MaxMembers=2,StartedAt=start});
            team.LightBulb("normal",2,start);
            await Wait(() => team.Parcels.Any(p=>p.IsOpened) && team.Notices.Any(n=>n.CheckedBy.Count==2)
                && team.UnreadCount(peer.Id)==0 && team.GetMember(peer.Id).Status=="work", "acknowledgements");
        }

        async Task Receiver()
        {
            await Wait(() => team.Members.Any(m=>!m.IsMe && m.Status=="read" && m.StatusUntil.HasValue && m.FocusMode)
                && team.MyMailbox.Any(m=>m.Text=="안녕하세요") && team.Notices.Count==1 && team.Schedules.Count==1
                && team.Together.Seconds==75 && team.Bulbs.Count==1 && team.Parcels.Any(p=>p.FileName=="parcel.txt"), "village snapshot");
            team.SetMyStatus("work",null);
            team.MarkMailRead(team.MyMailbox[0].Id);
            team.CheckNotice(team.Notices[0].Id);
            var downloaded = new TaskCompletionSource<string>();
            team.OpenParcel(team.Parcels[0].Id,Path.Combine(shared,"received"),p=>downloaded.TrySetResult(p));
            var saved = await downloaded.Task;
            if (saved==null || File.ReadAllText(saved)!="택배 내용") throw new Exception("Downloaded content mismatch");
            await Wait(() => team.Notices.Any(n=>n.CheckedBy.Count==2) && team.MyMailbox[0].IsRead, "readback");
        }

        async Task Wait(Func<bool> condition, string stage)
        {
            var deadline = DateTime.UtcNow.AddSeconds(100);
            while (!condition())
            {
                if (DateTime.UtcNow >= deadline) throw new TimeoutException(stage + " " + team?.Error);
                await Task.Delay(300);
#if UNITY_EDITOR
                if (team != null && team.Api != null && team.MyId > 0) await team.Refresh();
#endif
            }
        }
    }
}
#endif
