using System.Collections.Generic;
using Fusion;
using UnityEngine;

namespace TrustNoOne.Missions
{
    /// <summary>미션 오브젝트가 완료된 뒤 어떻게 되는가 (stage1 명세 S3).</summary>
    public enum CompletionPolicy
    {
        /// <summary>모두에게 잠긴다 (단체 미션용. 예: 발전기 「수리 완료」). 미션 초기화 알림이 오면 풀린다.</summary>
        Lock = 0,

        /// <summary>바로 원래 상태로 돌아간다 (개인 미션용). 같은 미니게임을 받은 다른 사람도 직접 해야 하고, 누가 끝냈는지 드러나지 않는다. 7a 부터 쓰는 장치 없음 — 옛 개인 미니게임 6종이 단체가 됨 (7a 명세 TC15).</summary>
        ResetForNext = 1,
    }

    /// <summary>
    /// [역할] 씬의 모든 미션 오브젝트(미니게임)가 상속하는 공통 베이스. "규칙"만 책임지고 입력 방식은 모른다.
    ///  - 권한: 생존·행동 가능 / 범위 / 잠김 / 다른 사람이 사용 중 / 이 행동을 필요로 하는 내 미션 (전부 호스트 판정)
    ///  - 취소: 사용 중 매 틱 생존·범위 재검사 (기획서 공통 취소 조건)
    ///  - 완료: 완료 이벤트 발행 + 완료 후 동작(Lock / ResetForNext)
    ///  - 초기화: 제한 시간 실패(MissionManager.OnMissionReset)와 ResetForNext 가 같은 경로(ResetStation)를 쓴다
    ///  - 배정: 미션 배정이 끝난 순간 OnMissionsAssignedHost (호스트) — 아이템 장치가 이번 판에 뽑혔을 때만 아이템을 놓는다 (7a 명세 TC12)
    ///  - 눌림 보여 주기: 호스트가 받은 부품 눌림을 모든 PC 에 알려 같은 부품이 눌리는 모습이 보이게 한다 (7b — 누른 본인은 건너뜀)
    ///  - 완료음: 완료를 확정하면 완료시킨 사람의 PC 에서만 미션 완료음(팀원 GameAudio)을 튼다. 방화문은 끈다 (11c 명세 CS1 ~ CS5)
    ///  - 담당 자리 (13b 명세 CO22): 여러 사람이 한 장치에서 각자 자리를 잡는 장치(좌표 설정 — 초록 · 노랑 담당)용 TryClaimSeat · CanKeepSeat · ReleaseSeat.
    ///    조작자와 같은 자격 검사 · busy 를 쓰고 Operator 는 건드리지 않는다. 추가만 — 기존 장치는 쓰지 않으므로 그대로
    ///
    /// [근거] stage1 명세 S2(조작은 그대로, 규칙만 공통), S3(개인용은 완료 후 초기화), S4(공통 베이스 + 하위 클래스),
    ///  S6(제한 시간 판정은 Core, 오브젝트는 알림에 반응만). 옛 MissionMiniGameBase 에서 미니게임마다 흩어져 있던
    ///  권한 검사(CanPlayerInteract 호출)를 이 한 곳으로 모았다.
    ///
    /// [하위 클래스 규칙] Spawned / FixedUpdateNetwork / Render 를 직접 override 하지 말고 훅(OnStationSpawned,
    ///  OnHostTick, OnStationRender …)을 쓴다. 그래야 권한·취소 검사를 건너뛸 수 없다.
    ///
    /// [완료·초기화 연출] 상태는 [Networked] 로 복제되므로 늦게 들어온 플레이어도 맞는 모습을 본다 (design-spec D12).
    ///  호스트는 변경 콜백 대신 직접 연출 훅을 부르고, 콜백에서는 호스트를 건너뛰어 두 번 불리지 않게 한다.
    /// </summary>
    public abstract class MissionStation : NetworkBehaviour, ITargetable
    {
        [Header("연결 (비워두면 씬에서 자동 검색)")]
        [SerializeField] private MissionManager manager;
        [SerializeField] private MonoBehaviour gateSource;

