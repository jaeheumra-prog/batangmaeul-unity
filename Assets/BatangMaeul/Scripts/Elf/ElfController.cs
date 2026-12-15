// ─────────────────────────────────────────────────────────────
// ElfController.cs  —  엘프: 창 위를 걷고, 점프하고, 잡아서 옮길 수 있다
//
//  상태별 행동 (진짜 애니메이션은 나중에 Animator로 교체)
//   · 작업 중   → 제자리에서 콩콩 (일하는 중), 가끔 조금 걷기
//   · 쉬는 중   → 돌아다니고, 가까운 창 위로 점프
//   · 자리 비움 → 잠자기 (2주차부터는 DesktopElf가 집으로 들여보냄)
//   · 전체 화면 앱(PPT 슬라이드쇼 등)이 앞에 있으면 숨는다
//
//  2주차에 더한 것
//   · 문 드나들기: GoInThroughDoor(문 x, 걸어갈지, 다 들어가면 부를 함수) / ComeOutAt(x)
//   · 메뉴 여는 동안 멈추기: Freeze(true/false)
//   · 오른쪽 클릭 알림: RightClicked / 왼쪽 짧게 누르기 알림: Clicked (꾹 누르거나 끌면 잡아서 옮기기)
//   · 12/11 UI 2차: 머리 위 기준점 = 발에서 56px, 이름표(상태 점 + 「이름 · 상태」)는 그 위 4px,
//           말풍선은 이름표 위 4px. 말풍선 시간 = 2초 + 글자당 0.1초 (최대 6초) → ElfSpeech.Say(말)
//   · 손에 든 물건 (책·연필·쪽지·엽서·상자): SetCarry("book") / SetCarry(null)
//   · 12/8: 엘프 그림 묶음(ElfArtSet)이 연결돼 있으면 임시 그림 대신 진짜 그림을 동작별로 재생
//           (Idle, Walk, Jump, Fall, Land, Work, Held, Carry, Talk, Push, Sleep)
//
//  물리: Rigidbody2D(중력) + 캡슐 콜라이더. 발판은 PlatformBuilder가 만든다.
// ─────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using BatangMaeul.Shared;
using UnityEngine;

namespace BatangMaeul
{
    /// <summary>엘프 말풍선. 어디서든 ElfSpeech.Say("안녕", 2f) 로 말하게 할 수 있다.</summary>
    public static class ElfSpeech
    {
        static string text;
        static float until;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { text = null; until = 0f; }

        public static void Say(string message, float seconds)
        {
            text = message;
            until = Time.realtimeSinceStartup + seconds;
        }

        /// <summary>시간은 UX 규칙대로: 2초 + 글자당 0.1초, 최대 6초</summary>
        public static void Say(string message)
        {
            Say(message, AutoSeconds(message));
        }

        public static float AutoSeconds(string message)
        {
            return Mathf.Min(6f, 2f + 0.1f * (message != null ? message.Length : 0));
        }

        /// <summary>지금 보여 줄 말 (없으면 null)</summary>
        public static string Current { get { return Time.realtimeSinceStartup < until ? text : null; } }
    }

    [RequireComponent(typeof(Rigidbody2D))]
    public class ElfController : MonoBehaviour
    {
        [Header("움직임 (월드 유닛 = 100px)")]
        public float walkSpeed = 0.9f;
        public float maxJumpHeight = 3.2f;
        public float maxJumpDistance = 3.5f;

        [Header("문")]
        [Tooltip("문으로 들어가고 나올 때 사라지고 나타나는 시간(초)")]
        public float fadeSeconds = 0.35f;
        [Tooltip("문까지 이 시간(초) 안에 못 가면 그 자리에서 들어간다")]
        public float routeTimeout = 15f;

        public string DisplayName { get; private set; }

        /// <summary>이름표에 쓸 상태 글자 (비어 있으면 자동 상태를 씀)</summary>
        public string StatusLabel;

        /// <summary>엘프를 오른쪽 클릭했을 때</summary>
        public event Action RightClicked;

        /// <summary>엘프를 왼쪽으로 짧게 눌렀다 뗐을 때 (끌지 않음) → "지금 뭐 하러 가?"</summary>
        public event Action Clicked;

        /// <summary>이름표 옆 상태 점에 쓸 상태 코드 (StatusCode.*). 비어 있으면 자동 상태로 정함</summary>
        public string StatusCodeNow;

        /// <summary>과제 모드 경고 중이면 true (DesktopElf가 매 프레임 넣어 줌) → Push 동작</summary>
        public bool WarningActive;

        /// <summary>진짜 그림을 쓰는 중이면 true (ElfArtSet 연결됨)</summary>
        public bool UsingArt { get { return artPlayer != null; } }

        /// <summary>바탕화면에 나와 있으면 true (문으로 들어가 있으면 false)</summary>
        public bool OnDesktop { get { return !inside; } }

        /// <summary>문까지 걷는 중·문 드나드는 중·잡혀 있음·메뉴 중이면 true</summary>
        public bool Busy
        {
            get { return dragging || mode == Mode.Route || mode == Mode.Door || mode == Mode.Ask || mode == Mode.Held; }
        }

        /// <summary>지금 화면에 보이는지 (전체 화면 앱 때문에 숨었거나 문 안에 있으면 false)</summary>
        public bool Visible { get { return ready && !hidden && !inside && alpha > 0.5f; } }

