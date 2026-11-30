using System.Collections.Generic;
using Fusion;
using TrustNoOne.Missions;
using UnityEngine;

namespace TrustNoOne.Gimmicks
{
    /// <summary>
    /// [역할] 무중력 사건의 "계획"을 정하고 나눈다. 씬에 NetworkObject 와 함께 1개 둔다 (같은 오브젝트에 화면 부품 ZeroGEventView).
    ///  - 호스트: 미션 배정이 끝난 순간(= 판 시작, MissionManager.OnMissionsAssigned)에 판 시작 시각을 적고 버튼 상태를 비운다
    ///  - (17f) 호스트: 매 틱 공개 단체 미션 상태를 보고 완료로 센 칸을 더해, 2개가 되면 버튼 자리 4곳 중 1곳을 무작위로 골라 [Networked] 로 나눈다.
    ///    버튼이 있는 동안 살아 있는 플레이어 발 위치로 밟음을 판정 → 밟은 사람 · 밟은 시각(= 경고 시작) · 무중력 길이(60 ~ 120초)를 계획으로 나눈다
    ///  - 모든 PC: 같은 [Networked] 값과 같은 틱 시각(Runner.SimulationTime)으로 Evaluate 를 계산한다
    ///    → 이동 부품(ZeroGMovement)이 그 틱의 단계로 평소 ↔ 무중력 이동을 바꾸고, 화면 부품이 경고(밟은 사람만) · 게이지(모두)를 그리고,
    ///    이 관리자가 버튼 자리 그림을 켜고 끈다 (Render)
    /// [이유] 접근법 1 (사용자 결정) — 플레이어를 다시 만들지 않고, 늦게 들어온 PC 도 [Networked] 로 같은 값을 받는다 (16a 암전 관리자와 같은 방식).
    ///  (17f) 접근법 A — 버튼마다 네트워크 오브젝트를 두지 않고 이 관리자가 자리 번호 · 밟은 사람을 나눈다 (18a 가스 관리자처럼 호스트가 위치로 판정).
    ///  계획은 17b 와 같은 ZeroGPlan(경고 시작 = 밟은 순간) 이라 떠오르기 · 뒤집기 · 되돌기 · 게이지 계산은 그대로다.
    ///  (17c) 뒤집힌 각도 · 떠오르기 속도도 같은 계획 · 같은 시각으로 계산한다 (ZeroGFlip) — 새로 나누는 값은 떠오르는 높이 하나
    ///  (17d 테스트 후) 떠오르는 높이는 사람마다 재고(ZeroGMovement) 이 값은 못 찾을 때만 · 되돌기 동안 중력을 켜라고 알림 (FallsNow — 17d 명세 9장 ZG92 · ZG93)
    /// [근거] 17b 명세 ZG50 · ZG55 · ZG63, 17c 명세 ZG68 · ZG71 · ZG76,
    ///  17f 명세 ZG114 ~ ZG123 · ZG126 · ZG128 (기획서 0장 "미션 2개 완료 후 … 버튼 밟으면 … 1-2분 사이 랜덤") — 17b 의 120초 자동 시작 · 암전 피하기(ZG44 · ZG46 · ZG54) 바뀜
    /// </summary>
    public class ZeroGEventManager : NetworkBehaviour
    {
        [Header("버튼 (17f 명세 ZG114 · ZG122 — 기획서 0장)")]
        [Tooltip("버튼이 생기는 단체 미션 완료 수 — 기획서 \"미션 2개\" (질문 1 A 단체 미션)")]
        [SerializeField] private int requiredTeamMissions = ZeroGButtonRules.DefaultRequiredTeamMissions;
        [Tooltip("버튼 자리 (메뉴가 채운다 — 4~12 는 그림 2 의 4곳). 이 중 1곳을 무작위로")]
        [SerializeField] private ZeroGButtonSpot[] buttonSpots = new ZeroGButtonSpot[0];
        [Tooltip("밟음: 버튼 가운데에서 가로 거리(m) — 그림 반지름 0.5 + 여유 (Claude 제안)")]
        [SerializeField] private float pressRadius = ZeroGButtonRules.DefaultPressRadius;
        [Tooltip("밟음: 발과 버튼의 높이 차(m) 안 — 같은 바닥이면 됨 (Claude 제안)")]
        [SerializeField] private float pressHeight = ZeroGButtonRules.DefaultPressHeight;

