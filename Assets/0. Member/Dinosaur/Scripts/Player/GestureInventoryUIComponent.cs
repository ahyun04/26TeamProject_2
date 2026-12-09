using LockdownProtocol.Lobby;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DefaultExecutionOrder(-115)]
public sealed class GestureInventoryUIComponent : MonoBehaviour
{
    private PlayerGestureWheelUIComponent playWheel;
    private GestureWheelGraphicComponent preview;
    private GameObject panel;
    private RectTransform rootRect;
    private TextMeshProUGUI dragLabel;
    private RectTransform window;
    private Image normalButton;
    private Image actionButton;
    private TMP_FontAsset font;
    private TMP_Text[] slotLabels;
    private Image[] itemFrames;
    private int[] owned = new int[0]; //보유 목록에 표시 중인 제스처
    private RectTransform collection; //보유 목록 칸
    private Sprite thumbsIcon;
    private int[] draft;
    private int selectedGesture;
    private int dragGesture;
    private bool waitingRoom;
    private int consumedFrame = -1;
    private int escapeFrame = -1;
    private CursorLockMode previousLock;
    private bool previousCursor;

    internal bool blocksPlayerInput => panel != null && (panel.activeSelf || consumedFrame == Time.frameCount);
    internal bool escapeConsumed => escapeFrame == Time.frameCount;

    internal void initialize(Transform parent, Image shade, Image windowStyle, Button applyStyle, Button cancelStyle,
        TMP_FontAsset textFont, PlayerGestureWheelUIComponent wheel)
    {
        if (parent == null || windowStyle == null || wheel == null) return;
        playWheel = wheel;
        normalButton = cancelStyle != null ? cancelStyle.image : windowStyle;
        actionButton = applyStyle != null ? applyStyle.image : windowStyle;
        font = textFont;

        rootRect = rect(parent, "GestureInventory");
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = rootRect.offsetMax = Vector2.zero;
        panel = rootRect.gameObject;
        panel.SetActive(false);
        Image blocker = panel.AddComponent<Image>();
        blocker.color = shade != null ? shade.color : new Color(0.02f, 0.03f, 0.04f, 0.68f);

        window = rect(rootRect, "Window");
        window.sizeDelta = new Vector2(1136, 710);
        copyImage(window.gameObject.AddComponent<Image>(), windowStyle);
        label(window, "Title", "인벤토리", 34, new Rect(48, 32, 360, 46), TextAlignmentOptions.MidlineLeft);
        label(window, "Subtitle", "보유 제스처를 오른쪽 휠에 등록하세요.", 19,
            new Rect(48, 83, 590, 30), TextAlignmentOptions.MidlineLeft).color = new Color32(173, 188, 202, 255);

        section("Collection", new Rect(48, 139, 416, 466));
        section("Wheel", new Rect(482, 139, 606, 466));
        label(window, "CollectionTitle", "제스처  /  보유 목록", 22,
            new Rect(68, 154, 370, 36), TextAlignmentOptions.MidlineLeft);
        label(window, "WheelTitle", "장착 슬롯  ·  Z", 22,
            new Rect(504, 154, 552, 36), TextAlignmentOptions.MidlineLeft);

        thumbsIcon = wheel.thumbsIcon;
        buildCollectionGrid();

        RectTransform ring = rect(window, "SlotWheel");
        position(ring, new Rect(611, 192, 348, 348));
        preview = ring.gameObject.AddComponent<GestureWheelGraphicComponent>();
        preview.setSlotCount(wheel.slotCount);
        preview.raycastTarget = true;
        preview.color = new Color32(27, 42, 53, 240);
        hook(preview.gameObject, EventTriggerType.PointerClick, data => onWheel((PointerEventData)data, false));
        hook(preview.gameObject, EventTriggerType.Drop, data => onWheel((PointerEventData)data, true));

        slotLabels = new TMP_Text[wheel.slotCount];
        for (int i = 0; i < slotLabels.Length; i++)
        {
            Vector2 offset = preview.slotOffset(i, 125f);
            slotLabels[i] = label(ring, "Slot " + (i + 1), "", 15,
                new Rect(123 + offset.x, 149 - offset.y, 102, 50), TextAlignmentOptions.Center);
        }

        label(ring, "Center", "Z\n제스처", 19, new Rect(122, 139, 104, 70), TextAlignmentOptions.Center);
        label(window, "Hint", "드래그 또는 클릭으로 등록   ·   우클릭으로 해제", 16,
            new Rect(502, 550, 565, 28), TextAlignmentOptions.Center).color = new Color32(173, 188, 202, 255);
        label(window, "Keys", "I / Esc  닫기", 18, new Rect(48, 628, 280, 44),
            TextAlignmentOptions.MidlineLeft);
        button(window, "Cancel", "취소", new Rect(774, 624, 146, 49), normalButton).onClick.AddListener(() => close());
        button(window, "Save", "저장", new Rect(932, 624, 156, 49), actionButton).onClick.AddListener(save);
        dragLabel = label(window, "DragPreview", "", 20,
            new Rect(0, 0, 156, 46), TextAlignmentOptions.Center);
        dragLabel.rectTransform.anchorMin = dragLabel.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        dragLabel.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        dragLabel.gameObject.SetActive(false);
    }