        /// <summary>메뉴·질문 때문에 제자리에 멈춰 있음 (Freeze)</summary>
        public bool Frozen { get { return mode == Mode.Ask; } }

        /// <summary>12/15: 사용자가 다른 곳에서 마우스를 누른 채 끄는 중(파일 끌기 등) → 걷지 말고 제자리에 서 있기.
        /// DesktopElf가 켜고 끈다. 놓으면 원래대로</summary>
        public bool HoldStill { get; set; }

        /// <summary>12/15: 바탕화면 엘프는 마을보다 크게 (컴퓨터마다 작아 보인다는 의견). 크기 메뉴(ArtScale)에 곱함</summary>
        public static float DesktopBoost = 1.4f;
        /// <summary>이 엘프에 DesktopBoost를 곱할지 (바탕화면 엘프만 true, 시험 씬 등은 false)</summary>
        public bool UseDesktopBoost { get; set; }
        float TargetScale { get { return MaeulSpace.ArtScale * (UseDesktopBoost ? DesktopBoost : 1f); } }

        /// <summary>마우스로 잡아서 옮기는 중</summary>
        public bool Dragging { get { return dragging; } }

        /// <summary>문으로 스르르 들어가거나 나오는 중 (문 그림을 열어 둘 때 씀)</summary>
        public bool PassingDoor { get { return mode == Mode.Door; } }

        enum Mode { Idle, Walk, Jump, Work, Sleep, Held, Route, Door, Ask, Inside }

        PlatformBuilder platforms;
        Rigidbody2D rb;
        CapsuleCollider2D col;
        Transform body;
        SpriteRenderer sr, carrySr;
        ContactFilter2D groundFilter;
        readonly List<ContactPoint2D> contacts = new List<ContactPoint2D>(8);
        readonly List<Platform> candidates = new List<Platform>(16);
        readonly List<float> candidateX = new List<float>(16);
        static readonly Dictionary<string, Sprite> carrySprites = new Dictionary<string, Sprite>();

        Mode mode = Mode.Idle;
        float modeUntil;
        int dir = 1;
        bool grounded, wasGrounded;
        float landSquash, stuckTime, scale = 1f;

        Platform standingOn, carried;
        int carriedStamp;

        bool dragging, leftWasDown, rightWasDown;
        Vector2 dragOffset, dragTarget, dragVelocity, lastDragPos;
        bool pressing;              // 왼쪽을 눌렀지만 아직 끌기인지 클릭인지 모름
        Vector2 pressAt;
        float pressTime;
        const float DragMovePx = 6f, DragHoldSeconds = 0.25f;

        // 문
        bool inside;
        float alpha = 1f;
        int fadeDir;                // -1 들어가는 중, +1 나오는 중
        float routeX, routeUntil;
        Action routeDone;
        string carryKind;

        bool hidden;
        bool ready;

        ElfArtSet artSet;
        ElfArtPlayer artPlayer;
        float sideIdleUntil;

        /// <summary>부트스트랩이 만든 직후 한 번 부른다.</summary>
        public void Init(string displayName, Color hatColor, Color tunicColor, PlatformBuilder platformBuilder)
        {
            DisplayName = displayName;
            platforms = platformBuilder;

            rb = GetComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.gravityScale = 1f;
            rb.freezeRotation = true;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            col = gameObject.AddComponent<CapsuleCollider2D>();
            col.direction = CapsuleDirection2D.Vertical;
            col.size = new Vector2(0.34f, 0.58f);
            col.offset = new Vector2(0f, 0.29f);     // 피벗 = 발
            PhysicsMaterial2D slippery = new PhysicsMaterial2D("ElfNoFriction");
            slippery.friction = 0f;
            slippery.bounciness = 0f;
            col.sharedMaterial = slippery;

            GameObject b = new GameObject("Body");
            b.transform.SetParent(transform, false);
            body = b.transform;
            sr = b.AddComponent<SpriteRenderer>();
            sr.sprite = ElfSprite.Create(hatColor, tunicColor);
            sr.sortingOrder = 10;

            // 엘프 그림 묶음이 연결돼 있으면 진짜 그림, 아니면 임시 그림
            // 엘프 종류가 여러 개면(산타·줄무늬·고깔 …) 내 자리 번호(Slot)로 고른다 → 팀원 화면에서도 같은 엘프
            artSet = PickArt();
            if (artSet != null)
            {
                // 모자·옷 색 레이어가 있으면 내 멤버 색을 입힌다 (팀원 화면에서도 같은 색)
                MemberState meForColor = MyMember();
                Color artHat = meForColor != null ? meForColor.HatColor : hatColor;
                Color artCloth = meForColor != null ? meForColor.HatColor : tunicColor;
                artPlayer = ElfArtPlayer.Create(body, artSet, artHat, artCloth, 10);
                ApplyLook(true);
                sr.enabled = false;
                DesktopState.AddLog("엘프 그림: " + (artSet.isTestArt ? "시험용 그림" : "에셋팀 그림") +
                    (string.IsNullOrEmpty(artSet.variant) ? "" : " (" + artSet.variant + ")") + " " + artSet.clips.Count + "가지 동작");
            }

            GameObject c = new GameObject("Carry");
            c.transform.SetParent(body, false);
            c.transform.localPosition = new Vector3(0.17f, 0.24f, 0f);
            carrySr = c.AddComponent<SpriteRenderer>();
            carrySr.sortingOrder = 13;     // 몸(10)·옷(11)·모자(12) 앞
            carrySr.enabled = false;

            groundFilter = new ContactFilter2D();
            groundFilter.useTriggers = false;
            groundFilter.SetNormalAngle(55f, 125f);   // 위를 향한 면에 닿았을 때만 '땅'

            ApplyScale();
            Respawn();
            ready = true;
        }

