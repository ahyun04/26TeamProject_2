using Fusion;
using LockdownProtocol.Lobby;
using UnityEngine;

public class PlayerAnimation : NetworkBehaviour
{
    [Header("참조")]
    [SerializeField] private Animator animator;
    [SerializeField] private PlayerMovement playerMovement;

    [Header("애니메이션 설정")]
    [SerializeField] private float speedDampTime = 0.1f;
    [SerializeField] private AnimationClip attackClip; //공격 속도 계산에 사용하는 클립
    [SerializeField] private AnimationClip thumbsUpClip;
    [SerializeField] private AnimationClip pointingClip;
    [SerializeField] private AnimationClip thinkingClip;
    [SerializeField] private AnimationClip laughClip;      //폭소하기
    [SerializeField] private AnimationClip agreeClip;      //동의하기
    [SerializeField] private AnimationClip followMeClip;   //따라와
    [SerializeField] private AnimationClip pointRightClip; //오른쪽 지목
    [SerializeField] private AnimationClip pointLeftClip;  //왼쪽 지목
    [SerializeField] private AnimationClip disagreeClip;   //절레절레
    [SerializeField] private AnimationClip helloClip;      //인사

    [Header("미션 상호작용 (14b)")]
    [SerializeField] private bool showMissionInFirstPerson = true; //버튼·밸브 동작을 본인 1인칭 팔에도 표시

    [Networked] private int approvedGestureId { get; set; }
    [Networked, OnChangedRender(nameof(playApprovedGesture))]
    private int gestureSequence { get; set; } //호스트가 승인한 제스처 횟수
    [Networked] private TickTimer gestureTimer { get; set; } //호스트가 승인하고 복제하는 제스처 종료 시각

    internal bool isGesturePlaying => Object != null && Object.IsValid && !gestureTimer.ExpiredOrNotRunning(Runner); //중복 요청과 실행 중 메뉴 열기 차단
    internal bool canSelectGesture => Object != null && Object.IsValid && HasInputAuthority && canPlayGesture() && !isGesturePlaying; //본인의 선택 가능 상태

    private int recentGestureId; // Only a host-approved local gesture can replace the shortcut.
    private float gestureRequestPendingUntil;
    private PlayerHealth health; //플레이어 생존 상태
    private PlayerItemController items; //기존 네트워크 아이템 장착 상태
    private PlayerLookVisualComponent lookVisual; //시선과 분리된 모델 방향의 이동 애니메이션
    private PlayerFirstPersonItemView firstPersonView; //본인에게 표시할 제스처 진입점
    private int holdLayerIndex = -1; //팔 전용 아이템 들기 레이어
    private float holdResumeTime; //공격과 제스처 진입 중 Hold 덮어쓰기 방지
    private static readonly int isHoldingHash = Animator.StringToHash("IsHolding"); //아이템을 들고 있는 상태
    private static readonly int holdStyleHash = Animator.StringToHash("HoldStyle"); //한손과 양손 들기 모션 선택
    private static readonly int isDeadHash = Animator.StringToHash("IsDead"); //사망 상태
    private static readonly int attackHash = Animator.StringToHash("Attack"); //공격 재생 요청
    private static readonly int attackSpeedHash = Animator.StringToHash("AttackSpeed"); //공격 재생 배속
    private int missionLayerIndex = -1; //미션 버튼·밸브 상체 레이어 (14b — 메뉴 SuHan/Add Mission Interaction Animations 로 추가)
    private float missionPressLength = 1.43f; //버튼 동작 길이 (컨트롤러 클립에서 다시 읽음)
    private float missionPressEndTime; //버튼 동작이 끝나는 시각
    private bool missionTurning; //밸브·안테나를 돌리는 중
    private float missionLayerWeight; //동작 중에만 1로 올리는 레이어 무게
    private bool missionArmsShown; //본인 1인칭 팔에 알린 동작 상태
    private bool missionArmsTurning; //본인 1인칭 팔에 알린 돌리기 여부 (버튼은 손끝, 돌리기는 양손 가운데를 조준점에)
    private const float missionFadeSeconds = 0.1f; //레이어를 켜고 끄는 시간
    private const string missionPressClipName = "ANM_Player_Interaction_button"; //버튼 동작 클립 이름
    private const float missionRestartSeconds = 0.05f; //다시 누를 때 처음으로 돌아가는 짧은 섞임
    private static readonly int missionPressStateHash = Animator.StringToHash("Mission Press"); //버튼 동작 상태 (누를 때마다 처음부터)
    private static readonly int missionTurningHash = Animator.StringToHash("MissionTurning"); //돌리는 동안 반복

    internal void playAttack(float duration) //승인된 공격 간격에 맞춰 모션 재생
    {
        if (animator == null || (health != null && health.IsDead)) return;
        if (HasInputAuthority) firstPersonView?.stopGesture();
        animator.SetFloat(attackSpeedHash, attackClip != null ? attackClip.length / Mathf.Max(0.01f, duration) : 1f);
        holdResumeTime = Mathf.Max(holdResumeTime, Time.time + Mathf.Max(0f, duration));
        if (holdLayerIndex >= 0) animator.SetLayerWeight(holdLayerIndex, 0f);
        animator.SetTrigger(attackHash);
    }

