using TrustNoOne.Gimmicks;
using UnityEngine;

/// <summary>
/// [테스트 전용] 혼자 씬에서 "내 목소리 들어 보기" — F11 로 켜고 끈다. 헤드폰으로 들을 것 (스피커면 소리가 되먹임).
///  켜면 Unity 마이크 → 실제 보내는 처리와 같은 클래스(VoicePitchShifter) → 내 스피커. 18a 사전에서 내가 변조 중이면 관리자 칸 배수(1.5), 아니면 원래 목소리.
///  F1 (피폭 1회) · 배관 피폭과 같이 써서 피폭 → 헬륨 목소리 → 시간이 끝나 복구를 혼자 듣는다.
/// [이유] 질문 3 A — 혼자 씬에는 음성 연결(FusionVoiceClient)이 없어 팀원 Recorder 가 녹음하지 않는다. 실제 보이스 채팅 경로는 18c 2인에서 확인.
///  가스 피폭 관리자 오브젝트에 혼자 씬 메뉴(`SuHan/Install Gas Voice To Solo Test`)만 붙인다 — 4~12 설치(Ensure)에는 넣지 않는다.
/// [테스트 후 추가 ①-2] 관리자 조절 칸(창 · 맞추기 · 찾는 범위 · 전환 · 섞는 양)을 그대로 쓰고, Play 중에 바뀌면 처리를 새로 만든다 —
///  "툭툭 끊김"을 혼자 귀로 맞춰 보는 곳 (18b 명세 GV37)
/// [근거] 18b 명세 GV29 ~ GV32 · GV37
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class GasVoiceMonitor : MonoBehaviour
{
    [Tooltip("들어 보기 켜고 끄기 — 프로젝트 어디에서도 쓰지 않는 키 (grep, 18b)")]
    [SerializeField] private KeyCode toggleKey = KeyCode.F11;

    /// <summary>씬의 들어 보기 (없으면 null) — 디버그 패널 한 줄이 읽는다</summary>
    public static GasVoiceMonitor Instance { get; private set; }

    private AudioSource source;
    private volatile VoicePitchShifter shifter;   // 켜져 있을 때만 — 소리 스레드가 실제 채널 수로 만든다
    private int shifterChannels;
    private int outputRate;
    private VoicePitchSettings settings = VoicePitchSettings.Default;   // 소리 스레드가 처리를 만들 때 쓰는 값 (메인 스레드가 바꾼 뒤 처리를 비움)
    private volatile bool running;
    private string device;
    private bool lastModulated;
    private float lastRatio = 1f;

    /// <summary>켜져 있나</summary>
    public bool IsOn => running;

    /// <summary>표시용 — 지금 목표 배수</summary>
    public float TargetRatio => lastRatio;

    /// <summary>표시용 — 지금 처리의 조절 값</summary>
    public VoicePitchSettings Settings => settings;

    /// <summary>표시용 — 마이크 이름 (꺼져 있으면 null)</summary>
    public string Device => device;

    private void Awake()
    {
        Instance = this;
        source = GetComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;   // 내 귀에 바로 (거리 감쇠 없음)
        source.loop = true;
    }

    private void OnDestroy()
    {
        Stop("부품 없어짐");

        if (Instance == this)
            Instance = null;
    }

    private void Update()
    {
        if (Input.GetKeyDown(toggleKey))
        {
            if (running)
                Stop("F11");
            else
                StartMonitor();
        }

        if (!running)
            return;

        // 마이크가 소리를 조금 모은 뒤에 재생 (바로 틀면 빈 소리 · 끊김)
        if (!source.isPlaying && Microphone.GetPosition(device) > 0)
            source.Play();

        // GV30: 18a 사전 — 내가 변조 중이면 관리자 칸 배수
        GasVoiceManager manager = GasVoiceManager.Instance;
        bool modulated = manager != null && manager.Object != null && manager.Object.IsValid
                         && manager.TryGetStatus(manager.Runner.LocalPlayer, out _);
        float ratio = VoicePitchShifter.TargetFor(modulated, manager != null ? manager.HeliumPitchRatio : 1f);
        lastRatio = ratio;

        // GV37: 창 · 맞추기 · 찾는 범위 · 전환이 바뀌면 처리를 비움 → 소리 스레드가 새 값으로 다시 만든다
        VoicePitchSettings now = manager != null ? manager.PitchSettings : VoicePitchSettings.Default;

        if (VoicePitchSettings.NeedsRebuild(settings, now))
        {
            settings = now;
            shifter = null;
            Debug.Log($"[GasVoiceMonitor] 들어 보기 조절 바뀜 — {now.Describe()}");
        }

        settings = now;
        VoicePitchShifter current = shifter;

        if (current != null)
        {
            current.SetTarget(ratio);
            current.SetMix(now.Mix);
        }

        if (modulated != lastModulated)
        {
            lastModulated = modulated;
            Debug.Log($"[GasVoiceMonitor] 들어 보기 — {(modulated ? $"헬륨 {ratio:0.00}배" : "원래 목소리")}");
        }
    }

    private void StartMonitor()
    {
        if (Microphone.devices.Length == 0)
        {
            Debug.LogWarning("[GasVoiceMonitor] 마이크가 없어 들어 보기를 켜지 못했습니다");
            return;
        }

        device = Microphone.devices[0];
        outputRate = AudioSettings.outputSampleRate;

        // 1초 고리 녹음 — 소리 필터(OnAudioFilterRead)는 출력 주파수 · 출력 채널로 불린다 (처리기는 거기서 채널 수를 보고 만든다)
        source.clip = Microphone.Start(device, true, 1, outputRate);
        GasVoiceManager manager = GasVoiceManager.Instance;
        settings = manager != null ? manager.PitchSettings : VoicePitchSettings.Default;
        shifter = null;
        lastModulated = false;
        running = true;
        Debug.Log($"[GasVoiceMonitor] 들어 보기 켜짐 — 마이크 \"{device}\" · {outputRate} Hz · {settings.Describe()} (헤드폰으로)");
    }

    private void Stop(string why)
    {
        if (!running)
            return;

        running = false;
        source.Stop();
        Microphone.End(device);
        source.clip = null;
        device = null;
        Debug.Log($"[GasVoiceMonitor] 들어 보기 꺼짐 ({why})");
    }

    /// <summary>소리 스레드 — 재생되는 마이크 소리를 그 자리에서 바꾼다. 처리기는 처음 불릴 때(또는 채널 수가 바뀌면) 한 번 만든다</summary>
    private void OnAudioFilterRead(float[] data, int channels)
    {
        if (!running)
            return;

        VoicePitchShifter current = shifter;

        if (current == null || shifterChannels != channels)
        {
            current = new VoicePitchShifter(outputRate, channels, settings);
            current.SetTarget(lastRatio);
            shifterChannels = channels;
            shifter = current;
        }

        current.Process(data);
    }
}