        public void Respawn()
        {
            float cx = MaeulSpace.ToWorldX(MaeulSpace.WorkArea.CenterX);
            float gy = platforms != null ? platforms.GroundY : MaeulSpace.GroundY;
            rb.simulated = true;
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.position = new Vector2(cx, gy + 0.6f);
            transform.position = rb.position;
            rb.linearVelocity = Vector2.zero;
            dragging = false;
            inside = false;
            fadeDir = 0;
            alpha = 1f;
            mode = Mode.Idle;
            modeUntil = Time.time + 1f;
        }

        void ApplyScale()
        {
            // 12/13: 화면 크기 기준 (MaeulSpace.ArtScale) — 윈도우 배율이 아니라 모니터 크기 × 크기 단계
            scale = TargetScale;
            transform.localScale = new Vector3(scale, scale, 1f);
        }

        // ── 12/13 엘프 꾸미기: 내가 고른 종류·색이 바뀌면 (저장, 또는 서버에서 늦게 옴) 그림을 바꿔 입는다 ──
        string lookSig;
        float nextLookCheck;

        void ApplyLook(bool force)
        {
            if (artPlayer == null) return;
            MemberState me = MyMember();
            string sig = me == null ? "" : ElfKinds.Of(me) + "/" + TeamColors.IndexOf(me);
            if (!force && sig == lookSig) return;
            lookSig = sig;
            if (me == null) return;
            ElfArtSet want = ElfArtSet.ForMember(me);
            if (want != null && want != artSet)
            {
                artSet = want;
                artPlayer.SetArt(want);
                if (!string.IsNullOrEmpty(carryKind)) SetCarry(carryKind);   // 손에 든 물건 그림도 새 종류 것으로
            }
            Color c = me.HatColor;
            artPlayer.SetColors(c, ElfKinds.TintsCloth(ElfKinds.Of(me)) ? (Color?)c : null);
        }

        // ─────────────── 문 ───────────────

        /// <summary>
        /// 문으로 들어간다. walkThere = true면 바닥으로 내려와 문까지 걸어간 뒤 사라지고,
        /// false면(마을 띠가 접혀 있을 때) 그 자리에서 사라진다. 다 들어가면 entered를 부른다.
        /// </summary>
        public void GoInThroughDoor(float doorX, bool walkThere, Action entered)
        {
            if (!ready) return;
            if (inside)
            {
                if (entered != null) entered();
                return;
            }
            if (dragging) EndDrag(false);
            routeDone = entered;
            stuckTime = 0f;
            if (walkThere)
            {
                mode = Mode.Route;
                routeX = doorX;
                routeUntil = Time.time + routeTimeout;
            }
            else BeginFadeOut();
        }

        /// <summary>아직 문까지 걷는 중이면 멈추고 true. 이미 사라지는 중이면 false.</summary>
        public bool CancelDoor()
        {
            if (mode != Mode.Route) return false;
            routeDone = null;
            mode = Mode.Idle;
            modeUntil = Time.time + 0.5f;
            return true;
        }

        /// <summary>문(또는 x 위치)에서 다시 나타난다.</summary>
        public void ComeOutAt(float x)
        {
            if (!ready) return;
            if (!inside && fadeDir == 0) return;          // 이미 밖에 있음
            routeDone = null;
            inside = false;
            fadeDir = 1;
            alpha = 0f;
            rb.simulated = true;
            rb.bodyType = RigidbodyType2D.Dynamic;
            float gy = platforms != null ? platforms.GroundY : MaeulSpace.GroundY;
            rb.position = new Vector2(x, gy + 0.02f);
            transform.position = rb.position;
            rb.linearVelocity = Vector2.zero;
            grounded = false;
            mode = Mode.Door;
            dir = 1;
        }

        /// <summary>바닥이 올라갔을 때(마을 띠 펼침) 바닥 아래에 묻히지 않게 위로 올린다.</summary>
        public void SnapAboveFloor(float floorY)
        {
            if (!ready || inside || dragging) return;
            if (rb.position.y < floorY)
            {
                rb.position = new Vector2(rb.position.x, floorY + 0.02f);
                transform.position = rb.position;
                rb.linearVelocity = Vector2.zero;
            }
        }

        /// <summary>메뉴를 여는 동안 제자리에 멈춘다. 바쁘면 false.</summary>
        public bool Freeze(bool on)
        {
            if (!ready) return false;
            if (on)
            {
                if (inside || dragging || mode == Mode.Route || mode == Mode.Door) return false;
                mode = Mode.Ask;
                return true;
            }
            if (mode == Mode.Ask)
            {
                mode = Mode.Idle;
                modeUntil = Time.time + 0.5f;
            }
            return true;
        }