        [Header("무중력 시간 (밟는 순간 [Networked] 로 나눔)")]
        [Tooltip("경고 문구 + 카운트다운 길이(초) — 기획서 \"5초후 무중력이 시작됩니다\" (밟은 사람만 보임)")]
        [SerializeField] private float warningSeconds = ZeroGSchedule.DefaultWarningSeconds;
        [Tooltip("무중력 길이 최소(초) = 게이지 길이 (떠오르기 포함) — 기획서 \"1-2분 사이 랜덤\" (ZG123). 테스트에서 줄여 보려면 최소 · 최대를 바꾼 뒤 F2")]
        [SerializeField] private float minZeroGSeconds = ZeroGButtonRules.DefaultMinZeroGSeconds;
        [Tooltip("무중력 길이 최대(초) — 최소 ~ 최대에서 고르게")]
        [SerializeField] private float maxZeroGSeconds = ZeroGButtonRules.DefaultMaxZeroGSeconds;
        [Tooltip("떠오르기(초) — 무중력 길이 안. 이 동안 떠오르며 몸을 180° 돌린다 (17c ZG68 — 2초는 Claude 제안)")]
        [SerializeField] private float riseSeconds = ZeroGSchedule.DefaultRiseSeconds;
        [Tooltip("되돌기(초) — 무중력 길이의 끝. 중력이 켜져 떨어지면서 몸을 되돌리고, 끝나는 순간(게이지 0) 평소 이동 (17d 테스트 후 ZG93 → 17e ZG104 — 기본 0.5초: 4 m 방 가운데에서 0° 로 착지)")]
        [SerializeField] private float returnSeconds = ZeroGSchedule.DefaultReturnSeconds;
        [Tooltip("천장 · 바닥을 못 찾을 때 떠오르는 높이(m) — 17c 질문 2 A. 보통은 사람마다 재서 방 높이 가운데로 (17d 테스트 후 ZG91 · ZG92)")]
        [SerializeField] private float riseHeight = ZeroGFlip.DefaultRiseHeight;

        /// <summary>플레이어 목록을 다시 찾는 간격(초) — 18a 가스 관리자와 같은 생각 (매 틱 찾지 않게)</summary>
        private const float RefreshSeconds = 1f;

        // ───────────── 공개 상태 ([Networked], 전원에게 복제) ─────────────

        /// <summary>판 시작 시각 (Runner.SimulationTime) — 배정 끝 알림을 받은 순간</summary>
        [Networked] public float RoundStartTime { get; private set; }

        /// <summary>배정 끝 알림을 받았나 — 거짓이면 아직 판 전</summary>
        [Networked] public NetworkBool RoundStarted { get; private set; }

        /// <summary>이번 판 계획이 있나 (17f: 버튼이 밟혔나)</summary>
        [Networked] public NetworkBool Planned { get; private set; }

        /// <summary>판 시작 후 몇 초에 경고가 시작되나 (17f: 밟은 순간)</summary>
        [Networked] public float StartOffset { get; private set; }

        // 구간 길이 — 호스트가 Play 중 Inspector 로 바꿔도 모든 PC 가 같은 값을 쓰게 계획과 함께 나눈다 (ZG53)
        [Networked] public float WarningSeconds { get; private set; }
        [Networked] public float ZeroGSeconds { get; private set; }
        [Networked] public float RiseSeconds { get; private set; }
        [Networked] public float ReturnSeconds { get; private set; }

        /// <summary>(17c) 떠오르는 높이(m) — 계획과 함께 나눈다 (ZG76 — 구간 길이와 같은 까닭)</summary>
        [Networked] public float RiseHeight { get; private set; }

        /// <summary>(17f) 완료로 센 단체 미션 칸 (비트 — 한 번 센 칸은 빼지 않음, ZG115)</summary>
        [Networked] public int CompletedMask { get; private set; }

        /// <summary>(17f) 버튼이 생긴 자리 번호 (0 ~ 3, 없으면 −1). 밟힌 뒤에도 어느 자리였는지 남긴다 (그림은 꺼짐)</summary>
        [Networked] public int ButtonSpot { get; private set; }

