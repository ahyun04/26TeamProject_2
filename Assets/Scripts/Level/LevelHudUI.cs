using System.Collections;
using LockdownProtocol.Lobby;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 대기실(StandBy) 좌측 상단 레벨 표시. 레벨 숫자, 경험치 게이지, 방금 획득한 경험치(+150 EXP), 레벨업 문구를 보여주고
/// 클릭하면 레벨별 보상 목록 팝업(LevelRewardPopupUI)을 연다.
/// </summary>
public class LevelHudUI : MonoBehaviour
{
    [SerializeField] private TMP_Text levelText;        // 동그라미 안의 레벨
    [SerializeField] private TMP_Text expText;          // "90 / 100" (최대 레벨이면 MAX)
    [SerializeField] private Image expFill;             // 경험치 게이지 (Image Type: Filled, Horizontal, Left)
    [SerializeField] private Button openButton;         // 레벨 표시 영역 전체 (클릭하면 보상 팝업)
    [SerializeField] private LevelRewardPopupUI popup;
    [SerializeField] private TMP_Text gainText;         // "+150 EXP" (평소엔 꺼 둠)
    [SerializeField] private GameObject levelUpObject;  // "LEVEL UP!" 연출 오브젝트 (평소엔 꺼 둠)
    [SerializeField, Min(0.5f)] private float toastSeconds = 3f;
    [Tooltip("커서가 잠긴 1인칭 상태에서도 레벨 보상 팝업을 열 수 있는 키")]
    [SerializeField] private KeyCode openKey = KeyCode.L;

    private Coroutine gainRoutine;
    private Coroutine levelUpRoutine;

    private void OnEnable()
    {
        PlayerLevelService.changed += refresh;
        PlayerLevelService.leveledUp += showLevelUp;
        if (openButton != null) openButton.onClick.AddListener(openPopup);
        if (gainText != null) gainText.gameObject.SetActive(false);
        if (levelUpObject != null) levelUpObject.SetActive(false);
        refresh();

        // 게임이 끝나고 대기실로 돌아오면서 쌓인 결과를 보여준다
        int gain = PlayerLevelService.consumePendingGain();
        if (gain > 0) gainRoutine = StartCoroutine(showGain(gain));
        int levelUp = PlayerLevelService.consumePendingLevelUp();
        if (levelUp > 0) showLevelUp(levelUp);
    }

    private void OnDisable()
    {
        PlayerLevelService.changed -= refresh;
        PlayerLevelService.leveledUp -= showLevelUp;
        if (openButton != null) openButton.onClick.RemoveListener(openPopup);
        gainRoutine = null;
        levelUpRoutine = null;
    }

    private void Update()
    {
        if (!Input.GetKeyDown(openKey) || popup == null || LevelRewardPopupUI.IsOpen) return;
        if (GameAudio.blocksPlayerInput || (LobbyRoomUI.Instance != null && LobbyRoomUI.Instance.BlocksPlayerInput)) return; //설정창 등이 열려 있으면 무시
        EventSystem system = EventSystem.current;
        if (system != null && system.currentSelectedGameObject != null && system.currentSelectedGameObject.GetComponent<TMP_InputField>() != null) return; //글자 입력 중에는 무시
        popup.open();
    }

    private void openPopup()
    {
        if (popup != null) popup.open();
    }

    private void refresh()
    {
        if (levelText != null) levelText.text = PlayerLevelService.level.ToString();
        if (expFill != null) expFill.fillAmount = PlayerLevelService.progress;
        if (expText != null)
            expText.text = PlayerLevelService.isMax ? "MAX" : $"{PlayerLevelService.currentExp} / {PlayerLevelService.requiredExp}";
    }

    private void showLevelUp(int newLevel)
    {
        if (levelUpObject == null || !isActiveAndEnabled) return;
        if (levelUpRoutine != null) StopCoroutine(levelUpRoutine);
        levelUpRoutine = StartCoroutine(showLevelUpRoutine());
    }

    private IEnumerator showGain(int gain)
    {
        if (gainText == null) yield break;
        gainText.text = $"+{gain} EXP";
        gainText.gameObject.SetActive(true);
        yield return new WaitForSecondsRealtime(toastSeconds);
        gainText.gameObject.SetActive(false);
        gainRoutine = null;
    }

    private IEnumerator showLevelUpRoutine()
    {
        levelUpObject.SetActive(true);
        yield return new WaitForSecondsRealtime(toastSeconds);
        levelUpObject.SetActive(false);
        levelUpRoutine = null;
    }
}