        static MemberState MyMember()
        {
            ITeamLink team = MaeulLinks.Team;
            return team != null ? team.GetMember(team.MyId) : null;
        }

        static ElfArtSet PickArt()
        {
            MemberState me = MyMember();
            return me != null ? ElfArtSet.ForMember(me) : ElfArtSet.Current;
        }

        /// <summary>손에 물건 들기: "book", "pencil", "note", "card", "box" 또는 null(빈손)</summary>
        public void SetCarry(string kind)
        {
            carryKind = kind;
            if (carrySr == null) return;
            if (string.IsNullOrEmpty(kind)) { carrySr.enabled = false; return; }
            Sprite real = artSet != null ? artSet.Item(kind) : null;
            carrySr.sprite = real != null ? ElfArtSet.Crisp(real) : CarrySprite(kind);
            carrySr.enabled = carrySr.sprite != null;
        }

        public string Carry { get { return carryKind; } }

        void BeginFadeOut()
        {
            mode = Mode.Door;
            fadeDir = -1;
            rb.linearVelocity = Vector2.zero;
            rb.bodyType = RigidbodyType2D.Kinematic;
        }

        void GoInside()
        {
            inside = true;
            fadeDir = 0;
            alpha = 0f;
            mode = Mode.Inside;
            rb.linearVelocity = Vector2.zero;
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.simulated = false;
            Action cb = routeDone;
            routeDone = null;
            if (cb != null)
            {
                try { cb(); }
                catch (Exception e) { Debug.LogException(e); }
            }
        }

        void UpdateFade()
        {
            if (fadeDir == 0) return;
            alpha = Mathf.MoveTowards(alpha, fadeDir < 0 ? 0f : 1f, Time.unscaledDeltaTime / Mathf.Max(0.05f, fadeSeconds));
            if (fadeDir < 0 && alpha <= 0f) GoInside();
            else if (fadeDir > 0 && alpha >= 1f)
            {
                fadeDir = 0;
                mode = Mode.Idle;
                modeUntil = Time.time + 0.6f;
            }
        }

        // ── 문까지 걷기 (물리 단계에서) ──
        void RouteStep()
        {
            if (Time.time > routeUntil) { BeginFadeOut(); return; }
            if (!grounded) return;                     // 떨어지는 중이면 그대로 둔다

            Vector2 v = rb.linearVelocity;
            float x = rb.position.x;
            float dx = routeX - x;
            bool onWindow = standingOn != null && !standingOn.IsGround;

            if (!onWindow && Mathf.Abs(dx) < 0.06f * scale)
            {
                rb.linearVelocity = new Vector2(0f, v.y);
                BeginFadeOut();
                return;
            }

            int d = dx >= 0f ? 1 : -1;
            // 창 위에서 문 바로 위에 왔으면 가까운 끝으로 가서 떨어진다
            if (onWindow && Mathf.Abs(dx) < 0.1f) d = (x - standingOn.X0 < standingOn.X1 - x) ? -1 : 1;
            // 문으로 가는 길에 마을 접기 탭이 있으면 뛰어넘고, 착지하면 이어서 걷는다 (너무 가까우면 한 걸음 물러났다가)
            if (!onWindow && HopOverObstacle(d) != Hop.None) { stuckTime = 0f; return; }

            stuckTime = Mathf.Abs(v.x) < 0.05f ? stuckTime + Time.fixedDeltaTime : 0f;
            if (stuckTime > 1.2f) { BeginFadeOut(); return; }    // 막혔으면 그 자리에서 들어감

            dir = d;
            rb.linearVelocity = new Vector2(d * walkSpeed * 1.5f * scale, v.y);
        }

        // ── 물리 단계 ──
        void FixedUpdate()
        {
            if (!ready || inside) return;

            if (dragging)
            {
                rb.MovePosition(dragTarget);
                dragVelocity = Vector2.Lerp(dragVelocity, (dragTarget - lastDragPos) / Time.fixedDeltaTime, 0.5f);
                lastDragPos = dragTarget;
                return;
            }
            if (mode == Mode.Door) return;          // 사라지거나 나타나는 중

            wasGrounded = grounded;
            grounded = rb.IsTouching(groundFilter);
            standingOn = null;
            if (grounded)
            {
                int n = rb.GetContacts(groundFilter, contacts);
                for (int i = 0; i < n; i++)
                {
                    Platform p = contacts[i].collider != null ? contacts[i].collider.GetComponent<Platform>() : null;
                    if (p != null) { standingOn = p; break; }
                }
            }

            // 서 있는 창이 움직였으면 같이 이동
            if (standingOn != carried)
            {
                carried = standingOn;
                carriedStamp = carried != null ? carried.MoveStamp : 0;
            }
            else if (carried != null && carried.MoveStamp != carriedStamp)
            {
                carriedStamp = carried.MoveStamp;
                rb.position += carried.LastDelta;
            }

            // 착지
            if (grounded && !wasGrounded && mode == Mode.Jump)
            {
                landSquash = 1f;
                mode = Mode.Idle;
                modeUntil = Time.time + UnityEngine.Random.Range(0.3f, 0.8f);
            }

            if (mode == Mode.Route) { RouteStep(); return; }

            // 걷기 / 멈추기 (점프 중에는 속도를 건드리지 않음)
            Vector2 v = rb.linearVelocity;
            if (grounded && mode != Mode.Jump)
            {
                if (HoldStill && mode == Mode.Walk) mode = Mode.Idle;   // 12/15 파일 끄는 중엔 바로 멈춤
                // 바닥을 걷다가 앞에 마을 접기 탭이 있으면 폴짝 뛰어넘기 (너무 가까우면 돌아서기)
                if (mode == Mode.Walk)
                {
                    Hop hop = HopOverObstacle(dir);
                    if (hop == Hop.Jumped)
                    {
                        mode = Mode.Jump;
                        modeUntil = Time.time + 2f;
                        return;
                    }
                    if (hop == Hop.Backing) { dir = -dir; return; }
                }
                v.x = mode == Mode.Walk ? dir * walkSpeed * scale : 0f;
                rb.linearVelocity = v;

                if (mode == Mode.Walk)
                {
                    stuckTime = Mathf.Abs(rb.linearVelocity.x) < 0.05f ? stuckTime + Time.fixedDeltaTime : 0f;
                    if (stuckTime > 0.25f) { dir = -dir; stuckTime = 0f; }   // 벽에 막히면 돌아서기
                }
            }
        }