    private const int CollectionColumns = 4;
    private const int CollectionMinCells = 16;
    private static readonly Color32 OccupiedCellColor = new Color32(30, 52, 74, 255);
    private static readonly Color32 SelectedCellColor = new Color32(41, 91, 131, 255);

    private void buildCollectionGrid() //레벨 보상으로 받은 제스처가 바로 보이도록 열 때마다 다시 만든다
    {
        owned = GestureLoadout.ownedGestures;
        itemFrames = new Image[owned.Length];
        int order = -1; //드래그 미리보기보다 뒤에 그리도록 원래 순서를 유지
        if (collection != null)
        {
            order = collection.GetSiblingIndex();
            collection.gameObject.SetActive(false);
            Destroy(collection.gameObject);
        }
        collection = rect(window, "GestureGrid");
        if (order >= 0) collection.SetSiblingIndex(order);
        position(collection, new Rect(68, 204, 376, 376));

        // Keep empty cells visible so the collection reads as a slot grid.
        int cellCount = Mathf.Max(CollectionMinCells, Mathf.CeilToInt(owned.Length / (float)CollectionColumns) * CollectionColumns);
        float cellSize = Mathf.Min(86f, 368f / (cellCount / CollectionColumns) - 6f);
        float step = cellSize + 8f;
        for (int i = 0; i < cellCount; i++)
        {
            int gesture = i < owned.Length ? owned[i] : 0;
            RectTransform cell = rect(collection, gesture != 0 ? "Gesture " + gesture : "Empty " + i);
            position(cell, new Rect(i % CollectionColumns * step, i / CollectionColumns * step, cellSize, cellSize));
            Image background = cell.gameObject.AddComponent<Image>();
            background.color = gesture != 0 ? OccupiedCellColor : new Color32(16, 27, 40, 242);
            background.raycastTarget = gesture != 0;

            Outline border = cell.gameObject.AddComponent<Outline>();
            border.useGraphicAlpha = false;
            border.effectColor = gesture != 0 ? new Color32(91, 129, 166, 235) : new Color32(71, 95, 117, 220);
            border.effectDistance = new Vector2(1f, 1f);
            if (gesture == 0) continue;

            itemFrames[i] = background;
            Button item = cell.gameObject.AddComponent<Button>();
            item.targetGraphic = background;

            bool hasIcon = gesture == PlayerAnimation.ThumbsUpGesture && thumbsIcon != null;
            if (hasIcon)
            {
                RectTransform icon = rect(cell, "Icon");
                position(icon, new Rect(cellSize * 0.29f, cellSize * 0.14f, cellSize * 0.42f, cellSize * 0.42f));
                Image graphic = icon.gameObject.AddComponent<Image>();
                graphic.sprite = thumbsIcon;
                graphic.preserveAspect = true;
                graphic.raycastTarget = false;
            }
            label(cell, "Text", GestureLoadout.name(gesture), 16,
                new Rect(2, hasIcon ? cellSize * 0.62f : 0, cellSize - 4, hasIcon ? cellSize * 0.30f : cellSize),
                TextAlignmentOptions.Center);

            item.onClick.AddListener(() => select(gesture));
            hook(item.gameObject, EventTriggerType.BeginDrag, data => beginDrag(gesture, (PointerEventData)data));
            hook(item.gameObject, EventTriggerType.Drag, data => moveDrag((PointerEventData)data));
            hook(item.gameObject, EventTriggerType.EndDrag, _ => endDrag());
        }
    }

