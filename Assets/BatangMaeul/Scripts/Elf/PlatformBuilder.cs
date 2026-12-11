// ─────────────────────────────────────────────────────────────
// PlatformBuilder.cs  —  창 윗변을 "밟을 수 있는 발판"(2D 물리 콜라이더)으로 만든다
//
//  · 창 윗변 조각마다 얇은 BoxCollider2D + PlatformEffector2D(아래→위로는 통과, 위에선 착지)
//  · 마을 길(작업 영역 바닥) = 두꺼운 땅, 화면 양 끝 = 벽
//  · 창이 움직이면 발판도 움직이고, 그 움직인 양(LastDelta)을 기록해서
//    위에 서 있던 엘프가 같이 따라가게 한다 (ElfController에서 처리)
//  · 창이 닫히거나 최소화되면 발판이 사라져서 엘프가 떨어진다
//  · 2주차: 바닥을 마을 띠 윗면까지 올릴 수 있다 (SetFloorY). 바닥보다 낮은 창 윗변은 발판으로 안 씀
// ─────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using UnityEngine;

namespace BatangMaeul
{
    /// <summary>발판 하나 (창 윗변 조각 또는 마을 길)</summary>
    public class Platform : MonoBehaviour
    {
        public IntPtr Handle;          // 어느 창의 발판인지 (마을 길이면 Zero)
        public bool IsGround;
        public float X0, X1, SurfaceY; // 월드 좌표: 왼쪽 끝, 오른쪽 끝, 윗면 높이
        public Vector2 LastDelta;      // 마지막으로 창이 움직인 양 (월드)
        public int MoveStamp;          // 움직일 때마다 1씩 증가
        public BoxCollider2D Col;
        public Rigidbody2D Rb;
    }

    public class PlatformBuilder : MonoBehaviour
    {
        public const float Thickness = 0.06f;   // 발판 두께 (6px)
        public const int IgnoreRaycastLayer = 2;

        /// <summary>지금 살아 있는 발판 전부 (마을 길 포함)</summary>
        public readonly List<Platform> Active = new List<Platform>(32);

        public Platform Ground { get; private set; }
        public float GroundY { get { return Ground != null ? Ground.SurfaceY : MaeulSpace.GroundY + FloorLift; } }

        /// <summary>작업 영역 바닥에서 바닥(엘프가 서는 길)을 얼마나 올렸는지 (월드 유닛)</summary>
        public float FloorLift { get; private set; }

        /// <summary>바닥 높이를 바꾼다 (마을 띠를 펼치면 띠 윗면, 접으면 작업 표시줄 바로 위)</summary>
        public void SetFloorY(float worldY)
        {
            float lift = Mathf.Max(0f, worldY - MaeulSpace.GroundY);
            if (Mathf.Abs(lift - FloorLift) < 0.001f) return;
            FloorLift = lift;
            builtWorkArea = new PxRect();      // 다음 줄에서 다시 짓게
            BuildGroundAndWalls(DesktopState.Current.WorkArea);
        }

        readonly Dictionary<IntPtr, List<Platform>> byWindow = new Dictionary<IntPtr, List<Platform>>();
        readonly Dictionary<IntPtr, PxRect> lastRect = new Dictionary<IntPtr, PxRect>();
        readonly HashSet<IntPtr> seen = new HashSet<IntPtr>();
        readonly List<IntPtr> gone = new List<IntPtr>();
        readonly Stack<Platform> pool = new Stack<Platform>();
        BoxCollider2D wallLeft, wallRight, obstacle;
        PxRect builtWorkArea;

        /// <summary>바닥 위 장애물(마을 접기 탭)이 있으면 true. 엘프가 다가가면 뛰어넘는다</summary>
        public bool HasObstacle { get; private set; }
        public Rect ObstacleRect { get; private set; }

        /// <summary>장애물 자리 (월드). 넓이가 0이면 없앰. 발판 목록(Active)에는 안 넣는다 → 점프 목표로 고르지 않음</summary>
        public void SetObstacle(Rect r)
        {
            bool on = r.width > 0.01f && r.height > 0.01f;
            if (on == HasObstacle && (!on || SameRect(r, ObstacleRect))) return;
            if (obstacle == null)
            {
                GameObject g = new GameObject("Obstacle (마을 접기 탭)");
                g.layer = IgnoreRaycastLayer;
                g.transform.SetParent(transform, false);
                obstacle = g.AddComponent<BoxCollider2D>();
            }
            HasObstacle = on;
            ObstacleRect = r;
            obstacle.gameObject.SetActive(on);
            if (!on) return;
            obstacle.size = new Vector2(r.width, r.height);
            obstacle.transform.position = new Vector3(r.center.x, r.center.y, 0f);
        }