        [Header("완료 시 발행할 사실")]
        [Tooltip("이 오브젝트를 완료하면 MissionEvent 로 알릴 행동 종류. 예) GeneratorRepaired")]
        [SerializeField] private MissionEventType completionEvent = MissionEventType.None;

        [Tooltip("MissionEvent.TargetId 로 실린다 (어느 오브젝트였는지 구분이 필요할 때).")]
        [SerializeField] private int objectId;

        [Header("공통 규칙")]
        [Tooltip("호스트가 거리 검증에 쓰는 최대 거리. 플레이어 감지 거리(PlayerTargetDetector)보다 약간 크게 잡는다.")]
        [Min(0.1f)]
        [SerializeField] private float interactRange = 3f;

        [Tooltip("거리 기준점. 비우면 이 오브젝트의 Transform.")]
        [SerializeField] private Transform rangeCenter;

        [Tooltip("Lock: 완료되면 모두에게 잠김(단체) / ResetForNext: 완료되면 원래대로(개인 — 7a 부터 쓰는 장치 없음)")]
        [SerializeField] private CompletionPolicy completionPolicy = CompletionPolicy.Lock;

        [Header("연출 (선택)")]
        [Tooltip("이 미션이 내 목표가 아니거나 잠겼으면 꺼지는 콜라이더들 (기획서: 해당 미션 없으면 표시하지 않음). 규칙이 아니라 연출이다.")]
        [SerializeField] private Collider[] interactionColliders;

        /// <summary>지금 이 오브젝트를 사용 중인 플레이어 (없으면 None). 한 번에 한 명 (design-spec D15).</summary>
        [Networked] public PlayerRef Operator { get; private set; }

        /// <summary>Lock 정책으로 잠긴 상태.</summary>
        [Networked, OnChangedRender(nameof(OnCompletedChanged))]
        public NetworkBool Completed { get; private set; }

        /// <summary>초기화할 때마다 1 씩 오른다. 값이 바뀌면 모든 피어가 초기화 연출을 한다.</summary>
        [Networked, OnChangedRender(nameof(OnResetVersionChanged))]
        private int ResetVersion { get; set; }

        private IMissionActorGate gate;
        private bool subscribedToReset;
        private bool? collidersEnabled;

        // 호스트: 미션 배정 완료(MissionManager.Initialized)를 마지막으로 본 값 — 꺼짐 → 켜짐 순간에 훅을 한 번 부른다 (7a 명세 TC12)
        private bool assignedSeen;

        // 이 장치에 연결된 누르는 부품들 — 처음 쓸 때 한 번 찾는다 (7b 눌림 보여 주기)
        private StationButton[] buttons;

        /// <summary>
        /// 이 스테이션이 지금 이 PC 의 플레이어에게 상호작용 대상인가 (= 잠기지 않았고 내 미션). 연출용 — 규칙은 호스트가 따로 강제한다.
        /// 매니저가 준비되기 전에는 true (콜라이더를 건드리지 않던 이전 동작과 같은 의미).
        /// 하위 클래스가 부품 콜라이더를 자기 조건과 합쳐서 켜고 끌 때 쓴다 (2c 명세 F8 — 필터 먼지: 내 미션 && 안 치움).
        /// </summary>
        protected bool LocalInteractionAllowed { get; private set; } = true;

        public NetworkObject TargetObject => Object;
        public MissionEventType CompletionEvent => completionEvent;
        public CompletionPolicy Policy => completionPolicy;

        /// <summary>내가 지금 이 오브젝트를 사용 중인가 (진행 표시를 나에게만 보여줄 때).</summary>
        public bool IsOperatedByLocalPlayer => Object != null && Object.IsValid && Operator == Runner.LocalPlayer;

        // ═════════════════════════════════════════════════════════════
        //  수명 주기
        // ═════════════════════════════════════════════════════════════

