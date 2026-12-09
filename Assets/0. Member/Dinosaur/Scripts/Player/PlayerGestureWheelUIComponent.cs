using LockdownProtocol.Lobby;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(-110)]
public class PlayerGestureWheelUIComponent : MonoBehaviour
{
    [SerializeField] private GameObject panel; //제스처 선택 화면 전체
    [SerializeField] private GestureWheelGraphicComponent wheel; //구역별 강조와 원형 판정 영역
    [SerializeField] private TMP_Text selectionName; //현재 마우스가 가리키는 제스처 이름
    [SerializeField] private TMP_Text selectionHint; //확정 또는 닫기 안내
    [SerializeField] private Image gestureIcon; //현재 등록된 엄지척 아이콘

    private static PlayerGestureWheelUIComponent instance; //현재 로컬 선택창
    private static int consumedFrame = -1; //닫기와 확정에 사용한 입력의 게임 재사용 방지
    private static int escapeFrame = -1; //설정창이 같은 Esc 입력으로 열리지 않도록 전달
    private PlayerAnimation player; //현재 요청을 보낼 로컬 플레이어
    private bool isOpen; //선택 화면 표시 여부
    private int hoveredSlot = -1; //마우스가 가리키는 원형 구역
    private int[] equipped;
    private TMP_Text[] slotLabels;
    internal int slotCount => wheel.count;
    internal Sprite thumbsIcon => gestureIcon.sprite;
    internal static Sprite currentThumbsIcon => instance != null ? instance.thumbsIcon : null; //레벨 보상 창의 엄지척 아이콘

    private float nextOpenTime; //승인 상태가 복제되기 전 재열기 방지

    internal static bool blocksPlayerInput => (instance != null && instance.isOpen) || consumedFrame == Time.frameCount; //UI 클릭과 게임 입력 분리
    internal static bool escapeConsumedThisFrame => escapeFrame == Time.frameCount; //Esc 입력 우선 처리 여부

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void resetState() //도메인 재로드를 끈 에디터 재생에서도 이전 상태 제거
    {
        instance = null;
        consumedFrame = -1;
        escapeFrame = -1;
    }

    private void Awake() //프리팹에 연결된 선택창은 플레이 시작 때 숨김
    {
        if (instance != null && instance != this)
        {
            enabled = false;
            return;
        }
        instance = this;
        panel.SetActive(false);
    }

    internal void open(PlayerAnimation source) //살아 있는 본인이 다른 메뉴와 겹치지 않게 선택창 열기
    {
        if (isOpen || source == null || !source.canSelectGesture || Time.unscaledTime < nextOpenTime ||
            GameAudio.blocksMenuInput || SessionDisconnectUIComponent.IsOpen ||
            (LobbyRoomUI.Instance != null && (LobbyRoomUI.Instance.IsRoomMenuOpen || LobbyRoomUI.Instance.hasAuxiliaryModal))) return;
        player = source;
        isOpen = true;
        hoveredSlot = -1;
        wheel.setSelectedSlot(-1);
        selectionName.text = "제스처";
        selectionHint.text = "마우스로 선택";
        gestureIcon.enabled = false;
        equipped = GestureLoadout.load(slotCount);
        panel.SetActive(true);
        refreshSlotLabels();
        consumedFrame = Time.frameCount;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void Update() //선택 중의 마우스와 Z·Esc 입력만 처리
    {
        if (!isOpen) return;
        if (player == null || !player.canSelectGesture || GameAudio.blocksMenuInput || SessionDisconnectUIComponent.IsOpen)
        {
            close();
            return;
        }
        if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Z))
        {
            if (Input.GetKeyDown(KeyCode.Escape)) escapeFrame = Time.frameCount;
            close();
            return;
        }
        Camera camera = null; //오버레이 Canvas는 화면 좌표를 직접 사용
        Canvas canvas = wheel.canvas;
        if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay) camera = canvas.worldCamera;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(wheel.rectTransform, Input.mousePosition, camera, out Vector2 point);
        updateHover(point);
        if (Input.GetMouseButtonDown(0)) confirmSelection();
    }

    private void confirmSelection()
    {
        int gesture = gestureForSlot(hoveredSlot);
        if (!isOpen || gesture == 0 || player == null) return;
        PlayerAnimation target = player;
        nextOpenTime = Time.unscaledTime + 0.5f;
        close();
        target.requestGesture(gesture);
    }

    private int gestureForSlot(int slot) =>
        equipped != null && slot >= 0 && slot < equipped.Length ? equipped[slot] : 0;

    private void refreshSlotLabels()
    {
        Rect area = wheel.rectTransform.rect;
        if (slotLabels == null)
        {
            slotLabels = new TMP_Text[slotCount];
            foreach (TMP_Text existing in wheel.GetComponentsInChildren<TMP_Text>(true))
            {
                if (existing != selectionName && existing != selectionHint) existing.gameObject.SetActive(false);
            }
            for (int i = 0; i < slotCount; i++)
            {
                GameObject slot = new GameObject("Equipped Gesture " + (i + 1), typeof(RectTransform));
                slot.layer = wheel.gameObject.layer;
                slot.transform.SetParent(wheel.transform, false);
                TextMeshProUGUI label = slot.AddComponent<TextMeshProUGUI>();
                label.font = selectionName.font;
                label.fontSize = 18;
                label.alignment = TextAlignmentOptions.Center;
                label.raycastTarget = false;
                label.rectTransform.sizeDelta = new Vector2(115f, 40f);
                slotLabels[i] = label;
            }
        }
        wheel.setEquipment(equipped);
        float radius = Mathf.Min(area.width, area.height) * 0.36f;
        for (int i = 0; i < slotLabels.Length; i++)
        {
            slotLabels[i].rectTransform.anchoredPosition = area.center + wheel.slotOffset(i, radius);
            slotLabels[i].text = equipped[i] == 0 ? "" : GestureLoadout.name(equipped[i]);
        }
    }

    private void updateHover(Vector2 point) //등록된 구역만 실행 가능
    {
        int slot = wheel.getSlot(point);
        if (slot == hoveredSlot) return;
        hoveredSlot = slot;
        int gesture = gestureForSlot(slot);
        wheel.setSelectedSlot(gesture != 0 ? slot : -1);
        selectionName.text = slot < 0 ? "제스처" : GestureLoadout.name(gesture);
        selectionHint.text = gesture != 0 ? "좌클릭으로 실행" : "마우스로 선택";
        // The original thumbs-up icon lives on slot one; the equipped label follows the new slot.
        gestureIcon.enabled = false;
    }

    internal void close() //모션을 실행하지 않고 메뉴 닫기와 커서 복원
    {
        if (!isOpen) return;
        isOpen = false;
        player = null;
        panel.SetActive(false);
        consumedFrame = Time.frameCount;
        bool showCursor = GameAudio.blocksMenuInput || SessionDisconnectUIComponent.IsOpen ||
            PlayerCameraController.LocalListenerTransform == null ||
            (LobbyRoomUI.Instance != null && (LobbyRoomUI.Instance.IsRoomMenuOpen || LobbyRoomUI.Instance.hasAuxiliaryModal));
        Cursor.lockState = showCursor ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = showCursor;
    }

    private void OnDisable() //씬과 오브젝트 종료 때 UI 및 정적 입력 상태 정리
    {
        close();
        if (instance == this) instance = null;
    }
}
