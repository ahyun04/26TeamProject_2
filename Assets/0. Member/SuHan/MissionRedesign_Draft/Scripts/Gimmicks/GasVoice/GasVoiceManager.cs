using System.Collections.Generic;
using Fusion;
using LockdownProtocol.Lobby;
using TrustNoOne.Missions;
using UnityEngine;

namespace TrustNoOne.Gimmicks
{
    /// <summary>[역할] 한 사람의 변조 상태 중 모든 PC 가 알아야 하는 것 ([Networked] 사전 값 — 화면 · 18b 목소리)</summary>
    public struct GasVoiceStatus : INetworkStruct
    {
        /// <summary>1 ~ 3 단계 (사전에 있으면 변조 중)</summary>
        public int Stage;

        /// <summary>변조가 끝나는 시각 (Runner.SimulationTime)</summary>
        public float EndTime;

        /// <summary>마지막 피폭 순간의 남은 시간 = 막대가 가득일 때 (GV9)</summary>
        public float StageSeconds;

        /// <summary>피폭 횟수 — 바뀌면 화면이 연두 안개를 띄운다 (GV10)</summary>
        public int Hits;
    }

    /// <summary>
    /// [역할] 가스 피폭 → 목소리 변조의 판정 · 나눔. 씬에 NetworkObject 와 함께 1개 (같은 오브젝트에 GasVoiceView).
    ///  - 호스트: 매 틱 살아 있는 플레이어마다 "아직 새는 배관 자리의 2 m 안인가"(PipeLeakStation.IsNearLeak)를 보고
    ///    GasExposureRules.Step 으로 2초 연속 · 3초 안 단계 상승 · 30 / 60 / 90초를 계산 → 변조 중인 사람만 [Networked] 사전에 적는다
    ///  - 모든 PC: 사전에서 자기 값을 읽는다 (화면 GasVoiceView · 18b 목소리 부품)
    ///  - 테이프를 붙이는 사람도 피폭 (14a 피해와 달리 — 피격 알림을 쓰지 않아 F 누르기를 끊지 않는다). 죽음 · 탈출이면 풀림
    /// [이유] 접근법 A (사용자 결정) — 16a 암전 · 17b 무중력과 같은 "씬 관리자 + [Networked]" 틀. 혼자 씬 플레이어(팀원 프리팹)를 바꾸지 않고,
    ///  늦게 들어온 PC 도 같은 값을 받는다. 판정은 호스트 한 곳 — 손님 PC 마다 다르게 세지 않게.
    /// [근거] 기획서 2장 · 3장 · 6장, 18a 명세 GV2 · GV7 · GV8 · GV11 · GV14 ~ GV17
    /// [18b 목소리] 헬륨 배수 · 전환 시간 칸을 둔다 — 보내는 쪽 부품(GasVoicePitchSender)과 혼자 들어 보기(GasVoiceMonitor)가 읽는다.
    ///  씬 오브젝트 칸이라 모든 PC 가 같은 값 (18b 명세 GV21 · GV23)
    ///  (테스트 후 추가 ①-2) "툭툭 끊김" → 창 · 파형 맞추기 · 찾는 범위 · 섞는 양 칸 + 슬라이더 — Play 중에 바꾸면 바로 적용 (GV35 ~ GV39).
    ///  보내는 쪽 처리라 말하는 사람 PC 의 값이 쓰인다 (에디터 Play 중 바꾼 값은 그 PC 에만 — 정한 숫자는 기본값으로 옮겨 다시 빌드)
    /// </summary>
    public class GasVoiceManager : NetworkBehaviour
    {
        // 사전 칸 수 = 방 최대 인원 (16a KB13 과 같은 값)
        private const int MaxPlayers = RoomManager.AbsoluteMaxPlayers;

        // GV15: 플레이어 · 배관 목록을 다시 찾는 간격(초) — 위치 판정은 매 틱
        private const float RefreshSeconds = 1f;

        /// <summary>씬의 관리자 (없으면 null) — 화면 · 테스트 패널 · 18b 목소리 부품이 찾는다</summary>
        public static GasVoiceManager Instance { get; private set; }

        [Header("피폭 범위 (기획서 6장 — 질문 1 A)")]
        [Tooltip("아직 새는 자리에서 이 수평 거리(m) 안이면 가스 속 — 기획서 6장 \"피폭 반경 2m\". 14a 피해 범위(1.2 m)와 따로")]
        [SerializeField] private float gasRadius = 2f;