        public override void Spawned()
        {
            EnsureManager();

            if (HasStateAuthority)
            {
                gate = gateSource as IMissionActorGate;

                if (gate == null)
                    gate = FindFirstObjectByType<PlayerHealthActorGate>();

                if (gate == null)
                    Debug.LogError($"[MissionStation] {name}: IMissionActorGate 가 없습니다. 씬에 PlayerHealthActorGate 를 배치하세요.");
            }

            OnStationSpawned();

            // 늦게 들어와서 이미 잠긴 오브젝트를 만난 경우: 변경 콜백이 오지 않을 수 있으므로 직접 맞춘다.
            if (Completed)
                OnCompletedVisual();
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            if (subscribedToReset && manager != null)
                manager.OnMissionReset -= HandleMissionReset;

            subscribedToReset = false;

            if (hasState && !Operator.IsNone)
                gate?.SetBusy(Operator, false);

            OnStationDespawned(hasState);
        }

        /// <summary>
        /// MissionManager 를 찾고, 호스트라면 미션 초기화 알림을 구독한다.
        /// 스폰 순서에 따라 Spawned 시점에 매니저가 아직 없을 수 있어서 매 틱 다시 시도한다 (찾은 뒤에는 비용 없음).
        /// </summary>
        private void EnsureManager()
        {
            if (manager == null)
                manager = FindFirstObjectByType<MissionManager>();

            if (manager == null || subscribedToReset || !HasStateAuthority)
                return;

            manager.OnMissionReset += HandleMissionReset;
            subscribedToReset = true;
        }

        // ═════════════════════════════════════════════════════════════
        //  부품 입력 (StationButton 등이 호출)
        // ═════════════════════════════════════════════════════════════

        /// <summary>
        /// 부품이 눌렸다고 호스트에 알린다. 수행자는 RpcInfo.Source 로 정해진다 (사칭 방지).
        /// 누른 사람 화면의 시각(Object.RenderTime)을 함께 보낸다 — 타이밍 판정이 필요한 스테이션이 그 시각의 상태로 판정한다 (2d 명세 PR4 · PR5).
        /// </summary>
        public void PressPart(int partIndex)
        {
            if (Object == null || !Object.IsValid)
                return;

            RPC_PressPart(partIndex, Object.RenderTime);
        }

        /// <summary>SourceIsHostPlayer: 호스트 본인이 눌러도 Source 가 호스트 플레이어로 채워진다 (옛 ValveMission 에서 검증된 패턴).</summary>
        [Rpc(RpcSources.All, RpcTargets.StateAuthority, HostMode = RpcHostMode.SourceIsHostPlayer)]
        private void RPC_PressPart(int partIndex, float pressTime, RpcInfo info = default)
        {
            if (info.Source.IsNone)
                return;

            // 다른 사람에게도 눌림을 보여 준다 — 받아들였는지와 상관없이 (7b, 사용자 결정 A: 누른 사람 화면과 같게).
            // 잠긴 장치는 클라이언트에서 누를 수 없으니(StationButton) 보내지 않는다
            if (!Completed)
                RPC_ShowPress(partIndex, info.Source);

            OnPartPressedAt(info.Source, partIndex, pressTime);
        }

        /// <summary>
        /// 모든 피어: partIndex 부품의 눌림 애니메이션을 재생한다 (7b — 버튼 눌림 동기화). 판정과 무관한 순간 연출이라 늦게 들어온 사람에게 다시 보여 주지 않는다.
        /// 누른 본인은 StationButton.Interact 에서 이미 재생했으므로 건너뛴다 (두 번 눌리지 않게).
        /// </summary>
        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_ShowPress(int partIndex, PlayerRef presser)
        {
            if (presser == Runner.LocalPlayer)
                return;

            foreach (StationButton button in GetButtons())
            {
                if (button != null && button.PartIndex == partIndex)
                    button.PlayPressAnimation();
            }

            // 14b: 누른 사람 몸의 버튼 동작 (누른 본인은 StationButton.Interact 에서 이미 — IA2 · IA6)
            MissionPlayerAnimation.PlayPress(presser);
        }

        /// <summary>이 장치에 연결된 StationButton (꺼진 것 포함). 부품의 Awake 가 아직 안 돌았으면(장치 칸이 비어 있음) 가장 가까운 부모 장치로 판단한다.</summary>
        private StationButton[] GetButtons()
        {
            if (buttons != null)
                return buttons;

            List<StationButton> mine = new List<StationButton>();

            foreach (StationButton button in GetComponentsInChildren<StationButton>(true))
            {
                MissionStation owner = button.Station != null ? button.Station : button.GetComponentInParent<MissionStation>(true);

                if (owner == this)
                    mine.Add(button);
            }

            buttons = mine.ToArray();
            return buttons;
        }