        static bool SameRect(Rect a, Rect b)
        {
            return Mathf.Abs(a.x - b.x) < 0.001f && Mathf.Abs(a.y - b.y) < 0.001f &&
                   Mathf.Abs(a.width - b.width) < 0.001f && Mathf.Abs(a.height - b.height) < 0.001f;
        }
        int created;

        void OnEnable() { DesktopState.Current.Scanned += Rebuild; }
        void OnDisable() { DesktopState.Current.Scanned -= Rebuild; }

        void Rebuild()
        {
            DesktopState s = DesktopState.Current;
            BuildGroundAndWalls(s.WorkArea);

            seen.Clear();
            for (int i = 0; i < s.Windows.Count; i++)
            {
                WindowInfo w = s.Windows[i];
                PxRect prev;
                bool hadPrev = lastRect.TryGetValue(w.Handle, out prev);
                lastRect[w.Handle] = w.Rect;
                if (w.TopSegments.Count == 0) continue;
                if (MaeulSpace.ToWorldY(w.Rect.Top) <= GroundY + 0.05f) continue;   // 바닥(마을 띠)보다 낮은 창 윗변

                Vector2 delta = Vector2.zero;
                if (hadPrev && (prev.Left != w.Rect.Left || prev.Top != w.Rect.Top))
                    delta = new Vector2((w.Rect.Left - prev.Left) / MaeulSpace.PPU, -(w.Rect.Top - prev.Top) / MaeulSpace.PPU);

                List<Platform> old;
                byWindow.TryGetValue(w.Handle, out old);
                List<Platform> fresh = new List<Platform>(w.TopSegments.Count);
                for (int k = 0; k < w.TopSegments.Count; k++)
                {
                    PxSpan seg = w.TopSegments[k];
                    Platform p = TakeBestMatch(old, seg, delta);
                    bool sameWindow = p != null;
                    if (p == null) p = Rent();
                    Place(p, w.Handle, seg, w.Rect.Top, sameWindow ? delta : Vector2.zero);
                    fresh.Add(p);
                }
                if (old != null) for (int k = 0; k < old.Count; k++) Return(old[k]);
                byWindow[w.Handle] = fresh;
                seen.Add(w.Handle);
            }

            // 사라진 창의 발판 정리
            gone.Clear();
            foreach (KeyValuePair<IntPtr, List<Platform>> kv in byWindow)
                if (!seen.Contains(kv.Key)) gone.Add(kv.Key);
            for (int i = 0; i < gone.Count; i++)
            {
                List<Platform> list = byWindow[gone[i]];
                for (int k = 0; k < list.Count; k++) Return(list[k]);
                byWindow.Remove(gone[i]);
            }
            if (lastRect.Count > s.Windows.Count + 40) TrimLastRect(s);

            Active.Clear();
            if (Ground != null) Active.Add(Ground);
            foreach (KeyValuePair<IntPtr, List<Platform>> kv in byWindow) Active.AddRange(kv.Value);
        }

        // 같은 창의 예전 발판 중 새 조각과 가장 많이 겹치는 것을 재사용 (엘프가 엉뚱한 데로 순간이동하지 않게)
        Platform TakeBestMatch(List<Platform> old, PxSpan seg, Vector2 delta)
        {
            if (old == null || old.Count == 0) return null;
            float a0 = MaeulSpace.ToWorldX(seg.X0), a1 = MaeulSpace.ToWorldX(seg.X1);
            int best = -1;
            float bestOverlap = 0f;
            for (int i = 0; i < old.Count; i++)
            {
                float b0 = old[i].X0 + delta.x, b1 = old[i].X1 + delta.x;
                float overlap = Mathf.Min(a1, b1) - Mathf.Max(a0, b0);
                if (overlap > bestOverlap) { bestOverlap = overlap; best = i; }
            }
            if (best < 0) return null;
            Platform p = old[best];
            old.RemoveAt(best);
            return p;
        }

