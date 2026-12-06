using UnityEngine;
using UnityEngine.UI;

// UI 배경 위에 작은 별 Image를 무작위로 뿌리고 알파를 깜빡이게 한다.
// 빈 오브젝트(RectTransform을 화면 전체로 stretch)에 붙여서 사용한다.
// Hierarchy에서 배경 Image 아래, 로고/버튼 위쪽 순서에 두면 로고 뒤에 그려진다.
[RequireComponent(typeof(RectTransform))]
public class UIStarField : MonoBehaviour
{
    [Header("Stars")]
    [SerializeField] private int starCount = 60;
    [SerializeField] private Vector2 sizeRange = new Vector2(2f, 6f);
    [SerializeField] private Sprite starSprite;          // 비워 두면 흰색 사각형
    [SerializeField] private Color starColor = new Color(0.85f, 0.92f, 1f, 1f);

    [Header("Twinkle")]
    [SerializeField] private Vector2 speedRange = new Vector2(0.4f, 1.6f);
    [Range(0f, 1f)]
    [SerializeField] private float minAlpha = 0.05f;
    [Range(0f, 1f)]
    [SerializeField] private float maxAlpha = 0.9f;

    private Image[] _stars;
    private float[] _speed;
    private float[] _phase;

    private void Start()
    {
        var rt = (RectTransform)transform;
        Rect rect = rt.rect;

        _stars = new Image[starCount];
        _speed = new float[starCount];
        _phase = new float[starCount];

        for (int i = 0; i < starCount; i++)
        {
            var go = new GameObject("Star", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(transform, false);

            var starRt = (RectTransform)go.transform;
            float size = Random.Range(sizeRange.x, sizeRange.y);
            starRt.sizeDelta = new Vector2(size, size);
            starRt.anchorMin = starRt.anchorMax = new Vector2(0.5f, 0.5f);
            starRt.anchoredPosition = new Vector2(
                Random.Range(-rect.width * 0.5f, rect.width * 0.5f),
                Random.Range(-rect.height * 0.5f, rect.height * 0.5f));

            var img = go.GetComponent<Image>();
            img.sprite = starSprite;
            img.color = starColor;
            img.raycastTarget = false;

            _stars[i] = img;
            _speed[i] = Random.Range(speedRange.x, speedRange.y);
            _phase[i] = Random.Range(0f, Mathf.PI * 2f);
        }
    }

    private void Update()
    {
        if (_stars == null) return;

        float t = Time.unscaledTime;
        for (int i = 0; i < _stars.Length; i++)
        {
            float s = 0.5f + 0.5f * Mathf.Sin(t * _speed[i] + _phase[i]);
            Color c = starColor;
            c.a = Mathf.Lerp(minAlpha, maxAlpha, s);
            _stars[i].color = c;
        }
    }
}