        /// <summary>
        /// 끄는 부품(StationDragPart)을 놓는 곳(StationDropTarget)에 놓았다고 호스트에 알린다 (2b 명세 2-1).
        /// PressPart 와 같은 모양: 수행자는 RpcInfo.Source 로 정해지고, 실제 판정은 호스트의 OnPartsConnected 가 한다.
        /// </summary>
        public void ConnectParts(int fromPart, int toPart)
        {
            if (Object == null || !Object.IsValid)
                return;

            RPC_ConnectParts(fromPart, toPart);
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority, HostMode = RpcHostMode.SourceIsHostPlayer)]
        private void RPC_ConnectParts(int fromPart, int toPart, RpcInfo info = default)
        {
            if (!info.Source.IsNone)
                OnPartsConnected(info.Source, fromPart, toPart);
        }

        /// <summary>
        /// 클라이언트: 이 끄는 부품의 미리보기를 시작해도 되는가. 연출용이다 — 실제 허용 여부는 호스트가 OnPartsConnected 에서 다시 판정한다.
        /// </summary>
        public virtual bool CanDragPart(int partIndex)
        {
            return Object != null && Object.IsValid && !Completed;
        }

        // ═════════════════════════════════════════════════════════════
        //  호스트: 사용 세션
        // ═════════════════════════════════════════════════════════════

        /// <summary>
        /// 사용 시작 검사 + 확정 (호스트 전용). 하나라도 실패하면 조용히 거부한다.
        /// 기획서 "입력 가능 조건": 생존 / 상호작용 가능 / 범위 내 / 다른 행동 중 아님 / 탈출 상태 아님.
        /// 같은 사람이 다시 요청하면 세션을 새로 시작한다 (OnOperationStarted 가 다시 불림).
        /// </summary>
        protected bool TryBeginOperation(PlayerRef actor)
        {
            EnsureManager();

            if (!HasStateAuthority || actor.IsNone || gate == null || manager == null)
                return false;

            if (Completed)
                return false;

            bool alreadyMine = Operator == actor;

            if (!Operator.IsNone && !alreadyMine)
                return false;

            // 새 사용자는 "시작 가능"(다른 미션 중이 아님 포함), 재요청은 "계속 가능" 기준으로 본다.
            // (재요청자는 이미 busy 로 표시돼 있어 CanStart 를 쓰면 자기 자신 때문에 거부된다)
            bool stateOk = alreadyMine ? gate.CanContinue(Runner, actor) : gate.CanStart(Runner, actor);

            if (!stateOk || !IsInRange(actor))
                return false;

            // 이 행동을 진행시킬 활성 목표가 없으면 거부 — 클라이언트 연출(콜라이더 끄기)과 별개로 호스트가 실제 규칙을 강제한다.
            if (!manager.HasActiveObjective(actor, completionEvent))
                return false;

            if (!alreadyMine)
                gate.SetBusy(actor, true);

            Operator = actor;
            OnOperationStarted(actor);
            return true;
        }

        // [진단] 안테나 미션 원인 찾기용 — 원인 확정 뒤 지움. TryBeginOperation 과 같은 순서로 검사해 처음 걸린 이유를 돌려준다
        protected string DiagStartBlockReason(PlayerRef actor, bool continuing)
        {
            EnsureManager();

            if (!HasStateAuthority) return "호스트 아님";
            if (actor.IsNone) return "수행자 없음";
            if (gate == null) return "gate 없음";
            if (manager == null) return "manager 없음";
            if (Completed) return "이미 완료(잠김)";
            if (!Operator.IsNone && Operator != actor) return $"다른 사람이 사용 중({Operator})";

            bool stateOk = continuing ? gate.CanContinue(Runner, actor) : gate.CanStart(Runner, actor);

            if (!stateOk) return continuing ? "gate.CanContinue 거부(행동 불가)" : "gate.CanStart 거부(행동 불가 또는 다른 미션 사용 중으로 표시됨)";
            if (!IsInRange(actor)) return $"범위 밖({DiagDistance(actor)} > {interactRange:0.00}m)";
            if (!manager.HasActiveObjective(actor, completionEvent)) return $"활성 목표 없음(HasActiveObjective {completionEvent})";

            return "통과";
        }

