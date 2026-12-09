using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 레벨별 보상 목록 팝업. 좌우(&lt; &gt;)로 레벨을 넘겨 보며 보상 아이콘/이름/경험치 진행도/수령 상태를 보여주고, [수령 가능] 을 누르면 보상을 받는다.
/// 이 스크립트는 항상 켜져 있는 오브젝트에 붙이고, 팝업 화면은 Panel 로 따로 연결한다(Panel 은 평소 꺼 둠).
/// </summary>
public class LevelRewardPopupUI : MonoBehaviour
{
    [SerializeField] private GameObject panel;            // 팝업 전체
    [SerializeField] private TMP_Text levelText;          // 큰 레벨 숫자
    [SerializeField] private Image rewardIcon;            // 보상 아이콘
    [SerializeField] private TMP_Text rewardNameText;     // 보상 이름
    [SerializeField] private Image progressFill;          // 경험치 진행도 (Image Type: Filled, Horizontal, Left)
    [SerializeField] private Button statusButton;         // 미수령 / 수령 가능 / 수령 완료
    [SerializeField] private TMP_Text statusLabel;
    [SerializeField] private Button prevButton;           // <
    [SerializeField] private Button nextButton;           // >
    [SerializeField] private Button closeButton;          // X

    [Header("Texts")]
    [SerializeField] private string lockedLabel = "미수령";
    [SerializeField] private string claimableLabel = "수령 가능";
    [SerializeField] private string claimedLabel = "수령 완료";
    [SerializeField] private string noRewardText = "보상 없음";

    /// <summary>팝업이 열려 있는 동안 true. 설정창이 ESC 를 가로채지 않도록 확인하는 용도.</summary>
    public static bool IsOpen { get; private set; }

    private int viewLevel = 1;

    private void Awake()
    {
        if (panel != null) panel.SetActive(false);
    }

    private void OnEnable()
    {
        if (statusButton != null) statusButton.onClick.AddListener(claim);
        if (prevButton != null) prevButton.onClick.AddListener(prev);
        if (nextButton != null) nextButton.onClick.AddListener(next);
        if (closeButton != null) closeButton.onClick.AddListener(close);
        PlayerLevelService.changed += refresh;
    }

    private void OnDisable()
    {
        if (statusButton != null) statusButton.onClick.RemoveListener(claim);
        if (prevButton != null) prevButton.onClick.RemoveListener(prev);
        if (nextButton != null) nextButton.onClick.RemoveListener(next);
        if (closeButton != null) closeButton.onClick.RemoveListener(close);
        PlayerLevelService.changed -= refresh;
        IsOpen = false;
    }

    private void Update()
    {
        if (IsOpen && Input.GetKeyDown(KeyCode.Escape)) close();
    }

    public void open()
    {
        if (panel == null) return;
        viewLevel = PlayerLevelService.level; // 현재 레벨 페이지부터 보여준다
        panel.SetActive(true);
        IsOpen = true;
        refresh();
    }

    private void close()
    {
        IsOpen = false;
        if (panel != null) panel.SetActive(false);
    }

    private void prev()
    {
        viewLevel = Mathf.Max(1, viewLevel - 1);
        refresh();
    }

    private void next()
    {
        viewLevel = Mathf.Min(LevelTable.MaxLevel, viewLevel + 1);
        refresh();
    }

    private void claim()
    {
        PlayerLevelService.tryClaim(viewLevel);
    }

    private void refresh()
    {
        if (!IsOpen) return;
        if (levelText != null) levelText.text = viewLevel.ToString();
        if (prevButton != null) prevButton.interactable = viewLevel > 1;
        if (nextButton != null) nextButton.interactable = viewLevel < LevelTable.MaxLevel;

        // 이미 지난 레벨은 칸을 가득 채우고, 바로 다음 레벨은 현재 경험치 진행도, 그 뒤 레벨은 빈 칸으로 보여준다
        if (progressFill != null)
        {
            int level = PlayerLevelService.level;
            progressFill.fillAmount = viewLevel <= level ? 1f : viewLevel == level + 1 ? PlayerLevelService.progress : 0f;
            if (progressFill.type != Image.Type.Filled) // Sliced 게이지는 배경과 같은 틀로 그리도록 폭으로 채운다
            {
                progressFill.rectTransform.anchorMax = new Vector2(progressFill.fillAmount, 1f);
                progressFill.enabled = progressFill.fillAmount > 0f;
            }
        }

        LevelRewardState state = PlayerLevelService.rewardState(viewLevel);
        bool hasReward = LevelTable.tryGetReward(viewLevel, out LevelTable.LevelReward reward);

        if (rewardNameText != null) rewardNameText.text = hasReward ? reward.name : noRewardText;
        if (rewardIcon != null)
        {
            Sprite icon = hasReward ? findIcon(reward) : null;
            rewardIcon.sprite = icon;
            rewardIcon.gameObject.SetActive(icon != null);
        }

        if (statusButton != null) statusButton.gameObject.SetActive(hasReward);
        if (!hasReward) return;
        if (statusButton != null) statusButton.interactable = state == LevelRewardState.Claimable;
        if (statusLabel != null)
            statusLabel.text = state == LevelRewardState.Claimed ? claimedLabel
                : state == LevelRewardState.Claimable ? claimableLabel : lockedLabel;
    }

    private static Sprite findIcon(LevelTable.LevelReward reward) //꾸미기 카탈로그의 미리보기 이미지(없으면 스티커 원본)
    {
        if (reward.gestureId != 0) // 제스처 보상은 엄지척만 아이콘이 있다
            return reward.gestureId == PlayerAnimation.ThumbsUpGesture ? PlayerGestureWheelUIComponent.currentThumbsIcon : null;
        PlayerAppearanceSettingsComponent settings = PlayerAppearanceSettingsComponent.instance;
        PlayerCosmeticsCatalog catalog = settings != null ? settings.catalog : null;
        PlayerCosmeticsCatalog.Entry entry = catalog != null ? catalog.find(reward.slot, reward.itemId) : null;
        if (entry == null) return null;
        return entry.thumbnail != null ? entry.thumbnail : entry.sticker;
    }
}