    private void Update()
    {
        if (panel == null || !waitingRoom) return;
        if (panel.activeSelf)
        {
            if (GameAudio.blocksMenuInput || SessionDisconnectUIComponent.IsOpen || !roomAllowsInventory())
                close(false);
            else if (Input.GetKeyDown(KeyCode.I) || Input.GetKeyDown(KeyCode.Escape))
            {
                if (Input.GetKeyDown(KeyCode.Escape)) escapeFrame = Time.frameCount;
                close();
            }
            return;
        }

        if (Input.GetKeyDown(KeyCode.I) && !GameAudio.blocksPlayerInput && !SessionDisconnectUIComponent.IsOpen &&
            roomAllowsInventory() && !(EventSystem.current != null &&
            EventSystem.current.currentSelectedGameObject != null &&
            (EventSystem.current.currentSelectedGameObject.TryGetComponent<TMP_InputField>(out _) ||
             EventSystem.current.currentSelectedGameObject.TryGetComponent<InputField>(out _)))) open();
    }

    private static bool roomAllowsInventory()
    {
        LobbyRoomUI room = LobbyRoomUI.Instance;
        return room == null || (!room.hasAuxiliaryModal && !room.IsRoomMenuOpen);
    }

    internal void changeScene(string sceneName)
    {
        close(false);
        waitingRoom = sceneName == "StandBy";
    }

    private void open()
    {
        draft = GestureLoadout.load(playWheel.slotCount);
        buildCollectionGrid();
        previousCursor = Cursor.visible;
        previousLock = Cursor.lockState;
        panel.SetActive(true);
        panel.transform.SetAsLastSibling();
        float fit = Mathf.Min(rootRect.rect.width / 1200f, rootRect.rect.height / 780f);
        window.localScale = Vector3.one * Mathf.Clamp(fit, 0.1f, 1f);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        refresh();
    }

    private void save()
    {
        if (draft == null) return;
        GestureLoadout.save(draft);
        close();
    }

    private void close(bool restoreCursor = true)
    {
        if (panel == null || !panel.activeSelf) return;
        endDrag();
        select(0);
        draft = null;
        panel.SetActive(false);
        consumedFrame = Time.frameCount;
        if (restoreCursor)
        {
            Cursor.lockState = previousLock;
            Cursor.visible = previousCursor;
        }
    }

    private void select(int id)
    {
        selectedGesture = id;
        for (int i = 0; i < itemFrames.Length; i++)
        {
            bool selected = owned[i] == id;
            itemFrames[i].color = selected ? SelectedCellColor : OccupiedCellColor;
        }
        preview.setSelectedSlot(id == 0 ? -1 : System.Array.IndexOf(draft, id));
    }

    private void beginDrag(int id, PointerEventData pointer)
    {
        if (pointer.button != PointerEventData.InputButton.Left) return;
        dragGesture = id;
        select(id);
        dragLabel.text = GestureLoadout.name(id);
        dragLabel.gameObject.SetActive(true);
        moveDrag(pointer);
    }

