using UnityEngine;

// UI 배경 Image를 천천히 확대한 채 좌우/상하로 흔들어 준다.
// Image 오브젝트에 붙이고, 부모(Canvas) 크기를 기준으로 가장자리가 노출되지 않게 이동량을 제한한다.
[RequireComponent(typeof(RectTransform))]
public class UIBackgroundDrift : MonoBehaviour
{
    [Header("Zoom")]
    [SerializeField] private float zoom = 1.08f;

    [Header("Pan")]
    [SerializeField] private float periodX = 40f;   // 좌우 한 번 오가는 시간(초)
    [SerializeField] private float periodY = 55f;   // 상하 한 번 오가는 시간(초)
    [Range(0f, 1f)]
    [SerializeField] private float panAmount = 0.8f; // 가능한 이동 범위 중 사용할 비율

    private RectTransform _rt;
    private RectTransform _parent;
    private Vector2 _basePos;
    private float _t;

    private void Awake()
    {
        _rt = (RectTransform)transform;
        _parent = _rt.parent as RectTransform;
        _basePos = _rt.anchoredPosition;
    }

    private void Update()
    {
        if (_parent == null) return;

        _t += Time.unscaledDeltaTime;

        float mx = Mathf.Max(0f, (_rt.rect.width * zoom - _parent.rect.width) * 0.5f);
        float my = Mathf.Max(0f, (_rt.rect.height * zoom - _parent.rect.height) * 0.5f);

        float x = Mathf.Sin(_t * Mathf.PI * 2f / Mathf.Max(0.01f, periodX)) * mx * panAmount;
        float y = Mathf.Sin(_t * Mathf.PI * 2f / Mathf.Max(0.01f, periodY) + 1f) * my * panAmount;

        _rt.localScale = new Vector3(zoom, zoom, 1f);
        _rt.anchoredPosition = _basePos + new Vector2(x, y);
    }
}