        [Tooltip("새는 자리와 높이 차가 이 안(m)일 때만 — 14a 와 같은 기준 (다른 층 빼기)")]
        [SerializeField] private float gasHeightRange = 2f;

        [Header("피폭 시간 (기획서 2 · 3 · 6장 — 질문 2 B)")]
        [Tooltip("가스 속에 이만큼(초) 연속이면 피폭 1회")]
        [SerializeField] private float exposeSeconds = 2f;

        [Tooltip("직전 피폭에서 이만큼(초) 안에 다음 피폭이면 단계 +1, 아니면 다시 1단계")]
        [SerializeField] private float stackWindowSeconds = 3f;

        [Tooltip("1단계(1회) 변조 시간(초)")]
        [SerializeField] private float stage1Seconds = 30f;

        [Tooltip("2단계(2회) 변조 시간(초)")]
        [SerializeField] private float stage2Seconds = 60f;

        [Tooltip("3단계(3회 이상) 변조 시간(초)")]
        [SerializeField] private float stage3Seconds = 90f;

        [Header("목소리 변조 (기획서 3 · 5장 — 18b 질문 1 B)")]
        [Tooltip("변조 중 음높이 배수 — 1.5 = +7 반음 (헬륨). 1 · 2 · 3단계 모두 같은 높이 (기획서 3장 표 효과 문장이 같음). 0.5 ~ 2.5 로 묶음")]
        [Range(VoicePitchShifter.MinRatio, VoicePitchShifter.MaxRatio)]
        [SerializeField] private float heliumPitchRatio = VoicePitchSettings.DefaultRatio;

        [Tooltip("변조가 시작 · 끝날 때 원래 ↔ 헬륨 목소리로 옮겨 가는 시간(초) — 뚝 끊기는 소리 방지 (Claude 제안)")]
        [Range(0f, 2f)]
        [SerializeField] private float pitchGlideSeconds = VoicePitchSettings.DefaultGlideSeconds;

        [Header("목소리 변조 — 끊김 조절 (테스트 후 추가 ①-2 · Play 중 바로 적용)")]
        [Tooltip("창 길이(초) — 두 읽기 바늘이 한 바퀴 도는 지연. 길면 이어 붙이는 횟수가 줄고 메아리 느낌이 는다. 0.04 = 18b 처음 값")]
        [Range(0.01f, 0.2f)]
        [SerializeField] private float pitchWindowSeconds = VoicePitchSettings.DefaultWindowSeconds;

        [Tooltip("파형 맞춰 이어 붙이기 — 바늘이 건너뛸 때 다른 바늘과 파형이 가장 잘 맞는 자리로 (끊김 줄이기). 끄면 18b 처음 방식")]
        [SerializeField] private bool pitchAlignSplice = true;

        [Tooltip("맞출 자리 찾는 범위(초, ±) — 낮은 목소리(한 주기가 긴 소리)까지 맞추려면 길게. 길수록 계산이 늘어남")]
        [Range(0.002f, 0.03f)]
        [SerializeField] private float pitchAlignSearchSeconds = VoicePitchSettings.DefaultSearchSeconds;

        [Tooltip("바꾼 소리 섞는 양 — 1 = 헬륨 목소리만, 1 보다 작으면 원래 목소리를 조금 남김 (끊김이 덜 들리지만 헬륨 느낌도 약해짐)")]
        [Range(0f, 1f)]
        [SerializeField] private float pitchMix = VoicePitchSettings.DefaultMix;

        /// <summary>변조 중인 사람만 (회복하면 지움) — 모든 PC 에 복제</summary>
        [Networked, Capacity(MaxPlayers)]
        public NetworkDictionary<PlayerRef, GasVoiceStatus> Statuses => default;

        // 호스트 전용: 전체 상태 (노출 시간 · 직전 피폭 시각 — 화면에는 필요 없음)
        private readonly Dictionary<PlayerRef, GasExposure> exposures = new Dictionary<PlayerRef, GasExposure>();
        private readonly List<PlayerHealth> players = new List<PlayerHealth>();
        private readonly List<PipeLeakStation> pipes = new List<PipeLeakStation>();
        private readonly List<PlayerRef> stale = new List<PlayerRef>();
        private float refreshTimer = RefreshSeconds;
        private MissionManager missionManager;

