using Fusion;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TrustNoOne.Missions
{
    /// <summary>
    /// [역할] 안테나 (단체 미션 TG009 "안테나 방향 맞추기" · AntennaAligned — 7a 전에는 개인 PS004). 옛 AntennaMission + AntennaLockButton 이식. 2a 명세 2-4.
    ///  1) F 를 누르고 있으면 안테나가 돈다 (RotationHoldStation)
    ///  2) 목표 회전량에 도달하면 "준비 완료" — 완료가 아니다. F 를 떼도 유지된다.
    ///  3) 고정 버튼(StationButton, partIndex 0)을 누르면 완료 → 잠김, 맞춘 각도 · 게이지 100% 그대로(Lock — 7a 명세 TC9)
    ///
    /// [옛 코드와 다른 점 — 명세 P6] 1)~3)을 같은 사람이 이어서 해야 한다.
    ///  옛 코드는 준비 상태가 남아 아무나 고정할 수 있었다. 개인 미션은 본인 행동으로만 진행해야 한다(stage1 S3). 7a 에서 단체가 됐지만 이 규칙은 그대로 (7a 명세 TC10).
    ///  준비 후 범위를 벗어나거나 행동 불가가 되면 베이스가 취소 → 처음부터 (명세 P5).
    /// [화면 UI] 옛 안테나 프리팹의 게이지·퍼센트 글자를 그대로 쓴다.
    /// </summary>
    public class AntennaStation : RotationHoldStation
    {
        /// <summary>고정 버튼 부품 번호 (변환기가 ButtonHitbox 의 StationButton 에 넣는다).</summary>
        public const int LockButtonPart = 0;

        [Header("안테나 화면 UI (기존 프리팹)")]
        [SerializeField] private Image gaugeFill;
        [SerializeField] private TMP_Text percentText;

        /// <summary>준비 완료 뒤에는 F 를 떼도 취소하지 않는다 (고정 버튼으로 가야 하므로).</summary>
        protected override bool CancelOnRelease => !HoldReached;

        /// <summary>
        /// base(= CompleteBy)를 부르지 않는다: 목표 회전량 도달은 "준비 완료"일 뿐이다.
        /// HoldStation 이 HoldReached = true 로 두고 Operator 를 유지하므로, 여기서는 할 일이 없다.
        /// </summary>
        protected override void OnHoldReached(PlayerRef actor)
        {
            // [진단]
            Debug.Log($"[AntennaStation][진단] 호스트: 준비 완료 (끝까지 돌림) — {actor} · 이제 같은 사람이 고정 버튼을 좌클릭해야 완료", this);
        }

        /// <summary>고정 버튼: 준비 완료 + 돌린 본인일 때만 완료. 그 밖(준비 전, 다른 사람)은 조용히 무시.</summary>
        protected override void OnPartPressed(PlayerRef actor, int partIndex)
        {
            base.OnPartPressed(actor, partIndex);

            // [진단]
            Debug.Log($"[AntennaStation][진단] 호스트: 고정 버튼 받음 — 누른 사람 {actor} · 부품 {partIndex} · 준비 완료 {HoldReached} · 조작자 {Operator} · 완료 {Completed} → {(partIndex != LockButtonPart || Completed ? "무시(부품 번호 · 이미 완료)" : !HoldReached ? "무시(아직 준비 전 — 먼저 F 로 끝까지 돌려야 함)" : Operator != actor ? "무시(돌린 사람과 다름)" : "완료 처리")}", this);

            if (partIndex != LockButtonPart || Completed)
                return;

            if (!HoldReached || Operator != actor)
                return;

            CompleteBy(actor);
        }

        protected override void OnStationSpawned()
        {
            base.OnStationSpawned();
            UpdateUI();

            // [진단]
            Debug.Log($"[AntennaStation][진단] 스폰 — 호스트 {HasStateAuthority} · 위치 {transform.position} · 콜라이더 {DiagColliders()}", this);
        }

        protected override void OnStationRender()
        {
            base.OnStationRender();
            UpdateUI();
            DiagLogStateChange();
        }

        // ═════════ [진단] 안테나 미션 원인 찾기용 — 원인 확정 뒤 이 아래 진단 부분을 모두 지움 ═════════

        private string diagLastState;

        protected override bool CanBeginHoldPart(PlayerRef actor, int part)
        {
            Debug.Log($"[AntennaStation][진단] 호스트: F 누름 요청 받음 — {actor} · 부품 {part} · 검사 결과: {DiagStartBlockReason(actor, false)} · 거리 {DiagDistance(actor)}", this);
            return base.CanBeginHoldPart(actor, part);
        }

        protected override void OnOperationStarted(PlayerRef actor)
        {
            base.OnOperationStarted(actor);
            Debug.Log($"[AntennaStation][진단] 호스트: 돌리기 시작 — {actor}", this);
        }

        protected override void OnOperationCanceled(PlayerRef actor)
        {
            base.OnOperationCanceled(actor);
            Debug.Log($"[AntennaStation][진단] 호스트: 취소됨 (처음부터) — {actor} · 계속 검사: {DiagStartBlockReason(actor, true)} · 거리 {DiagDistance(actor)}", this);
        }

        // 각 PC: 상태가 바뀔 때만 한 줄
        private void DiagLogStateChange()
        {
            if (Object == null || !Object.IsValid)
                return;

            string state = $"조작자 {Operator} · 준비 완료 {HoldReached} · 완료 {Completed} · 콜라이더 {DiagColliders()}";

            if (state == diagLastState)
                return;

            diagLastState = state;
            Debug.Log($"[AntennaStation][진단] 이 PC({Runner.LocalPlayer}) 상태 바뀜 — {state}", this);
        }

        // 각 PC: 가까이(4m) 있을 때 F 누름 · 뗌 · 좌클릭 순간에 내 조준 대상을 적는다
        private void Update()
        {
            if (Object == null || !Object.IsValid || Runner == null)
                return;

            bool fDown = Input.GetKeyDown(KeyCode.F);
            bool fUp = Input.GetKeyUp(KeyCode.F);
            bool click = Input.GetMouseButtonDown(0);

            if (!fDown && !fUp && !click)
                return;

            if (!Runner.TryGetPlayerObject(Runner.LocalPlayer, out NetworkObject me) || me == null)
                return;

            float distance = Vector3.Distance(me.transform.position, transform.position);

            if (distance > 4f)
                return;

            PlayerTargetDetector detector = me.GetComponent<PlayerTargetDetector>();
            ITargetable target = detector != null ? detector.CurrentTarget : null;
            string targetText = target == null ? "없음" : target is Component c ? $"{target.GetType().Name}({c.name})" : target.GetType().Name;

            LockdownProtocol.Networking.KillManager combat = me.GetComponent<LockdownProtocol.Networking.KillManager>();
            bool weaponClick = combat != null && combat.usesWeaponAttackInput();

            string key = fDown ? "F 누름" : fUp ? "F 뗌" : "좌클릭";
            Debug.Log($"[AntennaStation][진단] 이 PC({Runner.LocalPlayer}) {key} — 조준 대상 {targetText} · 거리 {distance:0.00}m · 진행 {HoldProgress01:0.00} · 무기 공격 좌클릭 {weaponClick} · 콜라이더 {DiagColliders()}", this);
        }

        private void UpdateUI()
        {
            if (Object == null || !Object.IsValid)
                return;

            float progress = HoldProgress01;

            if (gaugeFill != null)
                gaugeFill.fillAmount = progress;

            if (percentText != null)
                percentText.text = $"{Mathf.RoundToInt(progress * 100f)}%";
        }
    }
}