        // ── 매 프레임 ──
        void Update()
        {
            if (!ready) return;
            if (!Mathf.Approximately(scale, TargetScale)) ApplyScale();
            if (Time.unscaledTime >= nextLookCheck) { nextLookCheck = Time.unscaledTime + 0.5f; ApplyLook(false); }

            UpdateFade();
            HandlePointer();
            Think();
            CheckOutOfBounds();
            UpdateVisual();
        }

        void Think()
        {
            if (inside || dragging || !grounded) return;
            if (mode == Mode.Route || mode == Mode.Door || mode == Mode.Ask) return;
            float now = Time.time;
            if (HoldStill)
            {
                // 12/15 파일을 끄는 동안: 걷거나 뛰지 않고 그 자리에 서서 기다림 (일하는 동작은 그대로 둬도 제자리)
                if (mode == Mode.Walk || mode == Mode.Jump) { mode = Mode.Idle; modeUntil = now + 0.3f; }
                if (mode == Mode.Idle || mode == Mode.Work) modeUntil = Mathf.Max(modeUntil, now + 0.3f);
                return;
            }
            if (now < modeUntil) return;

            switch (DesktopState.Current.Status)
            {
                case WorkStatus.Away:
                    SetMode(Mode.Sleep, 4f, 6f);
                    if (UnityEngine.Random.value < 0.3f) ElfSpeech.Say("쿨쿨…", 2f);
                    break;

                case WorkStatus.Working:
                {
                    float r = UnityEngine.Random.value;
                    if (r < 0.65f) SetMode(Mode.Work, 3f, 6f);
                    else if (r < 0.9f) { dir = UnityEngine.Random.value < 0.5f ? -1 : 1; SetMode(Mode.Walk, 0.8f, 1.6f); }
                    else if (!TryJump()) SetMode(Mode.Work, 2f, 4f);
                    break;
                }

                default: // 쉬는 중
                {
                    float r = UnityEngine.Random.value;
                    if (r < 0.3f) SetMode(Mode.Idle, 1f, 2.5f);
                    else if (r < 0.65f) { dir = UnityEngine.Random.value < 0.5f ? -1 : 1; SetMode(Mode.Walk, 1.5f, 4f); }
                    else if (!TryJump()) { dir = -dir; SetMode(Mode.Walk, 1.5f, 3f); }
                    break;
                }
            }
        }

        enum Hop { None, Jumped, Backing }

        /// <summary>바닥(마을 띠 윗면)을 걷다가 바로 앞에 장애물(마을 접기 탭)이 있으면 넘어가는 포물선으로 뛴다.
        /// 도움닫기 거리가 모자랄 만큼 붙어 있으면 한 걸음 물러난다 (Backing).</summary>
        Hop HopOverObstacle(int d)
        {
            if (platforms == null || !platforms.HasObstacle || !grounded) return Hop.None;
            if (standingOn == null || !standingOn.IsGround) return Hop.None;    // 창 위에서는 안 함
            Rect o = platforms.ObstacleRect;
            Vector2 p = rb.position;
            if (p.y > o.yMax - 0.02f) return Hop.None;                          // 이미 장애물보다 높음
            float half = 0.17f * scale;                                          // 몸 반폭
            float ahead = d > 0 ? o.xMin - (p.x + half) : (p.x - half) - o.xMax;
            if (ahead < -0.05f || ahead > 0.5f * scale) return Hop.None;        // 바로 앞(0.5칸 안)에 있을 때만
            float g = Mathf.Abs(Physics2D.gravity.y) * rb.gravityScale;
            if (g < 0.01f) return Hop.None;

            if (ahead < 0.25f * scale)                                           // 너무 붙어 있음 → 뒤로 한 걸음
            {
                rb.linearVelocity = new Vector2(-d * walkSpeed * scale, rb.linearVelocity.y);
                return Hop.Backing;
            }

            float height = o.yMax - p.y + 0.5f * scale;                          // 탭보다 조금 더 높이
            float vy = Mathf.Sqrt(2f * g * height);
            float t = 2f * vy / g;                                               // 같은 높이로 착지
            float dist = ahead + 2f * half + o.width + 0.45f * scale;
            rb.linearVelocity = new Vector2(d * dist / t, vy);
            dir = d;
            return Hop.Jumped;
        }