    internal void playMissionPress() //미션 버튼·레버를 누를 때마다 처음부터 동작 (14b — 재생 중에 다시 눌러도 다시 시작)
    {
        if (animator == null || missionLayerIndex < 0 || (health != null && !health.CanAct)) return;
        if (missionTurning) return;
        missionPressEndTime = Time.time + missionPressLength;
        animator.CrossFadeInFixedTime(missionPressStateHash, missionRestartSeconds, missionLayerIndex, 0f);
    }

    internal void setMissionTurning(bool turning) //밸브·안테나를 돌리는 동안 반복 재생 (14b)
    {
        if (animator == null || missionLayerIndex < 0) return;
        missionTurning = turning && (health == null || health.CanAct);
        animator.SetBool(missionTurningHash, missionTurning);
    }

    private static readonly int MoveXHash = Animator.StringToHash("MoveX");

    private static readonly int MoveYHash = Animator.StringToHash("MoveY");

    private static readonly int IsGroundedHash = Animator.StringToHash("IsGrounded");

    private static readonly int IsThumbsUp = Animator.StringToHash("IsThumbsUp");
    internal static readonly int PointingState = Animator.StringToHash("GesturePointing");
    internal static readonly int ThinkingState = Animator.StringToHash("GestureThinking");
    internal const int ThumbsUpGesture = 1, PointingGesture = 2, ThinkingGesture = 3, LaughGesture = 4, AgreeGesture = 5,
        FollowMeGesture = 6, PointRightGesture = 7, PointLeftGesture = 8, DisagreeGesture = 9, HelloGesture = 10;
    private static readonly int[] gestureStates = //제스처 ID 순서대로 Base Layer 상태 (엄지척은 트리거라 0)
    {
        0, 0, PointingState, ThinkingState, Animator.StringToHash("GestureLaugh"), Animator.StringToHash("GestureAgree"),
        Animator.StringToHash("GestureFollowMe"), Animator.StringToHash("GesturePointRight"),
        Animator.StringToHash("GesturePointLeft"), Animator.StringToHash("GestureDisagree"), Animator.StringToHash("GestureHello")
    };

    private AnimationClip gestureClip(int id) => id switch
    {
        ThumbsUpGesture => thumbsUpClip,
        PointingGesture => pointingClip,
        ThinkingGesture => thinkingClip,
        LaughGesture => laughClip,
        AgreeGesture => agreeClip,
        FollowMeGesture => followMeClip,
        PointRightGesture => pointRightClip,
        PointLeftGesture => pointLeftClip,
        DisagreeGesture => disagreeClip,
        HelloGesture => helloClip,
        _ => null
    };

    private void Awake()
    {
        if (animator == null)
            animator = GetComponentInChildren<Animator>(true);

        if (playerMovement == null)
            playerMovement = GetComponent<PlayerMovement>();

        health = GetComponent<PlayerHealth>();
        items = GetComponent<PlayerItemController>();
        lookVisual = GetComponent<PlayerLookVisualComponent>();
        firstPersonView = GetComponent<PlayerFirstPersonItemView>();
        if (animator != null) holdLayerIndex = animator.GetLayerIndex("Item Hold");
        if (animator != null) missionLayerIndex = animator.GetLayerIndex("Mission Interaction");
        readMissionPressLength();
    }

    private void readMissionPressLength() //버튼 동작 길이를 컨트롤러 클립에서 읽음 (14b — 없으면 기본값)
    {
        if (animator == null || animator.runtimeAnimatorController == null) return;
        foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
        {
            if (clip == null || clip.name != missionPressClipName) continue;
            missionPressLength = clip.length;
            return;
        }
    }

    private void updateMissionLayer() //동작 중에만 상체 레이어를 켜고 본인 팔에 알림 (14b — 평소 무게 0 이라 기존 모션 그대로)
    {
        if (missionLayerIndex < 0) return;
        bool canAct = health == null || health.CanAct;
        if (!canAct && missionTurning) setMissionTurning(false);
        bool active = canAct && (missionTurning || Time.time < missionPressEndTime);
        missionLayerWeight = Mathf.MoveTowards(missionLayerWeight, active ? 1f : 0f, Time.deltaTime / missionFadeSeconds);
        animator.SetLayerWeight(missionLayerIndex, missionLayerWeight);
        bool showArms = active && showMissionInFirstPerson && HasInputAuthority;
        if (showArms == missionArmsShown && missionTurning == missionArmsTurning) return;
        missionArmsShown = showArms;
        missionArmsTurning = missionTurning;
        firstPersonView?.setMissionAction(showArms, missionTurning);
    }

    private void Update()
    {
        if (Object == null || !Object.IsValid || !HasInputAuthority || !canPlayGesture() ||
            Cursor.lockState != CursorLockMode.Locked || SessionDisconnectUIComponent.IsOpen || GameAudio.blocksPlayerInput ||
            (LobbyRoomUI.Instance != null && (LobbyRoomUI.Instance.BlocksPlayerInput ||
                Input.GetKeyDown(KeyCode.Escape))))
            return;

        if (Input.GetKeyDown(KeyCode.Z) && canSelectGesture)
            GameAudio.showGestureWheel(this);
        else if (Input.GetKeyDown(KeyCode.X) && recentGestureId != 0)
            requestGesture(recentGestureId);
    }