        public GasExposureSettings Settings => new GasExposureSettings
        {
            ExposeSeconds = exposeSeconds,
            StackWindowSeconds = stackWindowSeconds,
            Stage1Seconds = stage1Seconds,
            Stage2Seconds = stage2Seconds,
            Stage3Seconds = stage3Seconds,
        };

        /// <summary>18b GV21: 변조 중 음높이 배수 (칸 값 그대로 — 묶기는 VoicePitchShifter.TargetFor)</summary>
        public float HeliumPitchRatio => heliumPitchRatio;

        /// <summary>18b GV22: 전환 시간 (초)</summary>
        public float PitchGlideSeconds => pitchGlideSeconds;

        /// <summary>(테스트 후 추가 ①-2 — GV35 ~ GV38) 조절 칸 묶음 (범위 묶기 포함) — 보내는 부품 · 들어 보기가 매 프레임 읽는다</summary>
        public VoicePitchSettings PitchSettings => new VoicePitchSettings
        {
            Ratio = heliumPitchRatio,
            GlideSeconds = pitchGlideSeconds,
            WindowSeconds = pitchWindowSeconds,
            AlignSplice = pitchAlignSplice,
            SearchSeconds = pitchAlignSearchSeconds,
            Mix = pitchMix,
        }.Sanitized();

        /// <summary>지금 시각 (모든 PC 같은 흐름 — GV14)</summary>
        public float Now => (float)Runner.SimulationTime;

        /// <summary>그 플레이어가 지금 변조 중이면 true + 값 (모든 PC)</summary>
        public bool TryGetStatus(PlayerRef player, out GasVoiceStatus status)
        {
            if (Object == null || !Object.IsValid || !Statuses.TryGet(player, out status))
            {
                status = default;
                return false;
            }

            return GasExposureRules.IsActive(status.Stage, status.EndTime, Now);
        }

        /// <summary>(호스트 · 테스트 줄) 그 플레이어의 전체 상태 — 가스 속 시간까지. 손님 PC 에서는 false</summary>
        public bool TryGetHostExposure(PlayerRef player, out GasExposure exposure)
        {
            return exposures.TryGetValue(player, out exposure);
        }

        // ═════════════════════════════════════════════════════════════
        //  수명 주기
        // ═════════════════════════════════════════════════════════════

        public override void Spawned()
        {
            Instance = this;

            if (!HasStateAuthority)
                return;

            missionManager = FindFirstObjectByType<MissionManager>();

            if (missionManager != null)
                missionManager.OnMissionsAssigned += OnMissionsAssigned;
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            if (missionManager != null)
                missionManager.OnMissionsAssigned -= OnMissionsAssigned;

            if (Instance == this)
                Instance = null;
        }

        /// <summary>GV14: 새 판 — 기록을 비운다 (지난 판 단계가 이어지지 않게)</summary>
        private void OnMissionsAssigned(IReadOnlyList<PlayerRef> citizens, IReadOnlyList<PlayerRef> killers)
        {
            exposures.Clear();
            Statuses.Clear();
            Debug.Log("[GasVoiceManager] 판 시작 — 피폭 기록 비움");
        }

        // ═════════════════════════════════════════════════════════════
        //  호스트: 매 틱 판정
        // ═════════════════════════════════════════════════════════════

        public override void FixedUpdateNetwork()
        {
            if (!HasStateAuthority)
                return;

            refreshTimer += Runner.DeltaTime;

            if (refreshTimer >= RefreshSeconds)
            {
                refreshTimer = 0f;
                Refresh();
            }

            float now = Now;
            float dt = Runner.DeltaTime;
            GasExposureSettings settings = Settings;

            foreach (PlayerHealth health in players)
            {
                if (health == null || health.Object == null || !health.Object.IsValid)
                    continue;

                PlayerRef player = health.Object.InputAuthority;

                // GV8: 죽음 · 탈출이면 풀림 (관전자는 PlayerHealth 가 없어 목록에 없다)
                if (health.IsDead || health.IsEscaped)
                {
                    if (Forget(player))
                        Debug.Log($"[GasVoiceManager] 플레이어 {player.PlayerId} {(health.IsDead ? "사망" : "탈출")} — 변조 풀림");

                    continue;
                }

                bool inGas = FindLeakingPipe(health.transform.position, out PipeLeakStation pipe);
                exposures.TryGetValue(player, out GasExposure state);
                GasExposureEvent result = GasExposureRules.Step(ref state, inGas, now, dt, settings);
                exposures[player] = state;

                if (result == GasExposureEvent.Exposed)
                {
                    Publish(player, state);
                    Debug.Log($"[GasVoiceManager] 플레이어 {player.PlayerId} 피폭 — {state.Stage}단계 · {state.StageSeconds:0}초 (배관 {(pipe != null ? pipe.name : "?")} · 피폭 {state.Hits}회)");
                }
                else if (result == GasExposureEvent.Recovered)
                {
                    Statuses.Remove(player);
                    Debug.Log($"[GasVoiceManager] 플레이어 {player.PlayerId} 목소리 복구");
                }
            }
        }