    private void moveDrag(PointerEventData pointer)
    {
        if (dragGesture != 0 && RectTransformUtility.ScreenPointToLocalPointInRectangle(window, pointer.position,
            pointer.pressEventCamera, out Vector2 point)) dragLabel.rectTransform.anchoredPosition = point + new Vector2(0, 30);
    }

    private void endDrag()
    {
        dragGesture = 0;
        if (dragLabel != null) dragLabel.gameObject.SetActive(false);
    }

    private void onWheel(PointerEventData pointer, bool isDrop)
    {
        if (draft == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(
            preview.rectTransform, pointer.position, pointer.pressEventCamera, out Vector2 point)) return;

        int slot = preview.getSlot(point);
        if (slot < 0) return;
        if (!isDrop && pointer.button == PointerEventData.InputButton.Right) draft[slot] = 0;
        else if (pointer.button == PointerEventData.InputButton.Left)
            GestureLoadout.equip(draft, isDrop ? dragGesture : selectedGesture, slot);

        refresh();
        preview.setSelectedSlot(slot);
    }

    private void refresh()
    {
        for (int i = 0; i < draft.Length; i++)
        {
            bool assigned = draft[i] != 0;
            slotLabels[i].text = (i + 1) + "\n" + (assigned ? GestureLoadout.name(draft[i]) : "빈 슬롯");
            slotLabels[i].color = assigned ? Color.white : new Color32(141, 159, 175, 255);
        }
        preview.setEquipment(draft);
        preview.setSelectedSlot(-1);
    }

    private void section(string name, Rect bounds)
    {
        RectTransform box = rect(window, name);
        position(box, bounds);
        Image image = box.gameObject.AddComponent<Image>();
        image.color = new Color32(12, 22, 31, 202);
        image.raycastTarget = false;
        Outline outline = box.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color32(85, 114, 138, 220);
        outline.effectDistance = new Vector2(1, 1);
    }

    private Button button(Transform parent, string name, string title, Rect bounds, Image style)
    {
        RectTransform part = rect(parent, name);
        position(part, bounds);
        Image background = part.gameObject.AddComponent<Image>();
        copyImage(background, style);
        Button result = part.gameObject.AddComponent<Button>();
        result.targetGraphic = background;
        label(part, "Text", title, 21, new Rect(0, 0, bounds.width, bounds.height), TextAlignmentOptions.Center);
        return result;
    }

    private TextMeshProUGUI label(Transform parent, string name, string value, int size, Rect bounds,
        TextAlignmentOptions alignment)
    {
        RectTransform part = rect(parent, name);
        position(part, bounds);
        TextMeshProUGUI text = part.gameObject.AddComponent<TextMeshProUGUI>();
        text.font = font;
        text.fontSize = size;
        text.text = value;
        text.alignment = alignment;
        text.raycastTarget = false;
        return text;
    }

    private static RectTransform rect(Transform parent, string name)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.layer = parent.gameObject.layer;
        obj.transform.SetParent(parent, false);
        return (RectTransform)obj.transform;
    }

    private static void position(RectTransform part, Rect bounds)
    {
        part.anchorMin = part.anchorMax = part.pivot = new Vector2(0f, 1f);
        part.anchoredPosition = new Vector2(bounds.x, -bounds.y);
        part.sizeDelta = bounds.size;
    }

    private static void copyImage(Image target, Image source)
    {
        target.sprite = source.sprite;
        target.type = source.type;
        target.pixelsPerUnitMultiplier = source.pixelsPerUnitMultiplier;
        target.color = source.color;
    }

    private static void hook(GameObject target, EventTriggerType type, UnityEngine.Events.UnityAction<BaseEventData> callback)
    {
        if (!target.TryGetComponent(out EventTrigger trigger)) trigger = target.AddComponent<EventTrigger>();
        var entry = new EventTrigger.Entry { eventID = type };
        entry.callback.AddListener(callback);
        trigger.triggers.Add(entry);
    }
}