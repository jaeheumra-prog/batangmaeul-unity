// ─────────────────────────────────────────────────────────────
// FakeDesktopElf.cs  —  가짜 바탕화면 엘프 (마을 시험 씬 전용)
//
//  진짜 바탕화면 엘프는 윤호가 만든다. 파트너는 이 가짜로 '문에서 넘겨받기'를 시험한다.
//   · GoIntoVillage(onEntered) → 0.6초 뒤 문에 들어갔다고 치고 onEntered를 부른다
//   · ComeBackToDesktop()      → 문에서 나왔다고 기록만 한다
//  오른쪽 위 작은 표시로 지금 어디 있는지 보인다. [바쁜 척]을 켜면 IsFree가 false가 된다.
// ─────────────────────────────────────────────────────────────
using System;
using System.Collections;
using UnityEngine;

namespace BatangMaeul.Shared
{
    public class FakeDesktopElf : MonoBehaviour, IDesktopElf
    {
        public float doorSeconds = 0.6f;
        public bool pretendBusy;

        bool inVillage, walking;

        public bool IsFree { get { return !pretendBusy && !inVillage && !walking; } }

        public void GoIntoVillage(Action onEntered)
        {
            if (inVillage || walking) { Debug.LogWarning("[가짜 엘프] 이미 마을에 있거나 가는 중이에요. IsFree를 먼저 확인하세요."); return; }
            StartCoroutine(Go(onEntered));
        }

        IEnumerator Go(Action onEntered)
        {
            walking = true;
            Debug.Log("[가짜 엘프] 바탕화면 문으로 걸어가는 중");
            yield return new WaitForSecondsRealtime(doorSeconds);
            walking = false;
            inVillage = true;
            Debug.Log("[가짜 엘프] 문으로 들어감 → 이제 마을 쪽이 내 엘프를 움직인다");
            if (onEntered != null) onEntered();
        }

        public void ComeBackToDesktop()
        {
            if (!inVillage) { Debug.LogWarning("[가짜 엘프] 마을에 없는데 ComeBackToDesktop을 불렀어요."); return; }
            inVillage = false;
            Debug.Log("[가짜 엘프] 문에서 다시 나와 바탕화면으로 돌아옴");
        }

        void OnGUI()
        {
            MaeulGui.Ensure();
            string where = walking ? "문으로 가는 중" : inVillage ? "마을에 있음" : "바탕화면에 있음";
            Rect r = new Rect(Screen.width - 250, 16, 234, 56);
            GUI.Box(r, "", MaeulGui.Tag);
            GUI.Label(new Rect(r.x + 10, r.y + 4, 220, 22), "가짜 바탕화면 엘프: " + where, MaeulGui.Small);
            if (GUI.Button(new Rect(r.x + 10, r.y + 28, 214, 24), pretendBusy ? "바쁜 척 끄기 (지금 IsFree = false)" : "바쁜 척 켜기", pretendBusy ? MaeulGui.ButtonOn : MaeulGui.Button))
                pretendBusy = !pretendBusy;
        }
    }
}