        // [진단] 플레이어 기준점과 거리 기준점 사이 거리
        protected string DiagDistance(PlayerRef actor)
        {
            if (Runner == null || !Runner.TryGetPlayerObject(actor, out NetworkObject playerObject) || playerObject == null)
                return "플레이어 오브젝트 없음";

            Transform center = rangeCenter != null ? rangeCenter : transform;
            return $"{Vector3.Distance(playerObject.transform.position, center.position):0.00}m";
        }

        // [진단] 이 PC 의 콜라이더 연출 상태
        protected string DiagColliders()
        {
            if (interactionColliders == null || interactionColliders.Length == 0)
                return "목록 없음";

            var parts = new System.Text.StringBuilder();

            foreach (Collider c in interactionColliders)
                parts.Append(c == null ? "(빈칸) " : $"{c.name}:{(c.enabled && c.gameObject.activeInHierarchy ? "켬" : "끔")} ");

            return $"{parts}(허용 {LocalInteractionAllowed})";
        }

        /// <summary>사용을 취소한다 (범위 이탈·행동 불가·입력 취소). 하위 클래스가 진행 상태를 되돌릴 수 있게 훅을 부른다.</summary>
        protected void CancelOperation()
        {
            if (!HasStateAuthority || Operator.IsNone)
                return;

            PlayerRef actor = Operator;
            ReleaseOperator();
            OnOperationCanceled(actor);
        }

        // ═════════════════════════════════════════════════════════════
        //  호스트: 담당 자리 (13b — 조작자 한 명 틀 밖에서 여러 사람이 각자 자리를 잡는 장치)
        // ═════════════════════════════════════════════════════════════

        /// <summary>
        /// 담당 자리를 잡는다 (호스트 전용, 13b 명세 CO22). TryBeginOperation 과 같은 자격 검사(행동 가능 · 다른 행동 중 아님 · 범위 · 이번 판 내 미션 · 안 잠김)를
        /// 하고 busy 로 표시한다. 조작자(Operator)는 건드리지 않는다 — 한 장치에 여러 사람이 자리를 잡을 수 있다 (좌표 설정: 초록 · 노랑 담당).
        /// busy 라서 이미 자리를 잡은 사람은 다른 자리(다른 장치 포함)를 잡지 못한다 → "한 사람 한 색".
        /// </summary>
        protected bool TryClaimSeat(PlayerRef actor)
        {
            EnsureManager();

            if (!HasStateAuthority || actor.IsNone || gate == null || manager == null || Completed)
                return false;

            if (!gate.CanStart(Runner, actor) || !IsInRange(actor))
                return false;

            if (!manager.HasActiveObjective(actor, completionEvent))
                return false;

            gate.SetBusy(actor, true);
            return true;
        }

        /// <summary>담당 자리를 계속 가질 수 있나 (호스트 전용): 행동 가능 + 범위 안 — 조작자 매 틱 검사와 같은 기준 (CO21).</summary>
        protected bool CanKeepSeat(PlayerRef actor)
        {
            return HasStateAuthority && !actor.IsNone && gate != null && gate.CanContinue(Runner, actor) && IsInRange(actor);
        }

        /// <summary>담당 자리를 푼다 (호스트 전용): busy 해제. 자리 값(누가 담당인지)은 하위 클래스가 지운다.</summary>
        protected void ReleaseSeat(PlayerRef actor)
        {
            if (HasStateAuthority && !actor.IsNone)
                gate?.SetBusy(actor, false);
        }

