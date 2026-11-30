using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TrustNoOne.Gimmicks
{
    /// <summary>
    /// [역할] 가스 피폭 화면 (관리자 오브젝트에 붙음 — 모든 PC, 자기 것만): 변조 중이면 왼쪽 아래 팀원 상태 상자 바로 위에
    ///  상자(제목 "가스 피폭 · 목소리 변조" · "2단계 · 0:58 남음" · 남은 시간 막대), 피폭될 때마다(단계 상승 포함) 가장자리 연두 안개 0.6초.
    ///  처음 필요할 때 Overlay 캔버스를 코드로 만든다 (프리팹 · 에셋 없음 — 17b ZeroGEventView 와 같은 방식).
    /// [이유] 팀원 HUD 프리팹(PlayerHUD)은 고치지 않는다 — 같은 기준 화면(1920 × 1080 · 맞춤 0.5)으로 내 캔버스에 그려 상태 상자(28, 28 · 300 × 116) 위에 맞춘다.
    ///  본인 화면만 — 다른 사람은 목소리로만 알아야 한다 (기획서 4장 "피폭 사실을 설명하더라도 … 의심받을 수 있다").
    ///  안개 색은 팀원 피격 빨간 테두리(DamageVignette)와 다르게 — 피해와 헷갈리지 않게.
    /// [근거] 기획서 5장 "짧은 가스 피폭 이펙트 및 상태이상 표시", 18a 명세 GV9 · GV10 · GV16 · GV19 (시안 Verification~/Plan18/mock18a_status.png — 사용자 결정 A)
    /// </summary>
    [RequireComponent(typeof(GasVoiceManager))]
    public class GasVoiceView : MonoBehaviour
    {
        // 글꼴: 무중력 게이지와 같은 NotoSansKR Medium (TextMesh Pro Resources)
        private const string FontResourcePath = "Fonts & Materials/NotoSansKR/NotoSansKR-Medium SDF";

        // 안개 그림 크기 (코드로 만든 가장자리 그라데이션 — 늘려 그려도 부드럽게)
        private const int VignetteTextureSize = 128;

        [Tooltip("글꼴 — 비어 있으면 TextMesh Pro Resources 의 NotoSansKR-Medium SDF")]
        [SerializeField] private TMP_FontAsset font;

        [Tooltip("무중력 게이지(4990) · 팀원 GameFlowUI(5000) 아래 (Claude 제안)")]
        [SerializeField] private int sortingOrder = 4980;

        [Header("상자 (질문 4 A — 시안 mock18a_status.png, 기준 1920 × 1080)")]
        [Tooltip("화면 왼쪽 아래에서 상자 왼쪽 아래까지 — 팀원 상태 상자(28, 28 · 높이 116) 위 12")]
        [SerializeField] private Vector2 boxPosition = new Vector2(28f, 156f);
        [SerializeField] private Vector2 boxSize = new Vector2(300f, 84f);
        [SerializeField] private Color boxColor = new Color(18f / 255f, 30f / 255f, 16f / 255f, 0.92f);
        [SerializeField] private Color gasColor = new Color(150f / 255f, 230f / 255f, 90f / 255f);
        [SerializeField] private string title = "가스 피폭 · 목소리 변조";
        [Tooltip("{0} = 단계, {1} = 남은 시간 (0:58)")]
        [SerializeField] private string statusFormat = "{0}단계 · {1} 남음";
        [SerializeField] private Color trackColor = new Color(60f / 255f, 70f / 255f, 60f / 255f);

        [Header("피폭 순간 안개 (GV10 — Claude 제안)")]
        [SerializeField] private Color vignetteColor = new Color(90f / 255f, 170f / 255f, 60f / 255f);
        [Tooltip("가장 진할 때 불투명도")]
        [SerializeField] private float vignettePeak = 0.55f;
        [Tooltip("올라가는 시간(초)")]
        [SerializeField] private float vignetteRise = 0.1f;
        [Tooltip("사라지는 시간(초) — 올라가는 시간과 합쳐 0.6초")]
        [SerializeField] private float vignetteFade = 0.5f;

        private GasVoiceManager manager;
        private Canvas canvas;
        private RectTransform box;
        private TextMeshProUGUI statusLabel;
        private RectTransform barFill;
        private float barWidth;
        private RawImage vignette;
        private Texture2D vignetteTexture;
        private float vignetteClock = -1f;
        private int shownHits;
        private bool shownActive;
        private string shownStatus;

        private void Awake()
        {
            manager = GetComponent<GasVoiceManager>();
        }

        private void OnDestroy()
        {
            if (canvas != null)
                Destroy(canvas.gameObject);

            if (vignetteTexture != null)
                Destroy(vignetteTexture);
        }

        private void LateUpdate()
        {
            bool active = false;
            GasVoiceStatus status = default;

            if (manager != null && manager.Object != null && manager.Object.IsValid)
                active = manager.TryGetStatus(manager.Runner.LocalPlayer, out status);

            // 피폭 횟수가 바뀌면 안개 (단계 상승 포함). 변조가 끝났으면 0 으로 — 다음 판 · 다시 1회째도 "바뀜"으로 잡히게
            if (active && status.Hits != shownHits)
            {
                shownHits = status.Hits;
                vignetteClock = 0f;
                Debug.Log($"[GasVoiceView] 내 피폭 표시 — {status.Stage}단계 · {status.StageSeconds:0}초 (피폭 {status.Hits}회)");
            }
            else if (!active)
            {
                shownHits = 0;
            }

            if (shownActive && !active)
                Debug.Log("[GasVoiceView] 내 피폭 표시 끝 (목소리 복구)");

            shownActive = active;
            bool fogging = vignetteClock >= 0f;

            if (!active && !fogging)
            {
                if (canvas != null && canvas.enabled)
                    canvas.enabled = false;

                return;
            }

            EnsureCanvas();
            canvas.enabled = true;
            box.gameObject.SetActive(active);

            if (active)
            {
                float now = manager.Now;
                string text = string.Format(statusFormat, status.Stage, ZeroGSchedule.FormatClock(GasExposureRules.Remaining(status.Stage, status.EndTime, now)));

                if (shownStatus != text)
                {
                    shownStatus = text;
                    statusLabel.text = text;
                }

                float fraction = GasExposureRules.Fraction(status.Stage, status.EndTime, status.StageSeconds, now);
                barFill.sizeDelta = new Vector2(barWidth * fraction, barFill.sizeDelta.y);
            }

            UpdateVignette();
        }

        /// <summary>GV10: 0.1초에 진해지고 0.5초 동안 사라짐 (시간은 화면 시계 — 멈춤 메뉴와 무관하게)</summary>
        private void UpdateVignette()
        {
            if (vignetteClock < 0f)
            {
                vignette.enabled = false;
                return;
            }

            vignetteClock += Time.unscaledDeltaTime;
            float rise = Mathf.Max(0.0001f, vignetteRise);
            float fade = Mathf.Max(0.0001f, vignetteFade);
            float alpha = vignetteClock < rise
                ? vignetteClock / rise
                : 1f - Mathf.Clamp01((vignetteClock - rise) / fade);

            if (vignetteClock >= rise + fade)
            {
                vignetteClock = -1f;
                vignette.enabled = false;
                return;
            }

            Color color = vignetteColor;
            color.a = vignettePeak * alpha;
            vignette.color = color;
            vignette.enabled = true;
        }

        // ═════════════════════════════════════════════════════════════
        //  만들기 (처음 한 번)
        // ═════════════════════════════════════════════════════════════

        private void EnsureCanvas()
        {
            if (canvas != null)
                return;

            if (font == null)
                font = Resources.Load<TMP_FontAsset>(FontResourcePath);

            if (font == null)
                Debug.LogWarning($"[GasVoiceView] 글꼴을 찾지 못해 TMP 기본 글꼴로 그립니다 (한글이 깨질 수 있음): Resources/{FontResourcePath}");

            GameObject canvasObject = new GameObject("GasVoiceView (화면)");
            canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;

            // 팀원 HUD 와 같은 기준 화면 — 해상도가 달라도 상태 상자와 같은 비율 (1장)
            CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // 안개 — 화면 전체, 상자보다 먼저(아래) 그림
            RectTransform fog = CreateRect(canvasObject.transform, "연두 안개", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            vignette = fog.gameObject.AddComponent<RawImage>();
            vignetteTexture = BuildVignetteTexture(VignetteTextureSize);
            vignette.texture = vignetteTexture;
            vignette.raycastTarget = false;
            vignette.enabled = false;

            // 상자 — 왼쪽 아래 기준
            box = CreateRect(canvasObject.transform, "상자", Vector2.zero, Vector2.zero, Vector2.zero, boxPosition, boxSize);
            Image background = box.gameObject.AddComponent<Image>();
            background.color = boxColor;
            background.raycastTarget = false;
            Outline outline = box.gameObject.AddComponent<Outline>();
            outline.effectColor = gasColor;
            outline.effectDistance = new Vector2(1f, -1f);

            // 숫자는 시안과 같음: 제목 가운데 위에서 20 · 상태 48 · 막대 66 (안쪽 여백 14)
            CreateLabel(box, "제목", 20f, 22f, gasColor, true).text = title;
            statusLabel = CreateLabel(box, "상태", 48f, 20f, Color.white, false);

            barWidth = boxSize.x - 28f;
            RectTransform track = CreateRect(box, "막대", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(14f, -70f), new Vector2(barWidth, 8f));
            Image trackImage = track.gameObject.AddComponent<Image>();
            trackImage.color = trackColor;
            trackImage.raycastTarget = false;

            // 채움: 왼쪽 끝 기준 사각형의 너비를 줄인다 (무중력 게이지와 같은 방식)
            barFill = CreateRect(track, "채움", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(barWidth, 8f));
            Image fillImage = barFill.gameObject.AddComponent<Image>();
            fillImage.color = gasColor;
            fillImage.raycastTarget = false;

            canvas.enabled = false;
        }

        /// <summary>가운데는 투명, 가장자리로 갈수록 진해지는 흰 그림 (색은 RawImage.color 로 입힌다)</summary>
        private static Texture2D BuildVignetteTexture(int size)
        {
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            Color32[] pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // 타원 거리 0(가운데) ~ 1(변 가운데) ~ 1.41(모서리). 0.6 부터 진해져 1.0 에서 가득 (시안의 흐린 타원)
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    float t = Mathf.Clamp01((Mathf.Sqrt(dx * dx + dy * dy) - 0.6f) / 0.4f);
                    byte a = (byte)Mathf.RoundToInt(t * t * (3f - 2f * t) * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private static RectTransform CreateRect(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 position, Vector2 size)
        {
            RectTransform rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        /// <summary>상자 안 왼쪽 정렬 글자 한 줄 — y = 상자 위에서 글자 가운데까지</summary>
        private TextMeshProUGUI CreateLabel(Transform parent, string name, float y, float fontSize, Color color, bool bold)
        {
            RectTransform rect = CreateRect(parent, name, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(14f, -y), new Vector2(boxSize.x - 28f, 28f));
            TextMeshProUGUI label = rect.gameObject.AddComponent<TextMeshProUGUI>();

            if (font != null)
                label.font = font;

            label.fontSize = fontSize;
            label.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            label.color = color;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.textWrappingMode = TextWrappingModes.NoWrap;   // 줄바꿈 안 함 (Unity 6 · ugui 2.0)
            label.raycastTarget = false;   // 클릭을 막지 않는다
            return label;
        }
    }
}