        void Place(Platform p, IntPtr handle, PxSpan seg, int topPx, Vector2 delta)
        {
            float x0 = MaeulSpace.ToWorldX(seg.X0), x1 = MaeulSpace.ToWorldX(seg.X1);
            float y = MaeulSpace.ToWorldY(topPx);
            Vector2 pos = new Vector2((x0 + x1) * 0.5f, y - Thickness * 0.5f);

            if (delta != Vector2.zero)
            {
                p.LastDelta = delta;
                p.MoveStamp++;
            }
            p.Handle = handle;
            p.X0 = x0; p.X1 = x1; p.SurfaceY = y;
            p.Col.size = new Vector2(Mathf.Max(0.05f, x1 - x0), Thickness);
            p.transform.position = pos;
            p.Rb.position = pos;
            if (!p.gameObject.activeSelf) p.gameObject.SetActive(true);
        }

        Platform Rent()
        {
            if (pool.Count > 0) return pool.Pop();

            GameObject go = new GameObject("Platform " + (++created));
            go.layer = IgnoreRaycastLayer;
            go.transform.SetParent(transform, false);

            Rigidbody2D rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;

            BoxCollider2D col = go.AddComponent<BoxCollider2D>();
            col.usedByEffector = true;

            PlatformEffector2D eff = go.AddComponent<PlatformEffector2D>();
            eff.useOneWay = true;          // 아래에서 위로는 통과
            eff.surfaceArc = 160f;
            eff.useSideFriction = false;
            eff.useSideBounce = false;

            Platform p = go.AddComponent<Platform>();
            p.Col = col;
            p.Rb = rb;
            return p;
        }

        void Return(Platform p)
        {
            if (p == null) return;
            p.Handle = IntPtr.Zero;
            p.gameObject.SetActive(false);
            pool.Push(p);
        }

        void BuildGroundAndWalls(PxRect work)
        {
            if (work.IsEmpty || (Ground != null && work.SameAs(builtWorkArea, 0))) return;
            builtWorkArea = work;

            float left = MaeulSpace.ToWorldX(work.Left), right = MaeulSpace.ToWorldX(work.Right);
            float top = MaeulSpace.ToWorldY(work.Top), bottom = MaeulSpace.ToWorldY(work.Bottom) + FloorLift;
            float width = right - left, height = top - bottom;

            if (Ground == null)
            {
                GameObject g = new GameObject("Ground (마을 길)");
                g.layer = IgnoreRaycastLayer;
                g.transform.SetParent(transform, false);
                Ground = g.AddComponent<Platform>();
                Ground.IsGround = true;
                Ground.Col = g.AddComponent<BoxCollider2D>();

                wallLeft = NewWall("Wall L");
                wallRight = NewWall("Wall R");
            }

            // 땅: 윗면이 작업 영역 바닥과 딱 맞게, 두께 1유닛
            Ground.X0 = left; Ground.X1 = right; Ground.SurfaceY = bottom;
            Ground.Col.size = new Vector2(width + 2f, 1f);
            Ground.transform.position = new Vector2((left + right) * 0.5f, bottom - 0.5f);

            wallLeft.size = new Vector2(1f, height + 20f);
            wallLeft.transform.position = new Vector2(left - 0.5f, bottom + height * 0.5f);
            wallRight.size = new Vector2(1f, height + 20f);
            wallRight.transform.position = new Vector2(right + 0.5f, bottom + height * 0.5f);

            DesktopState.AddLog("바닥 만듦: 작업 영역 " + work + (FloorLift > 0f ? " · 띠 위로 " + Mathf.RoundToInt(FloorLift * MaeulSpace.PPU) + "px" : ""));
        }

        BoxCollider2D NewWall(string name)
        {
            GameObject g = new GameObject(name);
            g.layer = IgnoreRaycastLayer;
            g.transform.SetParent(transform, false);
            return g.AddComponent<BoxCollider2D>();
        }

        void TrimLastRect(DesktopState s)
        {
            gone.Clear();
            foreach (KeyValuePair<IntPtr, PxRect> kv in lastRect)
                if (s.FindWindow(kv.Key) == null) gone.Add(kv.Key);
            for (int i = 0; i < gone.Count; i++) lastRect.Remove(gone[i]);
        }
    }
}