        /// <summary>
        /// 완료 확정 (호스트 전용): 사실을 알리고 완료 후 동작을 적용한다.
        /// Lock → 모두에게 잠금 / ResetForNext → 바로 원래대로 (개인 미션, 명세 S3)
        /// </summary>
        protected void CompleteBy(PlayerRef actor)
        {
            if (!HasStateAuthority || Completed || actor.IsNone)
                return;

            EnsureManager();
            manager?.Publish(new MissionEvent(completionEvent, actor, objectId));

            if (!Operator.IsNone)
                ReleaseOperator();

            if (completionPolicy == CompletionPolicy.Lock)
            {
                Completed = true;
                OnCompletedVisual();
            }
            else
            {
                ResetStation();
            }

            // 11c: 장치 하나가 끝날 때마다 완료시킨 사람에게만 (CS1 · CS2). 진행만 알리는 PublishProgress 에서는 울리지 않는다 (CS6)
            if (PlaysCompletionSound)
                SendCompletionSound(actor);
        }

        /// <summary>
        /// 완료음을 낼 장치인가 (11c 명세 CS5). 기본 켬 — 방화문만 끈다 ("대형문 레버 제외").
        /// </summary>
        protected virtual bool PlaysCompletionSound => true;

        /// <summary>
        /// 호스트: 완료시킨 사람의 PC 에서만 완료음을 튼다 (11c 명세 CS1 · CS4 — 옛 미니게임과 같은 "수행자에게만").
        /// 호스트 본인이면 RPC 를 거치지 않고 바로 튼다 — [RpcTarget] 이 호스트 자신에게 오는지 환경마다 불확실해서
        /// 미션 관리자(MissionManager.SendPrivate)와 같은 길을 택했다.
        /// </summary>
        private void SendCompletionSound(PlayerRef actor)
        {
            if (actor == Runner.LocalPlayer)
                GameAudio.playMissionResult(true);
            else
                RPC_PlayCompletionSound(actor);
        }

        /// <summary>
        /// 호스트: actor 의 PC 에서 완료음을 튼다 (13b CO23 — CompleteBy 는 한 명에게만 보내므로, 함께 완료시킨 다른 담당자에게 따로 보낼 때).
        /// </summary>
        protected void PlayCompletionSoundFor(PlayerRef actor)
        {
            if (HasStateAuthority && !actor.IsNone && PlaysCompletionSound)
                SendCompletionSound(actor);
        }

        /// <summary>대상 한 명의 PC: 팀원 사운드 코드로 미션 완료음 재생 (효과음 음량 설정을 따르는 2D 소리).</summary>
        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_PlayCompletionSound([RpcTarget] PlayerRef target)
        {
            GameAudio.playMissionResult(true);
        }

        /// <summary>
        /// 진행만 알린다 (호스트 전용, 3b 명세 LS11). 완료 이벤트와 같은 종류를 보내지만 잠금 · 초기화는 하지 않는다.
        /// 한 장치가 미션을 여러 번 진행시킬 때 쓴다 (예: 생명 유지 장치 — 정상 산소통 1개 공급마다 1, 마지막은 CompleteBy).
        /// </summary>
        protected void PublishProgress(PlayerRef actor)
        {
            if (!HasStateAuthority || actor.IsNone)
                return;

            EnsureManager();
            manager?.Publish(new MissionEvent(completionEvent, actor, objectId));
        }

        /// <summary>
        /// 이 장치의 미션을 실패(처음부터)시켜 달라고 요청한다 (호스트 전용, 3b 명세 LS11 — 생명 유지 장치 폭발).
        /// 받아들여지면 제한 시간 초과와 같은 알림(OnMissionReset)으로 이 장치의 ResetStation 이 이미 불린 뒤다.
        /// </summary>
        /// <returns>미션이 처음부터로 돌아갔으면 true (그 미션이 이번 판에 없거나 이미 끝났으면 false)</returns>
        protected bool RequestMissionFailure()
        {
            if (!HasStateAuthority)
                return false;

            EnsureManager();
            return manager != null && manager.ResetMission(completionEvent) > 0;
        }