        /// <summary>(17f) 밟은 사람 (없으면 PlayerRef.None) — 이 PC 가 밟은 사람이면 경고를 그린다 (ZG117)</summary>
        [Networked] public PlayerRef Presser { get; private set; }

        private MissionManager missionManager;
        private readonly List<PlayerHealth> players = new List<PlayerHealth>();
        private float refreshTimer;
        private bool warnedNoSpots;

        /// <summary>씬의 사건 관리자 (없으면 null — 그 씬은 무중력 없음, ZG58)</summary>
        public static ZeroGEventManager Instance { get; private set; }

        /// <summary>
        /// 이 러너에서 지금 틱에 무중력 이동을 쓰나 (ZeroGMovement 가 매 틱 맨 앞에서 묻는다 — ZG57).
        /// 관리자가 없거나 다른 러너의 것이면 거짓 (평소 이동).
        /// </summary>
        public static bool UsesZeroGMovementNow(NetworkRunner runner)
        {
            ZeroGEventManager manager = Instance;

            if (manager == null || manager.Object == null || !manager.Object.IsValid || manager.Runner != runner)
                return false;

            return ZeroGSchedule.UsesZeroGMovement(manager.Evaluate().Phase);
        }

        /// <summary>(17c) 이 러너의 지금 틱 뒤집힌 각도(도) — 조작 돌리기용 (ZeroGMovement — 되감아도 같은 틱이면 같은 값, ZG71 · ZG72)</summary>
        public static float RollDegreesNow(NetworkRunner runner)
        {
            return runner != null ? RollDegreesAt(runner, (float)runner.SimulationTime) : 0f;
        }

        /// <summary>(17c) 주어진 Runner 시각의 뒤집힌 각도(도) — 화면 · 몸 돌리기용, 그릴 때는 LocalRenderTime · RemoteRenderTime (ZG71)</summary>
        public static float RollDegreesAt(NetworkRunner runner, float time)
        {
            ZeroGEventManager manager = Find(runner);

            if (manager == null || !manager.RoundStarted)
                return 0f;

            return ZeroGFlip.RollDegrees(ZeroGSchedule.Evaluate(manager.Plan, time - manager.RoundStartTime));
        }

        /// <summary>
        /// (17c) 이번 틱에 위로 더할 떠오르기 속도(m/s) — ZeroGMovement 가 관성과 따로 더한다 (ZG68 · ZG76).
        /// (17d 테스트 후) 높이는 그 사람이 들어갈 때 잰 값 (방 높이 가운데까지 — ZG91)
        /// </summary>
        public static float RiseSpeedNow(NetworkRunner runner, float height)
        {
            ZeroGEventManager manager = Find(runner);

            if (manager == null || !manager.RoundStarted)
                return 0f;

            return ZeroGFlip.RiseSpeed(manager.Plan, manager.Elapsed, runner.DeltaTime, height);
        }

        /// <summary>(17d 테스트 후) 천장 · 바닥을 못 찾을 때 떠오르는 높이 — 관리자 [Networked] RiseHeight, 관리자가 없으면 기본 1 m (ZG92)</summary>
        public static float RiseHeightNow(NetworkRunner runner)
        {
            ZeroGEventManager manager = Find(runner);
            return manager != null ? manager.RiseHeight : ZeroGFlip.DefaultRiseHeight;
        }

        /// <summary>(17d 테스트 후) 이 러너의 지금 틱에 무중력 이동 중 중력을 켜나 — 되돌기 (ZeroGMovement — 되감아도 같은 틱이면 같은 답, ZG93 · ZG94)</summary>
        public static bool FallsNow(NetworkRunner runner)
        {
            ZeroGEventManager manager = Find(runner);
            return manager != null && ZeroGSchedule.UsesGravity(manager.Evaluate().Phase);
        }

        /// <summary>
        /// (17d) 이 러너의 지금 틱이 무중력 단계(완전히 뒤집힌 동안)인가 — 발밑 닿은 시간은 이때만 센다
        /// (ZeroGMovement — 되감아도 같은 틱이면 같은 답, 17d ZG83 · 질문 2 A). 떠오르기 · 되돌기는 거짓
        /// </summary>
        public static bool FloatingNow(NetworkRunner runner)
        {
            ZeroGEventManager manager = Find(runner);
            return manager != null && manager.Evaluate().Phase == ZeroGPhase.Floating;
        }

