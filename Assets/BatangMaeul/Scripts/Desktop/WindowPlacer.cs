// ─────────────────────────────────────────────────────────────
// WindowPlacer.cs  —  (빌드에서만) 우리 창을 "작업 영역"에 딱 맞추고 항상 위에 둔다
//
//  · 작업 영역 = 모니터에서 작업 표시줄을 뺀 부분
//  · 모니터 전체를 덮으면 윈도우가 '전체 화면 앱'으로 착각해서 작업 표시줄을 숨길 수 있어서
//    일부러 작업 표시줄 위까지만 덮는다 → 엘프가 서는 '마을 길'이 작업 표시줄 바로 위
//  · 2초마다 확인해서 어긋나면 다시 맞춘다 (작업 표시줄 크기가 바뀌는 경우 등)
// ─────────────────────────────────────────────────────────────
using System;
using System.Collections;
using UnityEngine;

namespace BatangMaeul
{
    public class WindowPlacer : MonoBehaviour
    {
        public float firstDelay = 0.8f;
        public float checkEvery = 2f;
        public int maxFixes = 40;

        public int Fixes { get; private set; }

        IEnumerator Start()
        {
            if (!MaeulSpace.DesktopMode) yield break;
            yield return new WaitForSecondsRealtime(firstDelay);

            while (true)
            {
                PlaceIfNeeded();
                yield return new WaitForSecondsRealtime(checkEvery);
            }
        }

        bool warned;

        public void PlaceIfNeeded()
        {
            DesktopState s = DesktopState.Current;
            if (s.OwnHandle == IntPtr.Zero || s.WorkArea.IsEmpty) return;

            // 투명 창이 안 켜졌는데 화면을 덮으면 컴퓨터를 못 쓰게 되니까, 그때는 작은 창 그대로 둔다
            if (!UniWinBridge.Active)
            {
                if (!warned) DesktopState.AddLog("투명 창이 꺼져 있어서 화면을 덮지 않고 작은 창으로 둠");
                warned = true;
                return;
            }

            using (Win32.PhysicalPixels())
            {
                PxRect client = Win32.ClientRectOnScreen(s.OwnHandle);
                if (client.SameAs(s.WorkArea, 2)) return;
                if (Fixes >= maxFixes) return;

                Win32.PlaceClientTopmost(s.OwnHandle, s.WorkArea);
                Fixes++;
                DesktopState.AddLog("창 위치 맞춤 " + client + " → " + s.WorkArea);
            }
        }
    }
}