        void SetMode(Mode m, float minSec, float maxSec)
        {
            mode = m;
            modeUntil = Time.time + UnityEngine.Random.Range(minSec, maxSec);
        }

        /// <summary>닿을 만한 발판을 골라 그 위로 점프 (위로도, 아래로도)</summary>
        public bool TryJump()
        {
            if (platforms == null || !grounded || inside) return false;
            Vector2 feet = rb.position;
            float g = Mathf.Abs(Physics2D.gravity.y) * rb.gravityScale;
            if (g < 0.01f) return false;

            candidates.Clear();
            candidateX.Clear();
            float margin = 0.25f * scale;
            float floor = platforms.GroundY;
            for (int i = 0; i < platforms.Active.Count; i++)
            {
                Platform p = platforms.Active[i];
                if (p == null || p.IsGround || p == standingOn) continue;
                if (p.X1 - p.X0 < margin * 2f + 0.1f) continue;
                if (p.SurfaceY <= floor + 0.1f) continue;       // 바닥(마을 띠)보다 낮은 창

                float dy = p.SurfaceY - feet.y;
                if (dy > maxJumpHeight || dy < -4f || Mathf.Abs(dy) < 0.15f) continue;

                float tx = Mathf.Clamp(feet.x + UnityEngine.Random.Range(-0.6f, 0.6f), p.X0 + margin, p.X1 - margin);
                if (Mathf.Abs(tx - feet.x) > maxJumpDistance) continue;

                candidates.Add(p);
                candidateX.Add(tx);
            }
            if (candidates.Count == 0) return false;

            int pick = UnityEngine.Random.Range(0, candidates.Count);
            float targetX = candidateX[pick];
            float rise = candidates[pick].SurfaceY - feet.y;

            float apex = Mathf.Max(rise, 0f) + 0.45f;          // 발판보다 조금 더 높이 뛰기
            float vy = Mathf.Sqrt(2f * g * apex);
            float tUp = vy / g;
            float tDown = Mathf.Sqrt(2f * (apex - rise) / g);
            float vx = Mathf.Clamp((targetX - feet.x) / (tUp + tDown), -5f, 5f);

            rb.linearVelocity = new Vector2(vx, vy);
            dir = vx >= 0f ? 1 : -1;
            mode = Mode.Jump;
            modeUntil = Time.time + tUp + tDown + 1f;
            return true;
        }

        // ── 마우스: 왼쪽 짧게 = 빠른 선택, 왼쪽 꾹·끌기 = 잡아서 옮기기, 오른쪽 = 메뉴 ──
        void HandlePointer()
        {
            bool left, right;
            Vector2 cursor;
            if (!MaeulPointer.Read(out left, out right, out cursor)) return;

            bool canTouch = !inside && fadeDir == 0 && !hidden;
            bool leftPressed = left && !leftWasDown;
            bool rightPressed = right && !rightWasDown;
            leftWasDown = left;
            rightWasDown = right;

            if (rightPressed && canTouch && !dragging && col.OverlapPoint(cursor))
            {
                pressing = false;
                if (RightClicked != null) RightClicked();
                return;
            }

            if (leftPressed && canTouch && !dragging && mode != Mode.Route && col.OverlapPoint(cursor))
            {
                pressing = true;
                pressAt = cursor;
                pressTime = Time.realtimeSinceStartup;
            }

            if (pressing)
            {
                if (!canTouch || mode == Mode.Route) { pressing = false; }
                else if (!left)
                {
                    pressing = false;                         // 짧게 눌렀다 뗌 → 클릭
                    if (Clicked != null) Clicked();
                }
                else
                {
                    float movedPx = (cursor - pressAt).magnitude * 100f / Mathf.Max(0.01f, MaeulSpace.UiScale);
                    if (movedPx > DragMovePx || Time.realtimeSinceStartup - pressTime > DragHoldSeconds)
                    {
                        pressing = false;
                        BeginDrag(pressAt);
                    }
                }
            }
            else if (!left && dragging)
            {
                EndDrag(true);
            }

            if (dragging) dragTarget = cursor + dragOffset;
        }

        void BeginDrag(Vector2 grabAt)
        {
            if (mode == Mode.Ask) Freeze(false);
            dragging = true;
            mode = Mode.Held;
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.linearVelocity = Vector2.zero;
            dragOffset = rb.position - grabAt;
            dragTarget = lastDragPos = rb.position;
            dragVelocity = Vector2.zero;
            ElfSpeech.Say("으앗!", 1f);
        }

        void EndDrag(bool fling)
        {
            dragging = false;
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.linearVelocity = fling ? Vector2.ClampMagnitude(dragVelocity, 8f) : Vector2.zero;
            mode = Mode.Jump;
            modeUntil = Time.time + 3f;
            grounded = false;
            if (fling) ElfSpeech.Say("휴~", 1.5f);
        }