        /// <summary>이 러너의 살아 있는 관리자 (없거나 다른 러너의 것이면 null)</summary>
        private static ZeroGEventManager Find(NetworkRunner runner)
        {
            ZeroGEventManager manager = Instance;
            return manager != null && manager.Object != null && manager.Object.IsValid && manager.Runner == runner ? manager : null;
        }

        /// <summary>지금 계획 (없으면 ZeroGPlan.None)</summary>
        public ZeroGPlan Plan => Planned
            ? new ZeroGPlan(StartOffset, new ZeroGTiming(WarningSeconds, ZeroGSeconds, RiseSeconds, ReturnSeconds))
            : ZeroGPlan.None;

        /// <summary>판 시작 후 지난 초 (판 시작 전이면 0)</summary>
        public float Elapsed => RoundStarted ? (float)Runner.SimulationTime - RoundStartTime : 0f;

        /// <summary>(17f) 이 PC 의 플레이어가 버튼을 밟은 사람인가 — 경고는 이때만 (ZG117)</summary>
        public bool IsLocalPresser => Object != null && Object.IsValid && Planned && !Presser.IsNone && Runner.LocalPlayer == Presser;

        /// <summary>(17f) 완료로 센 단체 미션 수</summary>
        public int CompletedTeamMissions => ZeroGButtonRules.Count(CompletedMask);

        /// <summary>(17f) 디버그 한 줄 — "단체 미션 1/2 · 기다림" / "자리 3 · 밟기 기다림" / "밟힘 (플레이어 2)" (ZG129)</summary>
        public string DescribeButton()
        {
            if (Object == null || !Object.IsValid || !RoundStarted)
                return "판 시작 전";

            return ZeroGButtonRules.Describe(CompletedTeamMissions, requiredTeamMissions, ButtonSpot,
                Planned && !Presser.IsNone ? Presser.PlayerId : -1, SpotCount);
        }

        /// <summary>지금 틱의 상태 (판 시작 전 · 아직 안 밟힘이면 단계 없음)</summary>
        public ZeroGState Evaluate()
        {
            if (Object == null || !Object.IsValid || !RoundStarted)
                return ZeroGState.Of(ZeroGPhase.None);

            return ZeroGSchedule.Evaluate(Plan, Elapsed);
        }

        private int SpotCount => buttonSpots != null ? buttonSpots.Length : 0;

        /// <summary>버튼 그림이 지금 켜져야 하나 — 자리가 정해졌고 아직 안 밟힘</summary>
        private bool ButtonShown => RoundStarted && ButtonSpot >= 0 && !Planned;

        // ═════════════════════════════════════════════════════════════
        //  수명 주기
        // ═════════════════════════════════════════════════════════════

        public override void Spawned()
        {
            Instance = this;

            if (!HasStateAuthority)
                return;

            ButtonSpot = -1;
            Presser = PlayerRef.None;

            // 미션 관리자도 씬에 놓인 오브젝트라 처음부터 찾을 수 있다 (암전 관리자와 같음)
            missionManager = FindFirstObjectByType<MissionManager>();

            if (missionManager == null)
            {
                Debug.LogWarning("[ZeroGEventManager] 씬에 MissionManager 가 없어 판 시작 · 단체 미션을 알 수 없습니다 — 이번 판 버튼 없음 (F2 테스트는 됨)");
                return;
            }

            missionManager.OnMissionsAssigned += OnMissionsAssigned;
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            if (missionManager != null)
                missionManager.OnMissionsAssigned -= OnMissionsAssigned;

            if (Instance == this)
                Instance = null;
        }

        public override void FixedUpdateNetwork()
        {
            if (!HasStateAuthority || !RoundStarted || Planned)
                return;

            if (ButtonSpot < 0)
                CountTeamMissions();
            else
                CheckPress();
        }

        /// <summary>모든 PC: 버튼 자리 그림을 [Networked] 자리 번호에 맞춘다 (늦게 들어온 PC 도 같음)</summary>
        public override void Render()
        {
            if (buttonSpots == null)
                return;

            bool shown = ButtonShown;

            for (int i = 0; i < buttonSpots.Length; i++)
            {
                if (buttonSpots[i] != null)
                    buttonSpots[i].SetShown(shown && i == ButtonSpot);
            }
        }

