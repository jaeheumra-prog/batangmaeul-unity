// ─────────────────────────────────────────────────────────────
// ElfQuestion.cs  —  엘프가 묻는 말풍선 (버튼 질문 / 한 줄 입력) — UI 2차 규칙
//
//  어디서든 이렇게 부른다:
//    ElfQuestion.Ask("door", "벌써 돌아왔어?", new[] { "응", "아직" }, new[] { true, false }, i => { ... });
//    ElfQuestion.AskText("where", "어디까지 했어?", "한 줄이면 충분해", text => { ... });
//
//  규칙 (채영 UX 설계)
//   · 한 번에 하나만 보인다. 나중에 온 질문은 줄 서서 기다린다.
//   · 하겠다는 답([응] [다시 내려 줘] [회의방 열기])은 초록, 거절·미루는 답은 기본 버튼 → positive 배열
//   · 답하거나 바깥을 누르면(앱이 포커스를 잃으면) 또는 Esc를 누르면 닫힌다 → OnDismiss
//   · 30초 동안 답이 없으면 닫힌다 → OnCollapse (없으면 OnDismiss = 바깥을 누른 것과 같음).
//     12/15 예전에는 엘프 이름표 옆에 「?」로 접혀 남았는데, 헷갈려서 없앰
//   · 꼬리 끝은 엘프 머리(이름표) 위 4px. Anchor를 주면 거기(예: 문 위)에 뜬다.
//  그리기는 ElfMenu.OnGUI가 맡는다 (바탕화면 앱에 하나만 있음).
// ─────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using UnityEngine;

namespace BatangMaeul
{
    public sealed class ElfQuestion
    {
        public string Id, Title;
        public string[] Buttons;
        public bool[] Positive;
        public bool TextInput;
        public string Placeholder;
        public string Text = "";
        /// <summary>버튼을 눌렀을 때 (버튼 번호)</summary>
        public Action<int> OnAnswer;
        /// <summary>입력 칸에서 Enter를 눌렀을 때</summary>
        public Action<string> OnText;
        /// <summary>답 없이 닫혔을 때 (바깥 클릭·Esc)</summary>
        public Action OnDismiss;
        /// <summary>오래 답이 없어서 「?」로 접혔을 때</summary>
        public Action OnCollapse;
        public float CollapseAfter = 30f;
        /// <summary>꼬리 끝 위치 (IMGUI 좌표). null이면 엘프 머리 위. 값이 없으면(false) 이번 프레임은 안 그림</summary>
        public AnchorFunc Anchor;

        public delegate bool AnchorFunc(out Vector2 tip);

        public float ShownAt { get; private set; }
        public bool Collapsed { get; private set; }

        static readonly List<ElfQuestion> queue = new List<ElfQuestion>();
        static bool focusInput;
        static ElfQuestion lastActive;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { queue.Clear(); focusInput = false; lastActive = null; }

        // ───────────── 열기 ─────────────

        public static ElfQuestion Ask(string id, string title, string[] buttons, bool[] positive, Action<int> onAnswer)
        {
            ElfQuestion q = new ElfQuestion();
            q.Id = id; q.Title = title; q.Buttons = buttons; q.Positive = positive; q.OnAnswer = onAnswer;
            return Show(q);
        }

        public static ElfQuestion AskText(string id, string title, string placeholder, Action<string> onText)
        {
            ElfQuestion q = new ElfQuestion();
            q.Id = id; q.Title = title; q.TextInput = true; q.Placeholder = placeholder; q.OnText = onText;
            q.Buttons = new string[0];
            return Show(q);
        }

        /// <summary>같은 Id 질문이 이미 있으면 그걸 바꾼다</summary>
        public static ElfQuestion Show(ElfQuestion q)
        {
            int at = IndexOf(q.Id);
            if (at >= 0) queue[at] = q;
            else queue.Add(q);
            q.ShownAt = Time.realtimeSinceStartup;
            q.Collapsed = false;
            if (q.TextInput) focusInput = true;
            return q;
        }

        // ───────────── 상태 ─────────────

        /// <summary>지금 펼쳐져 있는 질문 (없으면 null)</summary>
        public static ElfQuestion Active
        {
            get
            {
                for (int i = 0; i < queue.Count; i++) if (!queue[i].Collapsed) return queue[i];
                return null;
            }
        }

        /// <summary>「?」로 접혀 있는 질문 (펼쳐진 게 없을 때만 보임)</summary>
        public static ElfQuestion Folded
        {
            get
            {
                for (int i = 0; i < queue.Count; i++) if (queue[i].Collapsed) return queue[i];
                return null;
            }
        }