        /// <summary>
        /// 이 장치의 미션을 뺀 이번 판의 단체 미션이 모두 끝났나 (3d 명세 FD11 — 대형 방화문 해금).
        /// 호스트면 목표 목록(규칙), 다른 PC 면 공개 데이터(화면 표시). 매니저가 없으면 false.
        /// </summary>
        protected bool AreOtherTeamMissionsCompleted()
        {
            EnsureManager();

            if (manager == null || manager.Object == null || !manager.Object.IsValid)
                return false;

            if (HasStateAuthority)
                return manager.AreOtherTeamMissionsCompleted(completionEvent);

            return manager.Client != null && manager.Client.AreOtherTeamMissionsCompleted(completionEvent);
        }

        /// <summary>원래 상태로 되돌린다 (호스트 전용). 사용 중이면 먼저 취소하고, 잠금을 풀고, 하위 클래스 상태를 되돌린다.</summary>
        protected void ResetStation()
        {
            if (!HasStateAuthority)
                return;

            if (!Operator.IsNone)
                CancelOperation();

            Completed = false;
            OnResetHost();
            ResetVersion++;
            OnResetVisual();
        }

        private void ReleaseOperator()
        {
            gate?.SetBusy(Operator, false);
            Operator = PlayerRef.None;
        }

        /// <summary>제한 시간 초과 알림. 내 완료 이벤트를 쓰는 미션이 초기화됐으면 나도 원래대로 (명세 3-3).</summary>
        private void HandleMissionReset(MissionEventType eventType)
        {
            if (eventType == completionEvent)
                ResetStation();
        }

        public override void FixedUpdateNetwork()
        {
            if (!HasStateAuthority)
                return;

            EnsureManager();
            DetectMissionsAssigned();

            // 조작 여부와 상관없이 매 틱 (예: 압력 — 잘못 눌러 멈춘 피스톤 재개, 2d 명세 PR12)
            OnHostTickAlways();

            if (Operator.IsNone)
                return;

            PlayerRef actor = Operator;

            // 취소 조건: 범위 이탈 / 사망 / 탈출 / 게임 종료 / 접속 종료
            if (gate == null || !gate.CanContinue(Runner, actor) || !IsInRange(actor))
            {
                CancelOperation();
                return;
            }

            OnHostTick(actor);
        }

        /// <summary>호스트: 미션 배정이 끝난 순간(판을 다시 시작해 다시 배정되면 또) 훅을 한 번 부른다.</summary>
        private void DetectMissionsAssigned()
        {
            bool assigned = manager != null && manager.Object != null && manager.Object.IsValid && manager.Initialized;

            if (assigned == assignedSeen)
                return;

            assignedSeen = assigned;

            if (assigned)
                OnMissionsAssignedHost(manager.IsEventInPlan(completionEvent));
        }

        private bool IsInRange(PlayerRef actor)
        {
            if (!Runner.TryGetPlayerObject(actor, out NetworkObject playerObject) || playerObject == null)
                return false;

            Transform center = rangeCenter != null ? rangeCenter : transform;

            return (playerObject.transform.position - center.position).sqrMagnitude <= interactRange * interactRange;
        }

        // ═════════════════════════════════════════════════════════════
        //  클라이언트 연출
        // ═════════════════════════════════════════════════════════════

        public override void Render()
        {
            UpdateInteractionColliders();
            OnStationRender();
        }

        /// <summary>
        /// 내 미션이 아니거나 잠겼으면 콜라이더를 꺼서 감지 자체를 막는다 (기획서 UI 목업: 해당 미션 없으면 표시하지 않음).
        /// 연출일 뿐 규칙이 아니다 — 실제 허용 여부는 호스트의 HasActiveObjective 가 다시 검사한다. 상태가 바뀔 때만 만진다.
        /// </summary>
        private void UpdateInteractionColliders()
        {
            EnsureManager();

            if (manager == null || manager.Object == null || !manager.Object.IsValid || manager.Client == null || !manager.Initialized)
                return;

            LocalInteractionAllowed = !Completed && manager.Client.IsEventRelevant(completionEvent);

            if (interactionColliders == null || interactionColliders.Length == 0)
                return;

            bool shouldEnable = LocalInteractionAllowed;

            if (collidersEnabled == shouldEnable)
                return;

            collidersEnabled = shouldEnable;

            foreach (Collider interactionCollider in interactionColliders)
            {
                if (interactionCollider != null)
                    interactionCollider.enabled = shouldEnable;
            }
        }