        /// <summary>
        /// (테스트 — GV17, 디버그 패널 F1) 호스트: 그 플레이어에게 피폭 1회 (배관까지 가지 않고 단계 · 화면 확인). 같은 규칙(Expose)을 쓴다.
        /// </summary>
        public bool ExposeForTest(PlayerRef player, out string message)
        {
            if (!HasStateAuthority)
            {
                message = "(테스트) 가스 피폭은 호스트만";
                return false;
            }

            exposures.TryGetValue(player, out GasExposure state);
            GasExposureRules.Expose(ref state, Now, Settings);
            exposures[player] = state;
            Publish(player, state);

            message = $"(테스트) 나에게 가스 피폭 — {state.Stage}단계 · {state.StageSeconds:0}초 (피폭 {state.Hits}회)";
            Debug.Log($"[GasVoiceManager] 플레이어 {player.PlayerId} 피폭 (테스트 F1) — {state.Stage}단계 · {state.StageSeconds:0}초 (피폭 {state.Hits}회)");
            return true;
        }

        private void Publish(PlayerRef player, GasExposure state)
        {
            GasVoiceStatus status = new GasVoiceStatus
            {
                Stage = state.Stage,
                EndTime = state.EndTime,
                StageSeconds = state.StageSeconds,
                Hits = state.Hits,
            };

            if (!Statuses.ContainsKey(player) && Statuses.Count >= MaxPlayers)
            {
                Debug.LogError($"[GasVoiceManager] 사전 칸({MaxPlayers})이 가득 차 플레이어 {player.PlayerId} 의 피폭을 나누지 못했습니다 (명세 6장 위험 4)");
                return;
            }

            Statuses.Set(player, status);
        }

        /// <summary>기록 지우기 — 변조 중이었으면 true (로그용)</summary>
        private bool Forget(PlayerRef player)
        {
            bool wasActive = Statuses.Remove(player);
            exposures.Remove(player);
            return wasActive;
        }

        /// <summary>그 위치가 아직 새는 배관 자리 둘레(GV2)면 true + 그 배관</summary>
        private bool FindLeakingPipe(Vector3 position, out PipeLeakStation found)
        {
            foreach (PipeLeakStation pipe in pipes)
            {
                if (pipe != null && pipe.IsNearLeak(position, gasRadius, gasHeightRange))
                {
                    found = pipe;
                    return true;
                }
            }

            found = null;
            return false;
        }

        /// <summary>GV15 · GV14: 플레이어 · 배관 목록 다시 찾기, 나간 사람 기록 지우기</summary>
        private void Refresh()
        {
            players.Clear();
            players.AddRange(FindObjectsByType<PlayerHealth>(FindObjectsSortMode.None));
            pipes.Clear();
            pipes.AddRange(FindObjectsByType<PipeLeakStation>(FindObjectsSortMode.None));

            stale.Clear();

            foreach (KeyValuePair<PlayerRef, GasExposure> pair in exposures)
            {
                if (!IsInRoom(pair.Key))
                    stale.Add(pair.Key);
            }

            foreach (PlayerRef player in stale)
            {
                if (Forget(player))
                    Debug.Log($"[GasVoiceManager] 플레이어 {player.PlayerId} 나감 — 기록 지움");
            }
        }

        private bool IsInRoom(PlayerRef player)
        {
            foreach (PlayerRef active in Runner.ActivePlayers)
            {
                if (active == player)
                    return true;
            }

            return false;
        }
    }
}