        void CheckOutOfBounds()
        {
            if (dragging || inside || fadeDir != 0) return;
            Vector2 p = rb.position;
            float gy = platforms != null ? platforms.GroundY : MaeulSpace.GroundY;
            float left = MaeulSpace.ToWorldX(MaeulSpace.WorkArea.Left), right = MaeulSpace.ToWorldX(MaeulSpace.WorkArea.Right);
            if (p.y < gy - 1.5f || p.x < left - 1f || p.x > right + 1f)
            {
                DesktopState.AddLog("엘프가 화면 밖으로 나가서 다시 놓음");
                Respawn();
            }
        }

        // ── 겉모습 (임시: 크기·기울기로만 표현) ──
        void UpdateVisual()
        {
            DesktopState s = DesktopState.Current;
            hidden = s.FullscreenAppInFront;
            bool show = !hidden && !inside;
            if (artPlayer != null) { UpdateArt(show); return; }
            sr.enabled = show;
            sr.flipX = dir < 0;
            Color c = sr.color;
            c.a = alpha;
            sr.color = c;
            if (carrySr != null)
            {
                carrySr.enabled = show && !string.IsNullOrEmpty(carryKind) && carrySr.sprite != null;
                carrySr.flipX = dir < 0;
                carrySr.transform.localPosition = new Vector3(dir < 0 ? -0.17f : 0.17f, 0.24f, 0f);
                Color cc = carrySr.color;
                cc.a = alpha;
                carrySr.color = cc;
            }

            float t = Time.time;
            Vector3 pos = Vector3.zero;
            Vector3 size = Vector3.one;
            float tilt = 0f;
            landSquash = Mathf.MoveTowards(landSquash, 0f, Time.deltaTime * 5f);

            switch (mode)
            {
                case Mode.Walk:
                case Mode.Route: pos.y = Mathf.Abs(Mathf.Sin(t * 10f)) * 0.03f; break;
                case Mode.Work: pos.y = Mathf.Abs(Mathf.Sin(t * 14f)) * 0.05f; tilt = Mathf.Sin(t * 14f) * 6f; break;
                case Mode.Sleep: size = new Vector3(1.15f, 0.78f, 1f); break;
                case Mode.Held: tilt = Mathf.Sin(t * 18f) * 12f; break;
                case Mode.Ask: pos.y = Mathf.Abs(Mathf.Sin(t * 3f)) * 0.02f; break;
                case Mode.Jump:
                    if (!grounded) size = rb.linearVelocity.y > 0f ? new Vector3(0.9f, 1.12f, 1f) : new Vector3(1.05f, 0.95f, 1f);
                    break;
            }
            if (landSquash > 0f) size = Vector3.Scale(size, new Vector3(1f + 0.2f * landSquash, 1f - 0.2f * landSquash, 1f));

            body.localPosition = pos;
            body.localScale = size;
            body.localRotation = Quaternion.Euler(0f, 0f, tilt);
        }

        // ── 진짜 그림 재생 ──
        void UpdateArt(bool show)
        {
            sr.enabled = false;
            landSquash = Mathf.MoveTowards(landSquash, 0f, Time.deltaTime * 5f);
            body.localPosition = Vector3.zero;
            body.localScale = Vector3.one;
            body.localRotation = Quaternion.identity;

            // 걷다가 멈추면 2초 동안은 옆모습 그대로 서 있다가 정면으로 (옆모습 그림이 있을 때)
            string anim = AnimName();
            if (anim == "SideWalk") sideIdleUntil = Time.time + 2f;
            else if (anim == "Idle" && Time.time < sideIdleUntil) anim = "SideIdle";
            artPlayer.Play(anim);
            artPlayer.SetLook(show, dir < 0, alpha);

            if (carrySr != null)
            {
                bool hasItem = !string.IsNullOrEmpty(carryKind) && carrySr.sprite != null;
                carrySr.enabled = show && hasItem;
                carrySr.flipX = dir < 0;
                Vector2 hand = artSet.HandLocalAt(artPlayer.CurrentClip, artPlayer.Frame);
                carrySr.transform.localPosition = new Vector3(dir < 0 ? -hand.x : hand.x, hand.y, 0f);
                Color cc = carrySr.color;
                cc.a = alpha;
                carrySr.color = cc;
            }
        }

        /// <summary>지금 보여 줄 동작 이름 (에셋 규격 문서의 이름)</summary>
        public string AnimName()
        {
            if (dragging || mode == Mode.Held) return "Held";
            switch (mode)
            {
                case Mode.Jump:
                    if (!grounded) return rb.linearVelocity.y > 0.05f ? "Jump" : "Fall";
                    return "Land";
                case Mode.Walk:
                case Mode.Route:
                    // 옆모습 걷기가 있으면 그걸로 (없으면 앞모습 Walk로 대신함)
                    return string.IsNullOrEmpty(carryKind) ? "SideWalk" : "Carry";
                case Mode.Door:
                    // 문으로 들어갈 때는 뒷모습 (물건을 들고 있으면 그대로)
                    if (fadeDir < 0 && string.IsNullOrEmpty(carryKind)) return "BackIdle";
                    break;
                case Mode.Work:
                    return "Work";
                case Mode.Sleep:
                    return "Sleep";
            }
            if (WarningActive) return "Push";
            if (!grounded && mode != Mode.Door && mode != Mode.Inside) return "Fall";
            if (landSquash > 0.3f) return "Land";
            if (mode != Mode.Ask && ElfSpeech.Current != null) return "Talk";
            if (!string.IsNullOrEmpty(carryKind)) return "Carry";
            return "Idle";
        }

