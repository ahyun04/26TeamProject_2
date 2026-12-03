using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace TrustNoOne.Gimmicks
{
    /// <summary>
    /// [역할] 19c-3 게임 안 성능 측정판 (내 화면만). 게임이 시작되면 스스로 생겨 씬이 바뀌어도 남는다 (씬에 넣지 않음).
    ///  F12 로 열고 닫음. 열려 있을 때 화면 왼쪽 위에 FPS · ms · 느린 1% · 최대 · 시작 5초 최대를 보여 주고,
    ///  숫자 키로 무거운 효과를 끄고 켠다: 1 천장 등 그림자 · 2 반사 프로브 · 3 SSAO (빌드에서만) · 4 떠다니는 먼지.
    ///  결과는 Application.persistentDataPath/perf19c.log 에 남긴다 (씬마다 시작 멈칫 한 줄 · 끄고 켤 때 · 열린 동안 5초마다).
    /// [이유] 19a ~ 19c 에서 더한 실시간 그림자 21 · 실시간 반사 프로브 22 · SSAO High · 먼지 4200 알갱이가 실제 빌드에서
    ///  얼마나 무거운지 직접 보며 비교하려고. 네트워크와 상관없는 내 화면 전용 도구라 동기화하지 않는다.
    ///  에디터에서는 SSAO 를 끄지 않는다 — 렌더러 기능을 끄면 공유 파일 URP_Asset_Renderer 가 바뀌어 저장될 수 있어서.
    /// [근거] 19c 명세 SP1 ~ SP10 (사용자 "A로 하자" 두 번 — 게임 안 측정판 · 씬에 넣지 않고 스스로 생김). 계산은 PerfStats.
    ///  숫자 키 1 ~ 9 는 프로젝트에서 쓰지 않음 (조사), F12 도 비어 있음 (F1 ~ F11 사용 중).
    ///  (테스트 후 SP11 ~ SP13) 5 = 프레임 제한 풀기 (빌드만 — 144 Hz 수직 동기에 묶여 효과별 비용이 안 보였음) ·
    ///  25 ms 넘는 프레임은 메모리 정리 (GC) 여부와 함께 로그 (1초에 한 줄까지) · 씬 불러옴 · 측정판 생김을 로그 (시작 멈칫 숫자 어긋남 진단)
    /// </summary>
    public class PerfOverlay : MonoBehaviour
    {
        /// <summary>열고 닫는 키</summary>
        public const KeyCode ToggleKey = KeyCode.F12;

        /// <summary>떠다니는 먼지 묶음 이름 (19c-2 MoodLightingInstaller.DustGroupName 과 같아야 함)</summary>
        public const string DustGroupName = "MoodLightingDust (떠다니는 먼지 — 19c)";

        /// <summary>로그 파일 이름</summary>
        public const string LogFileName = "perf19c.log";

        /// <summary>열린 동안 로그를 남기는 간격 (초)</summary>
        private const float LogInterval = 5f;

        private static PerfOverlay instance;

        private readonly PerfStats stats = new PerfStats();
        private readonly Dictionary<Light, LightShadows> savedShadows = new Dictionary<Light, LightShadows>();
        private readonly List<ScriptableRendererFeature> disabledSsao = new List<ScriptableRendererFeature>();
        private bool open;
        private bool shadowsOn = true;
        private bool probesOn = true;
        private bool ssaoOn = true;
        private bool dustOn = true;
        private float nextLog;
        private string logPath;
        private static int created;
        private int processId;
        private bool uncapped;
        private int savedVSync;
        private int savedFrameRate;
        private int lastGc;
        private int gcSinceLog;
        private int spikesSinceLog;
        private float nextSpikeLog;
        private GUIStyle style;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (instance != null)
                return;
            var go = new GameObject("PerfOverlay (성능 측정 F12 — 19c)");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<PerfOverlay>();
        }

        private void Awake()
        {
            logPath = Path.Combine(Application.persistentDataPath, LogFileName);
            processId = System.Diagnostics.Process.GetCurrentProcess().Id; // (SP14) 두 게임이 같은 로그에 쓸 때 구분
            created++;
            lastGc = GC.CollectionCount(0);
            Log($"--- 시작 · {(Application.isEditor ? "에디터" : "빌드")} · {SystemInfo.graphicsDeviceName} · {SystemInfo.processorType}");
            // (SP13 진단) 측정판이 두 개 생기는지
            Log($"측정판 생김 #{created} · vSyncCount {QualitySettings.vSyncCount} · targetFrameRate {Application.targetFrameRate} · 화면 {Screen.currentResolution.refreshRateRatio.value:F0} Hz");
        }

        private void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;

        private void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

        private void OnDestroy()
        {
            // 빌드에서 끈 SSAO 를 되돌려 둠 (메모리 안 렌더러 기능)
            foreach (ScriptableRendererFeature feature in disabledSsao)
                if (feature != null)
                    feature.SetActive(true);
            if (uncapped)
                SetUncapped(false);
            if (instance == this)
                instance = null;
        }

        // 새 씬: 시작 멈칫을 처음부터 · 새 씬의 효과는 모두 켜진 채로 시작
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // (SP13 진단) 시작 멈칫 숫자가 로그 · 측정판에서 달랐음 — 두 번 불러오는지 · 어떤 방식인지
            Log($"씬 불러옴 {scene.name} · {mode} · 활성 {SceneManager.GetActiveScene().name}");
            if (mode != LoadSceneMode.Single)
                return;
            stats.ResetStartup();
            savedShadows.Clear();
            shadowsOn = probesOn = dustOn = true;
            if (!ssaoOn)
                SetSsao(true);
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (stats.Add(dt))
                Log($"{SceneManager.GetActiveScene().name} 시작 5초 최대 {stats.StartupMaxMs:F1} ms");

            // (SP12) 메모리 정리 · 끊김 — 닫혀 있어도 기록 (가끔 끊김 원인 가르기)
            int gc = GC.CollectionCount(0);
            bool gcHappened = gc != lastGc;
            lastGc = gc;
            if (gcHappened)
                gcSinceLog++;
            float ms = dt * 1000f;
            if (PerfStats.IsSpike(ms))
            {
                spikesSinceLog++;
                if (Time.unscaledTime >= nextSpikeLog)
                {
                    nextSpikeLog = Time.unscaledTime + 1f;
                    Log(PerfStats.SpikeLine(ms, gcHappened, SceneManager.GetActiveScene().name));
                }
            }

            if (Input.GetKeyDown(ToggleKey))
            {
                open = !open;
                Log($"측정판 {(open ? "열기" : "닫기")} · {Line()}");
                nextLog = Time.unscaledTime + LogInterval;
            }
            if (!open)
                return;

            if (Input.GetKeyDown(KeyCode.Alpha1))
                SetShadows(!shadowsOn);
            if (Input.GetKeyDown(KeyCode.Alpha2))
                SetProbes(!probesOn);
            if (Input.GetKeyDown(KeyCode.Alpha3))
                SetSsao(!ssaoOn);
            if (Input.GetKeyDown(KeyCode.Alpha4))
                SetDust(!dustOn);
            if (Input.GetKeyDown(KeyCode.Alpha5))
                SetUncapped(!uncapped);

            if (Time.unscaledTime >= nextLog)
            {
                nextLog = Time.unscaledTime + LogInterval;
                Log($"{Line()} · 지난 5초 끊김 {spikesSinceLog} · 메모리 정리 {gcSinceLog}");
                spikesSinceLog = 0;
                gcSinceLog = 0;
            }
        }

        // 화면 · 로그 한 줄 — 숫자 · 화면 크기 · 켜고 끈 상태
        private string Line()
        {
            bool? ssao = Application.isEditor ? (bool?)null : ssaoOn;
            return $"{SceneManager.GetActiveScene().name} · {Screen.width}×{Screen.height} {Screen.fullScreenMode} · {stats.Describe()} · "
                   + $"그림자 {PerfStats.OnOff(shadowsOn)} · 프로브 {PerfStats.OnOff(probesOn)} · SSAO {PerfStats.OnOff(ssao)} · 먼지 {PerfStats.OnOff(dustOn)} · "
                   + $"제한 풀기 {PerfStats.OnOff(Application.isEditor ? (bool?)null : uncapped)} · 최근 끊김 {stats.SpikeCount}";
        }

        // 5 (SP11): 프레임 제한 풀기 — 수직 동기 끔 · targetFrameRate −1, 다시 누르면 원래 값. 빌드에서만 (에디터 품질 설정 파일 보호)
        private void SetUncapped(bool on)
        {
            if (Application.isEditor)
            {
                Log("5 제한 풀기: 에디터에서는 바꾸지 않음 (품질 설정 파일 보호) — 빌드에서 재세요");
                return;
            }
            if (on)
            {
                savedVSync = QualitySettings.vSyncCount;
                savedFrameRate = Application.targetFrameRate;
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
            }
            else
            {
                QualitySettings.vSyncCount = savedVSync;
                Application.targetFrameRate = savedFrameRate;
            }
            uncapped = on;
            Log($"5 제한 풀기 {PerfStats.OnOff(on)} (vSyncCount {QualitySettings.vSyncCount} · targetFrameRate {Application.targetFrameRate}) · {Line()}");
        }

        // 1: 천장 등 (Spot Light…) 실시간 그림자 끄고 켬 — 원래 종류를 기억했다 되돌림
        private void SetShadows(bool on)
        {
            int n = 0;
            foreach (Light light in FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!MoodLightingRules.IsCeilingInAnyScene(light.name)) // (19d SM10) 4~12 Spot Light · StandBy Point Light
                    continue;
                if (!on)
                {
                    if (!savedShadows.ContainsKey(light))
                        savedShadows[light] = light.shadows;
                    light.shadows = LightShadows.None;
                }
                else if (savedShadows.TryGetValue(light, out LightShadows saved))
                {
                    light.shadows = saved;
                }
                n++;
            }
            if (on)
                savedShadows.Clear();
            shadowsOn = on;
            Log($"1 그림자 {PerfStats.OnOff(on)} (천장 등 {n}) · {Line()}");
        }

        // 2: 반사 프로브 끄고 켬 (다시 켜면 그 순간 다시 그림 — 멈칫이 보일 수 있음).
        //  (19d SB22) 프로브가 코드로 찍기라 켤 때 직접 찍는다 (켜기만 하면 다시 그리지 않음)
        private void SetProbes(bool on)
        {
            ReflectionProbe[] probes = FindObjectsByType<ReflectionProbe>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (ReflectionProbe probe in probes)
            {
                probe.enabled = on;
                if (on && probe.isActiveAndEnabled)
                    probe.RenderProbe();
            }
            probesOn = on;
            Log($"2 반사 프로브 {PerfStats.OnOff(on)} ({probes.Length}) · {Line()}");
        }

        // 3: SSAO 끄고 켬 — 빌드에서만 (에디터에서 끄면 공유 렌더러 파일이 바뀔 수 있음)
        private void SetSsao(bool on)
        {
            if (Application.isEditor)
            {
                Log("3 SSAO: 에디터에서는 끄지 않음 (공유 렌더러 파일 보호) — 빌드에서 재세요");
                return;
            }
            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset asset))
                return;
            int n = 0;
            if (!on)
            {
                foreach (ScriptableRendererData data in asset.rendererDataList)
                {
                    if (data == null)
                        continue;
                    foreach (ScriptableRendererFeature feature in data.rendererFeatures)
                    {
                        if (feature is ScreenSpaceAmbientOcclusion && feature.isActive)
                        {
                            feature.SetActive(false);
                            disabledSsao.Add(feature);
                            n++;
                        }
                    }
                }
            }
            else
            {
                foreach (ScriptableRendererFeature feature in disabledSsao)
                    if (feature != null)
                    {
                        feature.SetActive(true);
                        n++;
                    }
                disabledSsao.Clear();
            }
            ssaoOn = on;
            Log($"3 SSAO {PerfStats.OnOff(on)} ({n}) · {Line()}");
        }

        // 4: 떠다니는 먼지 묶음 끄고 켬
        private void SetDust(bool on)
        {
            GameObject group = FindInScene(DustGroupName);
            if (group != null)
                group.SetActive(on);
            dustOn = on;
            Log($"4 먼지 {PerfStats.OnOff(on)} ({(group == null ? "묶음 없음" : "묶음 있음")}) · {Line()}");
        }

        // 꺼진 오브젝트도 찾음 (GameObject.Find 는 꺼진 것을 못 찾음)
        private static GameObject FindInScene(string objectName)
        {
            foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == objectName)
                        return t.gameObject;
            return null;
        }

        private void Log(string line)
        {
            try
            {
                File.AppendAllText(logPath, PerfStats.LogLine(DateTime.Now, processId, line) + Environment.NewLine);
            }
            catch (Exception)
            {
                // 로그를 못 써도 게임은 그대로 (측정판은 꾸미기 도구)
            }
        }

        private void OnGUI()
        {
            if (!open)
                return;
            if (style == null)
                style = new GUIStyle(GUI.skin.label) { fontSize = 16, richText = false };
            bool? ssao = Application.isEditor ? (bool?)null : ssaoOn;
            string text = $"성능 측정 (F12 닫기)\n{stats.Describe()}\n{Screen.width}×{Screen.height} {Screen.fullScreenMode}\n"
                          + $"1 그림자 {PerfStats.OnOff(shadowsOn)}   2 반사 프로브 {PerfStats.OnOff(probesOn)}   "
                          + $"3 SSAO {PerfStats.OnOff(ssao)}{(Application.isEditor ? " (빌드에서만)" : "")}   4 먼지 {PerfStats.OnOff(dustOn)}   "
                          + $"5 제한 풀기 {PerfStats.OnOff(Application.isEditor ? (bool?)null : uncapped)}\n최근 끊김 (25 ms 넘음) {stats.SpikeCount}\n로그: {logPath}";
            var rect = new Rect(10f, 10f, 860f, 140f);
            GUI.color = new Color(0f, 0f, 0f, 0.7f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(18f, 14f, 850f, 135f), text, style);
        }
    }
}