        public static bool IsOpen(string id) { return IndexOf(id) >= 0; }

        /// <summary>엘프 머리 위에 질문이 떠 있으면 true (그동안 엘프 말풍선은 숨김)</summary>
        public static bool ShowingAtElf
        {
            get { ElfQuestion q = Active; return q != null && q.Anchor == null; }
        }

        /// <summary>콜백 없이 닫기</summary>
        public static void Close(string id)
        {
            int at = IndexOf(id);
            if (at < 0) return;
            if (queue[at].TextInput) Input.imeCompositionMode = IMECompositionMode.Auto;
            queue.RemoveAt(at);
        }

        /// <summary>바깥을 눌렀거나 Esc → 펼쳐진 질문을 답 없이 닫음</summary>
        public static void Dismiss()
        {
            ElfQuestion q = Active;
            if (q == null) return;
            queue.Remove(q);
            if (q.TextInput) Input.imeCompositionMode = IMECompositionMode.Auto;
            Invoke(q.OnDismiss);
        }

        /// <summary>매 프레임: 오래 답이 없으면 닫기 (12/15 「?」로 접어 두지 않음)</summary>
        public static void Tick()
        {
            ElfQuestion q = Active;
            if (q != lastActive)
            {
                lastActive = q;                                       // 줄 서 있다가 이제 보이기 시작 → 시간은 지금부터
                if (q != null) { q.ShownAt = Time.realtimeSinceStartup; if (q.TextInput) focusInput = true; }
            }
            if (q == null || q.CollapseAfter <= 0f) return;
            if (Time.realtimeSinceStartup - q.ShownAt < q.CollapseAfter) return;
            queue.Remove(q);
            if (q.TextInput) Input.imeCompositionMode = IMECompositionMode.Auto;
            Invoke(q.OnCollapse != null ? q.OnCollapse : q.OnDismiss);
        }

        static int IndexOf(string id)
        {
            for (int i = 0; i < queue.Count; i++) if (queue[i].Id == id) return i;
            return -1;
        }

        static void Invoke(Action a)
        {
            if (a == null) return;
            try { a(); } catch (Exception e) { Debug.LogException(e); }
        }

        // ───────────── 그리기 (ElfMenu.OnGUI에서) ─────────────

        /// <summary>elfTip: 엘프 머리 위 꼬리 끝, elfSide: 엘프 오른쪽 머리 옆 (엘프가 안 보이면 hasElf = false)</summary>
        public static void Draw(bool hasElf, Vector2 elfTip, Vector2 elfSide)
        {
            ElfQuestion q = Active;
            Event e = Event.current;
            if (q != null)
            {
                Vector2 tip = elfTip;
                if (q.Anchor != null) { if (!q.Anchor(out tip)) return; }
                else if (!hasElf) return;

                if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape) { e.Use(); Dismiss(); return; }
                Rect body;
                if (q.TextInput)
                {
                    bool enter;
                    string control = "maeulAsk_" + q.Id;
                    q.Text = MaeulGui.AskText(tip, q.Title, q.Text, control, 230f, q.Placeholder, out enter, out body);
                    if (focusInput && e.type == EventType.Repaint) { GUI.FocusControl(control); focusInput = false; }
                    if (enter)
                    {
                        queue.Remove(q);
                        Input.imeCompositionMode = IMECompositionMode.Auto;
                        string text = q.Text;
                        if (q.OnText != null) { try { q.OnText(text); } catch (Exception ex) { Debug.LogException(ex); } }
                    }
                    else Input.imeCompositionMode = IMECompositionMode.On;
                    return;
                }

                int hit = MaeulGui.Ask(tip, q.Title, q.Buttons, q.Positive, out body);
                if (hit >= 0)
                {
                    queue.Remove(q);
                    if (q.OnAnswer != null) { try { q.OnAnswer(hit); } catch (Exception ex) { Debug.LogException(ex); } }
                }
                return;
            }

            ElfQuestion f = Folded;
            if (f == null || !hasElf) return;
            float s = 20f * MaeulGui.K;
            Rect r = new Rect(Mathf.Round(elfSide.x), Mathf.Round(elfSide.y - s), s, s);
            if (GUI.Button(r, "?", MaeulGui.BubbleButton))
            {
                f.Collapsed = false;
                f.ShownAt = Time.realtimeSinceStartup;
                if (f.TextInput) focusInput = true;
            }
        }
    }
}
