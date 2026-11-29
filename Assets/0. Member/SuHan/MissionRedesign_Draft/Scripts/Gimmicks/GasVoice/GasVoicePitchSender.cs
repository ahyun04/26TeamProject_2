using Fusion;
using Photon.Voice;
using Photon.Voice.Unity;
using UnityEngine;

namespace TrustNoOne.Gimmicks
{
    /// <summary>
    /// [역할] 피폭된 사람의 PC 에서 보내는 목소리를 헬륨 목소리로 바꾼다 — 플레이어 뿌리(팀원 Recorder 와 같은 오브젝트)에 붙는다.
    ///  1) 팀원 Recorder 가 녹음을 시작하면 같은 오브젝트에 보내는 메시지 PhotonVoiceCreated 를 받아, 압축 전 처리 줄에 내 처리기를 붙인다
    ///     (Photon 예제 MicAmplifier 와 같은 길 — AddPostProcessor, 음성 감지 뒤 · 압축 전)
    ///  2) 매 프레임 18a 관리자 사전(GasVoiceManager.TryGetStatus — 이 플레이어)을 읽어 변조 중이면 관리자 칸 배수(1.5), 아니면 1 을 처리기에 건넨다
    ///  3) 녹음이 없는 PC(남의 캐릭터 · 음성 연결 없는 혼자 씬)에서는 처리기가 없어 아무것도 하지 않는다
    /// [이유] 질문 2 A "보내는 쪽에서 바꿈" — 모두가 같은 소리를 듣고, 처리는 한 번. 접근법 A — 내 변형 Player_ZeroG 뿌리에 미리 붙여 녹음 시작 메시지를 놓치지 않는다.
    ///  팀원 파일(Recorder 설정 · 음성 채널 부품)은 고치지 않는다.
    /// [근거] 기획서 3장 "변조 효과는 실제 보이스 채팅에 적용", 5장 "회복 — 원래 목소리로 복구", 18b 명세 GV25 ~ GV28
    /// </summary>
    [DisallowMultipleComponent]
    public class GasVoicePitchSender : MonoBehaviour
    {
        private VoicePitchShifter shifter;   // 녹음 중일 때만 (처리기와 함께)
        private NetworkObject networkObject;
        private bool lastModulated;
        private string kind = "-";

        /// <summary>녹음 처리기가 붙어 있나 (테스트 줄 · 로그)</summary>
        public bool HasProcessor => shifter != null;

        /// <summary>지금 처리기의 배수 (없으면 1)</summary>
        public float CurrentRatio => shifter != null ? shifter.CurrentRatio : 1f;

        private void Awake()
        {
            networkObject = GetComponent<NetworkObject>();
        }

        // ═════════════════════════════════════════════════════════════
        //  팀원 Recorder 가 보내는 메시지 (SendMessage — 같은 오브젝트)
        // ═════════════════════════════════════════════════════════════

        /// <summary>녹음 시작 — 압축 전 처리 줄에 헬륨 처리기를 붙인다 (GV25)</summary>
        private void PhotonVoiceCreated(PhotonVoiceCreatedParams p)
        {
            int rate = p.AudioDesc != null ? p.AudioDesc.SamplingRate : 0;
            int channels = p.AudioDesc != null ? p.AudioDesc.Channels : 1;
            GasVoiceManager manager = GasVoiceManager.Instance;
            float glide = manager != null ? manager.PitchGlideSeconds : GasVoiceManager.DefaultGlideSeconds;
            VoicePitchShifter created = new VoicePitchShifter(rate, channels, GasVoiceManager.PitchWindowSeconds, glide);

            if (p.Voice is LocalVoiceAudioFloat floatVoice)
            {
                floatVoice.AddPostProcessor(new FloatProcessor(created));
                kind = "float";
            }
            else if (p.Voice is LocalVoiceAudioShort shortVoice)
            {
                shortVoice.AddPostProcessor(new ShortProcessor(created));
                kind = "short";
            }
            else
            {
                Debug.LogWarning($"[GasVoicePitchSender] 녹음 형식을 몰라 목소리 변조를 붙이지 못했습니다: {(p.Voice == null ? "null" : p.Voice.GetType().Name)}");
                return;
            }

            shifter = created;
            lastModulated = false;
            ApplyTarget(true);
            Debug.Log($"[GasVoicePitchSender] 녹음 처리기 붙음 — {kind} · {rate} Hz · {channels}채널 (플레이어 {PlayerId})");
        }

        /// <summary>녹음 끝 — Photon 이 처리 줄을 버린다 (GV26)</summary>
        private void PhotonVoiceRemoved()
        {
            if (shifter == null)
                return;

            shifter = null;
            Debug.Log($"[GasVoicePitchSender] 녹음 끝 — 처리기 떨어짐 (플레이어 {PlayerId})");
        }

        // ═════════════════════════════════════════════════════════════
        //  매 프레임: 18a 사전 → 목표 배수
        // ═════════════════════════════════════════════════════════════

        private void Update()
        {
            if (shifter != null)
                ApplyTarget(false);
        }

        private void OnDisable()
        {
            // 부품이 꺼지면 원래 목소리 (처리기는 남아 있어도 배수 1 · 섞는 양 0 → 그대로 통과)
            if (shifter != null)
                shifter.SetTarget(1f);
        }

        /// <summary>GV27: 변조 중이면 관리자 칸 배수, 아니면 1. 바뀔 때만 로그</summary>
        private void ApplyTarget(bool force)
        {
            GasVoiceManager manager = GasVoiceManager.Instance;
            bool modulated = false;
            int stage = 0;

            if (manager != null && networkObject != null && networkObject.IsValid
                && manager.TryGetStatus(networkObject.InputAuthority, out GasVoiceStatus status))
            {
                modulated = true;
                stage = status.Stage;
            }

            float ratio = manager != null ? manager.HeliumPitchRatio : 1f;
            shifter.SetTarget(VoicePitchShifter.TargetFor(modulated, ratio));

            if (!force && modulated == lastModulated)
                return;

            if (modulated != lastModulated)
            {
                Debug.Log(modulated
                    ? $"[GasVoicePitchSender] 목소리 변조 시작 — {VoicePitchShifter.TargetFor(true, ratio):0.00}배 · {stage}단계 (플레이어 {PlayerId})"
                    : $"[GasVoicePitchSender] 목소리 변조 끝 — 원래 목소리 (플레이어 {PlayerId})");
            }

            lastModulated = modulated;
        }

        private int PlayerId => networkObject != null && networkObject.IsValid ? networkObject.InputAuthority.PlayerId : -1;

        // ═════════════════════════════════════════════════════════════
        //  Photon 처리기 틀 (녹음 스레드에서 불림 — 처리만 순수 클래스에 넘김)
        // ═════════════════════════════════════════════════════════════

        private sealed class FloatProcessor : IProcessor<float>
        {
            private readonly VoicePitchShifter shifter;
            public FloatProcessor(VoicePitchShifter shifter) { this.shifter = shifter; }
            public float[] Process(float[] buf) { return shifter.Process(buf); }
            public void Dispose() { }
        }

        private sealed class ShortProcessor : IProcessor<short>
        {
            private readonly VoicePitchShifter shifter;
            public ShortProcessor(VoicePitchShifter shifter) { this.shifter = shifter; }
            public short[] Process(short[] buf) { return shifter.Process(buf); }
            public void Dispose() { }
        }
    }
}