        // ── 메뉴·말풍선을 놓을 자리 (IMGUI 좌표) ──

        /// <summary>머리 위 기준점: 발에서 56px 위 (UI 2차 규칙). 진짜 그림이 없을 때는 예전 임시 그림 높이</summary>
        float HeadWorld { get { return (UsingArt ? 0.56f : 0.72f) * scale; } }

        bool HeadGui(out Vector2 p)
        {
            return MaeulPointer.ToGui(transform.position + Vector3.up * HeadWorld, out p);
        }

        /// <summary>이름표 위 4px 가운데 (말풍선 꼬리 끝·메뉴 기준점)</summary>
        public bool GuiHead(out Vector2 gui)
        {
            gui = Vector2.zero;
            if (!ready) return false;
            Vector2 head;
            if (!HeadGui(out head)) return false;
            float gap = 4f * MaeulGui.K;
            float plate = lastPlateHeight > 0f ? lastPlateHeight : 20f * MaeulGui.K;
            gui = new Vector2(head.x, head.y - gap - plate - gap);
            return true;
        }

        /// <summary>머리 오른쪽 옆 (접힌 질문 「?」 자리)</summary>
        public bool GuiHeadSide(out Vector2 gui)
        {
            gui = Vector2.zero;
            if (!ready) return false;
            Vector2 head;
            if (!HeadGui(out head)) return false;
            gui = new Vector2(head.x + Mathf.Max(24f * MaeulGui.K, 24f * scale), head.y + 4f * MaeulGui.K);
            return true;
        }

        /// <summary>발 바로 아래 가운데</summary>
        public bool GuiFeet(out Vector2 gui)
        {
            return MaeulPointer.ToGui(transform.position, out gui);
        }

        float lastPlateHeight;

        // ── 이름표 / 말풍선 ──
        void OnGUI()
        {
            if (!ready || hidden || inside || alpha < 0.5f) return;
            Vector2 head;
            if (!HeadGui(out head)) return;
            MaeulGui.Ensure();
            float gap = 4f * MaeulGui.K;

            DesktopState s = DesktopState.Current;
            string status = string.IsNullOrEmpty(StatusLabel) ? DesktopState.Korean(s.Status) : StatusLabel;
            string code = string.IsNullOrEmpty(StatusCodeNow) ? AutoCode(s.Status) : StatusCodeNow;
            Rect plate = MaeulGui.Nameplate(new Vector2(head.x, head.y - gap), DisplayName + " · " + status, MaeulGui.StatusColor(code));
            lastPlateHeight = plate.height;

            string say = ElfSpeech.Current;
            if (!string.IsNullOrEmpty(say) && mode != Mode.Ask && !ElfQuestion.ShowingAtElf)
                MaeulGui.Say(new Vector2(head.x, plate.y - gap), say);
        }

        static string AutoCode(WorkStatus s)
        {
            switch (s)
            {
                case WorkStatus.Working: return StatusCode.Work;
                case WorkStatus.Away: return StatusCode.Away;
                default: return StatusCode.Rest;
            }
        }

        // ── 손에 드는 물건 (임시 픽셀 그림, 나중에 에셋으로 교체) ──
        static Sprite CarrySprite(string kind)
        {
            Sprite s;
            if (carrySprites.TryGetValue(kind, out s) && s != null) return s;

            string[] rows;
            switch (kind)
            {
                case "book":   rows = new[] { "RRRRRRRR", "RWWWWWWR", "RWWWWWWR", "RWWWWWWR", "RWWWWWWR", "RRRRRRRR" }; break;
                case "pencil": rows = new[] { "PYYYYYYYYD", "PYYYYYYYYD", "PYYYYYYYYD" }; break;
                case "note":   rows = new[] { "WWWWWWWW", "WKKKKKWW", "WWWWWWWW", "WKKKKWWW", "WWWWWWWW" }; break;
                case "card":   rows = new[] { "RRRRRRRR", "RWWWWWWR", "RWGGGGWR", "RWWWWWWR", "RRRRRRRR" }; break;
                case "box":    rows = new[] { "RRRYYRRR", "RRRYYRRR", "YYYYYYYY", "RRRYYRRR", "RRRYYRRR", "RRRYYRRR" }; break;
                default: return null;
            }
            int w = rows[0].Length, h = rows.Length;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            Color32[] px = new Color32[w * h];
            for (int row = 0; row < h; row++)
                for (int x = 0; x < w; x++)
                    px[(h - 1 - row) * w + x] = CarryColor(rows[row][x]);
            tex.SetPixels32(px);
            tex.Apply();
            s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 40f);
            carrySprites[kind] = s;
            return s;
        }

        static Color32 CarryColor(char c)
        {
            switch (c)
            {
                case 'R': return new Color32(200, 80, 63, 255);
                case 'W': return new Color32(255, 248, 235, 255);
                case 'K': return new Color32(120, 120, 140, 255);
                case 'G': return new Color32(79, 154, 92, 255);
                case 'Y': return new Color32(240, 189, 98, 255);
                case 'P': return new Color32(240, 150, 160, 255);
                case 'D': return new Color32(60, 50, 45, 255);
                default: return new Color32(0, 0, 0, 0);
            }
        }
    }
}