        private void OnCompletedChanged()
        {
            if (!HasStateAuthority && Completed)
                OnCompletedVisual();
        }

        private void OnResetVersionChanged()
        {
            if (!HasStateAuthority)
                OnResetVisual();
        }

        // ═════════════════════════════════════════════════════════════
        //  하위 클래스 훅 (기본은 아무것도 하지 않음)
        // ═════════════════════════════════════════════════════════════

        /// <summary>모든 피어: 스폰 직후 (UI 초기 표시 등).</summary>
        protected virtual void OnStationSpawned() { }

        /// <summary>호스트: 사용이 시작됐을 때 (진행 상태 초기화).</summary>
        protected virtual void OnOperationStarted(PlayerRef actor) { }

        /// <summary>호스트: 사용 중 매 틱 (취소 검사를 통과한 뒤에만 불림).</summary>
        protected virtual void OnHostTick(PlayerRef actor) { }

        /// <summary>호스트: 매 틱, 조작 중이 아니어도 불린다 (OnHostTick 은 조작 중에만). 2d 명세 PR12.</summary>
        protected virtual void OnHostTickAlways() { }

        /// <summary>호스트: 사용이 취소됐을 때 (진행 상태 되돌리기).</summary>
        protected virtual void OnOperationCanceled(PlayerRef actor) { }

        /// <summary>호스트: 부품(버튼·레버)이 눌렸을 때. 권한 검사는 자동으로 하지 않는다 — 하위 클래스가 TryBeginOperation 또는 Operator == actor 로 판단.</summary>
        protected virtual void OnPartPressed(PlayerRef actor, int partIndex) { }

        /// <summary>
        /// 호스트: 부품이 눌렸을 때 + 누른 사람 화면의 시각. 기본은 시각을 무시하고 OnPartPressed 를 부른다 (기존 스테이션 동작 그대로).
        /// 타이밍 판정이 필요한 스테이션만 override 한다 — 시각은 신뢰하지 말고 인정 범위로 제한할 것 (PressureRules.ClampPressTime).
        /// </summary>
        protected virtual void OnPartPressedAt(PlayerRef actor, int partIndex, float pressTime) => OnPartPressed(actor, partIndex);

        /// <summary>호스트: 끄는 부품(fromPart)을 놓는 곳(toPart)에 놓았을 때. 권한 검사는 자동으로 하지 않는다 (OnPartPressed 와 같음).</summary>
        protected virtual void OnPartsConnected(PlayerRef actor, int fromPart, int toPart) { }

        /// <summary>
        /// 호스트: 미션 배정이 끝난 순간 한 번 (판을 다시 시작해 다시 배정되면 또). usedThisRound = 이번 판 목표 중에 이 장치의 완료 행동을 해야 하는 것이 있나.
        /// 아이템을 놓는 장치(생명 유지 · 장비 조립 · 방화문)가 "뽑힌 판에만" 놓을 때 쓴다 (7a 명세 TC11 · TC12). 기본은 아무것도 하지 않는다.
        /// </summary>
        protected virtual void OnMissionsAssignedHost(bool usedThisRound) { }

        /// <summary>호스트: 원래 상태로 되돌릴 때 자기 [Networked] 상태를 초기화한다.</summary>
        protected virtual void OnResetHost() { }

        /// <summary>모든 피어: 잠겼을 때 연출 (늦게 접속한 피어도 불림).</summary>
        protected virtual void OnCompletedVisual() { }

        /// <summary>모든 피어: 초기화됐을 때 연출.</summary>
        protected virtual void OnResetVisual() { }

        /// <summary>모든 피어: 매 프레임 표시 갱신 (게이지·회전 등).</summary>
        protected virtual void OnStationRender() { }

        /// <summary>모든 피어: 장치가 사라질 때 (13b — 담당 자리의 busy 를 풀 기회. 조작자의 busy 는 이 틀이 이미 풀었다). hasState 일 때만 [Networked] 를 읽을 수 있다.</summary>
        protected virtual void OnStationDespawned(bool hasState) { }
    }
}
