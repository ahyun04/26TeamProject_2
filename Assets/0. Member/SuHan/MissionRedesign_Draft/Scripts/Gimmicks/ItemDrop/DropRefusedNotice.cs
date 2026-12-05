using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TrustNoOne.Gimmicks
{
    /// <summary>
    /// [역할] "여기서는 내려놓을 수 없습니다" 를 화면 가운데(조준점) 조금 아래에 2초 (본인 PC 만 — 처음 부를 때 Overlay 캔버스를 코드로 만든다).
    /// [이유] 떨굼을 조용히 막으면 G 가 고장 난 것처럼 보인다 — 테스트에서도 눈에 보이는 피드백 (작업 규칙)
    /// [근거] 17f 명세 9장 ZG142. 글꼴 · 기준 화면은 ZeroGEventView 와 같음 (17b ZG61)
    /// </summary>
    public class DropRefusedNotice : MonoBehaviour
    {
        private const string FontResourcePath = "Fonts & Materials/NotoSansKR/NotoSansKR-Medium SDF";

        private static DropRefusedNotice instance;

        private TextMeshProUGUI label;
        private float hideTime;

        public static void Show()
        {
            if (instance == null)
                instance = Create();

            instance.label.text = DropFloorRules.RefusedText;
            instance.label.enabled = true;
            instance.hideTime = Time.unscaledTime + DropFloorRules.RefusedSeconds;
        }

        private void Update()
        {
            if (label != null && label.enabled && Time.unscaledTime >= hideTime)
                label.enabled = false;
        }

        private void OnDestroy()
        {
            if (instance == this)
                instance = null;
        }

        private static DropRefusedNotice Create()
        {
            GameObject canvasObject = new GameObject("DropRefusedNotice (화면)");
            Canvas canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 4990;   // 무중력 화면과 같은 줄 — 팀원 GameFlowUI 5000 아래

            CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            RectTransform rect = new GameObject("안내", typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(canvasObject.transform, false);
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(0f, -140f);   // 화면 가운데(조준점) 조금 아래 (Claude 제안)
            rect.sizeDelta = new Vector2(900f, 50f);

            TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            TMP_FontAsset font = Resources.Load<TMP_FontAsset>(FontResourcePath);

            if (font != null)
                text.font = font;

            text.fontSize = 28f;
            text.fontStyle = FontStyles.Bold;
            text.color = new Color(1f, 196f / 255f, 64f / 255f);   // 무중력 경고와 같은 주황
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;

            DropRefusedNotice notice = canvasObject.AddComponent<DropRefusedNotice>();
            notice.label = text;
            return notice;
        }
    }
}
