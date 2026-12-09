using UnityEngine;
using UnityEngine.SceneManagement;

public class GameAudio : MonoBehaviour
{
    [SerializeField] private AudioSettingsComponent settings; //음량 저장 담당
    [SerializeField] private GameAudioComponent audioComponent; //공용 사운드 재생 담당
    [SerializeField] private GameSettingsUIComponent settingsUI; //설정창 담당
    [SerializeField] private LobbyControlGuideUIComponent controlGuide; //대기실 조작키 안내
    [SerializeField] private PlayerGestureWheelUIComponent gestureWheel; //기획서의 원형 제스처 선택 화면

    private GestureInventoryUIComponent gestureInventory;
    internal static bool gestureInventoryConsumedEscape => instance != null && instance.gestureInventory != null &&
        instance.gestureInventory.escapeConsumed;

    private static GameAudio instance; //클라이언트 하나의 사운드 진입점
    internal static bool blocksPlayerInput => blocksMenuInput || PlayerGestureWheelUIComponent.blocksPlayerInput ||
        (instance != null && instance.gestureInventory != null && instance.gestureInventory.blocksPlayerInput); //메뉴와 제스처 선택 중 게임 입력 차단
    internal static bool blocksMenuInput => GameResultFeedbackComponent.blocksPlayerInput ||
        (instance != null && instance.settingsUI.blocksPlayerInput) || TrustNoOne.Minimap.MinimapController.IsFullMapOpen; //설정창과 지도 및 종료 화면 입력 차단
    internal static bool isLobbySettingsOpen => instance != null && instance.settingsUI.isLobbyOpen; //통합 방 화면 열림 상태
    internal static bool hasPendingRuleSettings => instance != null && instance.settingsUI.hasPendingRules; //살인마 수 편집 중 시작 버튼 차단

    internal static void showGestureWheel(PlayerAnimation player) //플레이어의 제스처 선택 진입점
    {
        if (instance != null) instance.gestureWheel?.open(player);
    }

    internal static bool showLobbySettings() //기존 방 메뉴의 통합 설정창 호출
    {
        return instance != null && instance.settingsUI.showLobbySettings();
    }

    internal static void showLobbyModal(bool invite) //초대·나가기 화면으로 연결
    {
        if (instance != null) instance.settingsUI.showAuxiliaryModal(invite);
    }

    internal static bool showGameSettings(GameSettingsInteractionComponent station) //방장 단말기의 게임 설정 진입점
    {
        return instance != null && instance.settingsUI.showGameSettings(station);
    }

    internal static void setGameSettingsHint(bool visible) //설정 단말기의 접근 안내 표시
    {
        if (instance != null) instance.settingsUI.setGameSettingsHint(visible);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void resetInstance() //플레이 시작 시 정적 참조 초기화
    {
        instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void bootstrap() //어느 게임 씬에서 시작해도 공용 프리팹 한 번 생성
    {
        if (instance != null) return;
        GameAudio prefab = Resources.Load<GameAudio>("GameAudio");
        if (prefab == null)
        {
            Debug.LogError("[GameAudio] Resources/GameAudio 프리팹이 없습니다.");
            return;
        }
        Instantiate(prefab);
    }

    private void Awake() //구성 요소 초기화와 씬 전환 연결
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        DontDestroyOnLoad(gameObject);
        settings.initialize();
        audioComponent.initialize(settings);
        settingsUI.initialize(this);
        gestureInventory = settingsUI.createGestureInventory(gestureWheel);
        SceneManager.sceneLoaded += handleSceneLoaded;
    }

    private void handleSceneLoaded(Scene scene, LoadSceneMode mode) //씬별 재생과 설정창 상태 전달
    {
        if (scene.name != "Main" && scene.name != "Lobby" && scene.name != "StandBy" && !NetworkBootstrap.isGameplayScene(scene.name)) return;
        gestureInventory?.changeScene(scene.name);
        gestureWheel?.close();
        audioComponent.changeScene(scene.name);
        settingsUI.changeScene(scene.name);
        controlGuide?.changeScene(scene.name);
    }

    internal float getVolume(AudioVolumeChannel channel) //설정창의 음량 조회 진입점
    {
        return settings.getVolume(channel);
    }

    internal static float getMaximumVolume(AudioVolumeChannel channel) //설정창과 음성 재생기의 음량 상한 조회
    {
        return AudioSettingsComponent.getMaximumVolume(channel);
    }

    internal void setVolume(AudioVolumeChannel channel, float volume) //설정창의 음량 변경 진입점
    {
        settings.setVolume(channel, volume);
    }

    internal void saveSettings() //설정 저장 진입점
    {
        settings.save();
    }

    internal void beginSettingsEditing() //설정창의 임시 변경 시작 진입점
    {
        settings.beginEditing();
    }

    internal bool applySettings() //적용 버튼의 확정과 저장 진입점
    {
        return settings.applyChanges();
    }

    internal void cancelSettings() //미적용 변경 취소 진입점
    {
        settings.cancelChanges();
    }

    internal void restoreDefaultSettings() //임시 설정의 기본값 복원 진입점
    {
        settings.restoreDefaults();
    }

    internal static VoiceInputMode getVoiceInputMode() //로컬 마이크의 송신 방식 조회 진입점
    {
        return instance != null ? instance.settings.getVoiceInputMode() : VoiceInputMode.VoiceActivation;
    }

    internal void setVoiceInputMode(VoiceInputMode mode) //설정창의 송신 방식 변경 진입점
    {
        settings.setVoiceInputMode(mode);
    }

    internal static float getEffectsVolume() //플레이어 효과음에 적용할 음량
    {
        return instance != null ? instance.settings.getEffectiveVolume(AudioVolumeChannel.Effects) : 1f;
    }

    internal static float getVoiceVolume() //기존 음성 거리 판정에 곱할 수신 음량
    {
        return instance != null ? instance.settings.getEffectiveVolume(AudioVolumeChannel.Voice) : 1f;
    }

    internal static void playMissionResult(bool completed) //호스트가 확정한 본인의 미션 결과 재생
    {
        if (instance != null) instance.audioComponent.playMissionResult(completed);
    }

    internal static void playPlayerDeath(AudioClip clip, float volume) //부활과 씬 전환에도 본인 사망음 유지
    {
        if (instance != null) instance.audioComponent.playPlayerDeath(clip, volume);
    }

    private void OnApplicationPause(bool paused) //앱 일시 중단 시 설정 저장
    {
        if (paused && instance == this) settings.save();
    }

    private void OnDestroy() //씬 구독과 공용 참조 정리
    {
        if (instance != this) return;
        SceneManager.sceneLoaded -= handleSceneLoaded;
        settings.save();
        instance = null;
    }
}