    [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
    private void RPC_RequestGesture(int gestureId) //호스트에서 등록된 ID와 생존 상태 및 중복 요청 검증
    {
        if (!HasStateAuthority || !canPlayGesture() || isGesturePlaying) return;
        AnimationClip clip = gestureClip(gestureId);
        if (clip == null) return;
        approvedGestureId = gestureId;
        gestureTimer = TickTimer.CreateFromSeconds(Runner, Mathf.Max(0.1f, clip.length));
        gestureSequence++;
    }

    internal void requestGesture(int gestureId) //선택창이 확정한 제스처를 기존 플레이어 RPC로 전달
    {
        if (!canSelectGesture || Time.unscaledTime < gestureRequestPendingUntil || gestureClip(gestureId) == null) return;
        gestureRequestPendingUntil = Time.unscaledTime + 0.5f;
        RPC_RequestGesture(gestureId);
    }

    public override void FixedUpdateNetwork() //사망·스턴·시작·종료 때 남아 있는 실행 상태 정리
    {
        if (HasStateAuthority && !gestureTimer.ExpiredOrNotRunning(Runner) && !canPlayGesture()) gestureTimer = TickTimer.None;
    }

    private bool canPlayGesture() //사망·탈출·결과·씬 전환 중 제스처 차단
    {
        if (animator == null || health == null || !health.CanAct) return false;
        RoomManager room = RoomManager.Instance; //이 세션의 게임 시작 상태
        return room == null || room.Object == null || !room.Object.IsValid || room.Runner != Runner ||
            room.CurrentRoomState != RoomManager.RoomState.Starting;
    }

    private void playApprovedGesture() //승인된 제스처를 각 클라이언트에서 한 번 재생
    {
        if (!canPlayGesture() || gestureClip(approvedGestureId) == null) return;
        if (HasInputAuthority)
        {
            recentGestureId = approvedGestureId;
            gestureRequestPendingUntil = 0f;
        }
        holdResumeTime = Mathf.Max(holdResumeTime, Time.time + 0.25f);
        if (holdLayerIndex >= 0) animator.SetLayerWeight(holdLayerIndex, 0f);
        if (approvedGestureId == ThumbsUpGesture)
        {
            animator.SetTrigger(IsThumbsUp);
            if (HasInputAuthority) firstPersonView?.showGesture(IsThumbsUp, true);
            return;
        }
        int state = approvedGestureId > 0 && approvedGestureId < gestureStates.Length ? gestureStates[approvedGestureId] : 0;
        if (state == 0 || !animator.HasState(0, state)) return;
        animator.CrossFadeInFixedTime(state, 0.1f, 0, 0f);
        if (HasInputAuthority) firstPersonView?.showGesture(state, false);
    }

    private static bool isGestureState(int state) => state != 0 && (state == IsThumbsUp || System.Array.IndexOf(gestureStates, state) >= 0);

    private void updateHold() //장착 상태는 기존 동기화 값을 사용하고 팔 모션만 로컬 표시
    {
        if (holdLayerIndex < 0) return;
        bool isHolding = health != null && health.CanAct && items != null &&
                         items.CurrentItemObject != null && items.CurrentItemObject.IsValid; //미션 도구도 동일하게 들기 적용
        ItemBase heldItem = isHolding ? items.CurrentItemObject.GetComponentInChildren<ItemBase>(true) : null; //장착한 아이템의 모션 설정
        animator.SetFloat(holdStyleHash, heldItem != null && heldItem.Data != null && heldItem.Data.usesTwoHandedHold ? 1f : 0f);
        AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(0); //현재 기본 모션
        AnimatorStateInfo next = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : default; //전환 대상 모션
        bool actionPlaying = current.shortNameHash == attackHash || next.shortNameHash == attackHash ||
                             isGestureState(current.shortNameHash) || isGestureState(next.shortNameHash); //공격과 제스처 우선
        animator.SetBool(isHoldingHash, isHolding);
        animator.SetLayerWeight(holdLayerIndex, isHolding && !actionPlaying && Time.time >= holdResumeTime ? 1f : 0f);
    }

    public override void Render()
    {
        if (animator == null || playerMovement == null)
            return;

        animator.SetBool(isDeadHash, health != null && health.IsDead);
        updateHold();
        updateMissionLayer();
        if (health != null && health.IsDead)
            return;

        Vector2 localVelocity = lookVisual != null ? lookVisual.getBodyLocalVelocity() : playerMovement.LocalMoveVelocity;

        animator.SetFloat(MoveXHash, localVelocity.x, speedDampTime, Time.deltaTime);
        animator.SetFloat(MoveYHash, localVelocity.y, speedDampTime, Time.deltaTime);
        animator.SetBool(IsGroundedHash, playerMovement.IsGrounded);
    }
}