        // ═════════════════════════════════════════════════════════════
        //  버튼 (호스트)
        // ═════════════════════════════════════════════════════════════

        /// <summary>호스트: 미션 배정이 끝난 순간 = 판 시작. 버튼 상태를 비운다 (17f)</summary>
        private void OnMissionsAssigned(IReadOnlyList<PlayerRef> citizens, IReadOnlyList<PlayerRef> killers)
        {
            RoundStartTime = (float)Runner.SimulationTime;
            RoundStarted = true;
            ClearButton();
            Debug.Log($"[ZeroGEventManager] 판 시작 — 단체 미션 {requiredTeamMissions}개 완료 뒤 버튼 (자리 {SpotCount}곳)");
        }

        private void ClearButton()
        {
            Planned = false;
            CompletedMask = 0;
            ButtonSpot = -1;
            Presser = PlayerRef.None;
        }

        /// <summary>호스트: 공개 단체 미션 상태에서 완료 칸을 더하고, 필요한 수가 되면 자리를 뽑는다 (ZG114 · ZG115)</summary>
        private void CountTeamMissions()
        {
            if (missionManager == null || missionManager.Object == null || !missionManager.Object.IsValid)
                return;

            int mask = CompletedMask;
            int count = Mathf.Min(missionManager.TeamMissionCount, ZeroGButtonRules.MaxSlots);

            for (int i = 0; i < count; i++)
                mask = ZeroGButtonRules.Latch(mask, i, missionManager.TeamMissions[i].Status == ObjectiveStatus.Completed);

            if (mask != CompletedMask)
            {
                CompletedMask = mask;
                Debug.Log($"[ZeroGEventManager] 단체 미션 완료 {ZeroGButtonRules.Count(mask)}/{requiredTeamMissions}");
            }

            if (ZeroGButtonRules.ReadyToSpawn(ZeroGButtonRules.Count(mask), requiredTeamMissions))
                SpawnButton("단체 미션");
        }

        /// <summary>호스트: 자리 하나를 무작위로 골라 나눈다. 자리가 없으면 경고 한 번 (그 판 버튼 없음)</summary>
        private bool SpawnButton(string reason)
        {
            int spot = ZeroGButtonRules.PickSpot(SpotCount, Random.value);

            if (spot < 0 || buttonSpots[spot] == null)
            {
                if (!warnedNoSpots)
                {
                    warnedNoSpots = true;
                    Debug.LogWarning("[ZeroGEventManager] 버튼 자리가 없거나 빈 칸입니다 — 메뉴 SuHan/Install Zero-G To 4~12 (테스트 씬은 SuHan/Build Zero-G Test Scene) 를 다시 돌리세요. 이번 판 버튼 없음");
                }

                return false;
            }

            ButtonSpot = spot;
            Vector3 at = buttonSpots[spot].Position;
            Debug.Log($"[ZeroGEventManager] 버튼 생김 ({reason}) — 자리 {spot + 1}/{SpotCount} · 위치 ({at.x:0.0}, {at.y:0.00}, {at.z:0.0})");
            return true;
        }

        /// <summary>호스트: 살아 있는 플레이어 발 위치로 밟음을 판정한다 (ZG121 · ZG122)</summary>
        private void CheckPress()
        {
            refreshTimer += Runner.DeltaTime;

            if (refreshTimer >= RefreshSeconds || players.Count == 0)
            {
                refreshTimer = 0f;
                players.Clear();
                players.AddRange(FindObjectsByType<PlayerHealth>(FindObjectsSortMode.None));   // 관전자는 PlayerHealth 가 없어 목록에 없다
            }

            ZeroGButtonSpot spot = ButtonSpot < SpotCount ? buttonSpots[ButtonSpot] : null;

            if (spot == null)
                return;

            Vector3 center = spot.Position;
            PlayerRef best = PlayerRef.None;
            float bestDistanceSq = 0f;

            foreach (PlayerHealth health in players)
            {
                if (health == null || health.Object == null || !health.Object.IsValid || health.IsDead || health.IsEscaped)
                    continue;

                Vector3 d = health.transform.position - center;

                if (!ZeroGButtonRules.IsOnButton(d.x, d.y, d.z, pressRadius, pressHeight))
                    continue;

                PlayerRef player = health.Object.InputAuthority;
                float distanceSq = d.x * d.x + d.z * d.z;

                if (ZeroGButtonRules.IsBetterPresser(distanceSq, player.PlayerId, bestDistanceSq, best.IsNone ? -1 : best.PlayerId))
                {
                    best = player;
                    bestDistanceSq = distanceSq;
                }
            }

            if (!best.IsNone)
                Press(best);
        }

