using System.Collections.Generic;
using TrustNoOne.Missions;
using UnityEngine;

namespace TrustNoOne.Gimmicks
{
    /// <summary>
    /// [역할] 미션 장치 (MissionStation) 안의 월드 공간 화면 (Canvas — 글자 · 게이지 · 버튼) 을, 내 카메라와의 거리만큼
    ///  장면 안개 식대로 흐리게 한다 (화면 투명도 = 1 - 안개 양). 가까이서는 지금처럼 또렷하고 멀어질수록 안개 낀 기계 쪽으로 사라진다.
    /// [이유] UI 셰이더 (Image · TextMeshPro) 는 장면 안개를 계산하지 않아, 안개 속에서 미션 화면만 멀리서도 또렷했다.
    ///  안개 색 판을 덮는 방법은 안테나 · 밸브 화면에 바탕이 없어 (글자 · 버튼만) 빈 곳에 판 모양이 생겨서, 화면 전체 투명도로 한다.
    ///  각 컴퓨터가 자기 카메라로 따로 계산한다 (꾸미기 — 동기화 없음). 투명도만 바꾸므로 버튼 누르기 (레이캐스트) 는 그대로.
    ///  카메라는 켜진 카메라 중 depth 가 가장 큰 것 (로컬 플레이어 카메라 — PromptBillboard 와 같은 방법, 플레이어 카메라에 MainCamera 태그 없음).
    ///  팀원 UI (HUD · 죽음 화면) 는 건드리지 않게 내 MissionStation 아래 화면만 찾는다. 화면마다 내 CanvasGroup 을 붙이고,
    ///  이미 CanvasGroup 이 있는 화면은 다른 코드가 쓸 수 있어 건너뛴다.
    /// [근거] 19a 명세 ML26 · 19d 명세 SM15 (사용자 "안개가 있고 멀리서 미션 오브젝트가 저렇게 화면?부분이 잘보여" → 시안 → "b로 하자"). 식은 MoodLightingRules.FogAmount
    /// </summary>
    public class MoodScreenFog : MonoBehaviour
    {
        private readonly List<CanvasGroup> screens = new List<CanvasGroup>();
        private readonly HashSet<Canvas> seen = new HashSet<Canvas>();
        private float nextScanTime;
        private Camera viewCamera;
        private float nextCameraSearchTime;

        private void LateUpdate()
        {
            if (Time.unscaledTime >= nextScanTime)
            {
                nextScanTime = Time.unscaledTime + MoodLightingRules.ScreenFogRescanSeconds;
                Scan();
            }

            Camera cam = GetViewCamera();
            bool fogOn = RenderSettings.fog && cam != null;
            int mode = (int)RenderSettings.fogMode;
            float density = RenderSettings.fogDensity;
            float start = RenderSettings.fogStartDistance;
            float end = RenderSettings.fogEndDistance;

            for (int i = screens.Count - 1; i >= 0; i--)
            {
                CanvasGroup group = screens[i];
                if (group == null)
                {
                    screens.RemoveAt(i); // 장치가 사라짐
                    continue;
                }

                float alpha = 1f;
                if (fogOn)
                {
                    float distance = Vector3.Distance(cam.transform.position, group.transform.position);
                    alpha = MoodLightingRules.ScreenFogAlpha(MoodLightingRules.FogAmount(mode, density, start, end, distance));
                }
                group.alpha = alpha;
            }
        }

        // 부품을 빼거나 끄면 화면을 또렷하게 돌린다
        private void OnDisable()
        {
            foreach (CanvasGroup group in screens)
            {
                if (group != null)
                    group.alpha = 1f;
            }
        }

        // 미션 장치 아래 월드 공간 화면을 찾아 처음 본 것에만 내 CanvasGroup 을 붙인다
        private void Scan()
        {
            foreach (MissionStation station in FindObjectsByType<MissionStation>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                foreach (Canvas canvas in station.GetComponentsInChildren<Canvas>(true))
                {
                    if (canvas.renderMode != RenderMode.WorldSpace || !seen.Add(canvas))
                        continue;
                    if (canvas.GetComponent<CanvasGroup>() != null)
                        continue; // 다른 코드의 CanvasGroup — 건드리지 않음
                    screens.Add(canvas.gameObject.AddComponent<CanvasGroup>());
                }
            }
        }

        private Camera GetViewCamera()
        {
            if (viewCamera != null && viewCamera.isActiveAndEnabled && Time.unscaledTime < nextCameraSearchTime)
                return viewCamera;

            nextCameraSearchTime = Time.unscaledTime + 0.5f;
            viewCamera = null;
            foreach (Camera cam in Camera.allCameras)
            {
                if (viewCamera == null || cam.depth > viewCamera.depth)
                    viewCamera = cam;
            }
            return viewCamera;
        }
    }
}