        /// <summary>호스트: 밟음 → 지금을 경고 시작으로, 길이를 뽑아 계획을 나눈다 (ZG117 · ZG123)</summary>
        private void Press(PlayerRef player)
        {
            float zeroG = ZeroGButtonRules.PickZeroGSeconds(minZeroGSeconds, maxZeroGSeconds, Random.value);
            ZeroGTiming timing = ZeroGSchedule.Normalize(new ZeroGTiming(warningSeconds, zeroG, riseSeconds, returnSeconds));
            ApplyPlan(new ZeroGPlan(Elapsed, timing));
            Presser = player;
            Debug.Log($"[ZeroGEventManager] 버튼 밟힘 — 플레이어 {player.PlayerId} · 자리 {ButtonSpot + 1} · 경고 {timing.WarningSeconds:0.#}초 뒤 무중력 {timing.ZeroGSeconds:0.0}초 " +
                      $"(떠오르기 {timing.RiseSeconds:0.#} · 되돌기 {timing.ReturnSeconds:0.#} · 못 찾을 때 높이 {RiseHeight:0.#} m · 범위 {minZeroGSeconds:0} ~ {maxZeroGSeconds:0}초)");
        }

        /// <summary>
        /// (테스트 — ZG128, F2: 테스트 글자 · 미션 디버그 패널) 호스트: 버튼을 지금 무작위 자리에 생기게 한다 (단체 미션 조건 무시).
        /// 판 시작 전이면 지금을 판 시작으로 둔다. 사건 중(경고 ~ 되돌기)이면 하지 않는다. 이미 끝났으면 다시 (테스트 반복).
        /// </summary>
        public bool SpawnButtonNowForTest(out string message)
        {
            if (!HasStateAuthority)
            {
                message = "호스트만 버튼을 바로 생기게 할 수 있습니다";
                return false;
            }

            ZeroGPhase phase = Evaluate().Phase;

            if (phase != ZeroGPhase.None && phase != ZeroGPhase.Waiting && phase != ZeroGPhase.Ended)
            {
                message = $"이미 사건 중 ({phase}) — 끝난 뒤 다시";
                return false;
            }

            if (ButtonShown)
            {
                message = $"(테스트) 버튼이 이미 자리 {ButtonSpot + 1} 에 있음 — 밟으면 시작";
                return false;
            }

            if (!RoundStarted)
            {
                RoundStartTime = (float)Runner.SimulationTime;
                RoundStarted = true;
            }

            int keptMask = CompletedMask;
            ClearButton();
            CompletedMask = keptMask;

            bool spawned = SpawnButton("테스트 F2");
            message = spawned
                ? $"(테스트) 버튼 생김 — 자리 {ButtonSpot + 1}/{SpotCount} · 밟으면 {warningSeconds:0.#}초 뒤 무중력 {minZeroGSeconds:0} ~ {maxZeroGSeconds:0}초"
                : "(테스트) 버튼 자리가 없음 — 메뉴로 설치";
            Debug.Log($"[ZeroGEventManager] {message}");
            return spawned;
        }

        private void ApplyPlan(ZeroGPlan plan)
        {
            Planned = plan.Planned;
            StartOffset = plan.StartOffset;
            WarningSeconds = plan.Timing.WarningSeconds;
            ZeroGSeconds = plan.Timing.ZeroGSeconds;
            RiseSeconds = plan.Timing.RiseSeconds;
            ReturnSeconds = plan.Timing.ReturnSeconds;
            RiseHeight = riseHeight > 0f ? riseHeight : 0f;   // 17c: NaN · 음수 → 0 (뜨지 않음)
        }
    }
}
