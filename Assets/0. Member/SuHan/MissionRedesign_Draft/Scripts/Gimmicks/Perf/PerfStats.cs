using System;
using System.Collections.Generic;

namespace TrustNoOne.Gimmicks
{
    /// <summary>
    /// [역할] 19c-3 성능 측정 규칙 (엔진 없음): 최근 프레임 시간을 모아 평균 FPS · 평균 ms · 느린 1% FPS · 최대 ms 를 내고,
    ///  씬을 불러온 뒤 첫 5초의 최대 ms (시작 멈칫) 를 잰다. 측정판 PerfOverlay 가 매 프레임 Add 를 부른다.
    /// [이유] 판정 · 계산은 엔진 밖에서 테스트한다 (전역 규칙 8장). 숫자 문장도 여기서 만들어 화면과 로그가 같은 글을 쓴다.
    /// [근거] 19c 명세 SP1 ~ SP10 (사용자 "A로 하자" — 게임 안 측정판 · 씬에 넣지 않고 스스로 생김) · SP12 (테스트 후 — 끊김 판정)
    /// </summary>
    public class PerfStats
    {
        /// <summary>최근 프레임 수 — 약 5초 (60 FPS 기준)</summary>
        public const int WindowFrames = 300;

        /// <summary>시작 멈칫을 재는 시간 (씬 불러온 뒤 초) — 반사 프로브 22개가 첫 프레임에 그려지는 구간을 넉넉히 덮음</summary>
        public const float StartupSeconds = 5f;

        private readonly float[] frameMs = new float[WindowFrames];
        private int count;
        private int next;
        private float sinceLoad;

        /// <summary>씬 불러온 뒤 첫 5초 동안 가장 긴 프레임 ms</summary>
        public float StartupMaxMs { get; private set; }

        /// <summary>시작 측정이 끝났는지 (5초 지남)</summary>
        public bool StartupDone { get; private set; }

        /// <summary>모인 프레임 수 (최대 WindowFrames)</summary>
        public int Count => count;

        /// <summary>씬을 새로 불러왔을 때: 시작 측정만 처음부터 (최근 프레임은 그대로)</summary>
        public void ResetStartup()
        {
            sinceLoad = 0f;
            StartupMaxMs = 0f;
            StartupDone = false;
        }

        /// <summary>
        /// 한 프레임 더함 (초 단위 — Time.unscaledDeltaTime). 0 이하 · NaN · 무한은 버림.
        /// 이번 프레임으로 시작 측정이 막 끝났으면 true (측정판이 그때 로그 한 줄을 씀)
        /// </summary>
        public bool Add(float deltaSeconds)
        {
            if (!(deltaSeconds > 0f) || float.IsInfinity(deltaSeconds))
                return false;

            float ms = deltaSeconds * 1000f;
            frameMs[next] = ms;
            next = (next + 1) % WindowFrames;
            if (count < WindowFrames)
                count++;

            if (StartupDone)
                return false;
            sinceLoad += deltaSeconds;
            if (ms > StartupMaxMs)
                StartupMaxMs = ms;
            if (sinceLoad < StartupSeconds)
                return false;
            StartupDone = true;
            return true;
        }

        /// <summary>최근 프레임 평균 ms (없으면 0)</summary>
        public float AverageMs
        {
            get
            {
                if (count == 0)
                    return 0f;
                double sum = 0;
                for (int i = 0; i < count; i++)
                    sum += frameMs[i];
                return (float)(sum / count);
            }
        }

        /// <summary>평균 FPS = 1000 ÷ 평균 ms (없으면 0)</summary>
        public float AverageFps => AverageMs > 0f ? 1000f / AverageMs : 0f;

        /// <summary>최근 프레임 중 가장 긴 ms</summary>
        public float MaxMs
        {
            get
            {
                float max = 0f;
                for (int i = 0; i < count; i++)
                    max = Math.Max(max, frameMs[i]);
                return max;
            }
        }

        /// <summary>느린 1% FPS: 가장 느린 1% 프레임 (적어도 1개) 의 평균 ms 를 FPS 로 — 가끔 끊기는 정도</summary>
        public float Low1PercentFps
        {
            get
            {
                if (count == 0)
                    return 0f;
                var sorted = new List<float>(count);
                for (int i = 0; i < count; i++)
                    sorted.Add(frameMs[i]);
                sorted.Sort((a, b) => b.CompareTo(a));
                int n = Math.Max(1, count / 100);
                double sum = 0;
                for (int i = 0; i < n; i++)
                    sum += sorted[i];
                double ms = sum / n;
                return ms > 0 ? (float)(1000.0 / ms) : 0f;
            }
        }

        /// <summary>(SP12) 끊김으로 보는 프레임 ms — 넘으면 끊김 (40 FPS 아래, 144 Hz 화면의 약 3.6 프레임)</summary>
        public const float SpikeMs = 25f;

        /// <summary>(SP12) 끊김인가 — SpikeMs 를 넘을 때만 (NaN 아님)</summary>
        public static bool IsSpike(float ms) => ms > SpikeMs;

        /// <summary>(SP12) 최근 프레임 중 끊김 수</summary>
        public int SpikeCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < count; i++)
                    if (IsSpike(frameMs[i]))
                        n++;
                return n;
            }
        }

        /// <summary>(SP12) 끊김 로그 한 줄: ms · 그 프레임에 메모리 정리 (GC) 가 있었는지 · 씬</summary>
        public static string SpikeLine(float ms, bool gcHappened, string scene) =>
            $"끊김 {ms:F1} ms · 메모리 정리 {(gcHappened ? "있음" : "없음")} · {scene ?? ""}";

        /// <summary>
        /// (SP14) 로그 한 줄: 시각 · [게임 번호] · 내용. 게임 번호 = 프로세스 번호 — 한 컴퓨터에서 게임을 둘 켜 2인 테스트를 하면
        /// 같은 로그 파일에 두 게임의 줄이 섞여서 (2차 측정) 어느 게임의 숫자인지 가르려고
        /// </summary>
        public static string LogLine(DateTime time, int processId, string text) =>
            $"{time:yyyy-MM-dd HH:mm:ss} [게임 {processId}] {text ?? ""}";

        /// <summary>켜고 끈 상태 글자: 켬 "켬" · 끔 "끔" · 못 씀 "—"</summary>
        public static string OnOff(bool? on) => on == null ? "—" : on.Value ? "켬" : "끔";

        /// <summary>화면 · 로그 한 줄: 평균 FPS · ms · 느린 1% · 최대 ms · 시작 최대 ms</summary>
        public string Describe()
        {
            string startup = StartupDone ? $"{StartupMaxMs:F1} ms" : $"재는 중 {StartupMaxMs:F1} ms";
            return $"FPS {AverageFps:F0} · {AverageMs:F1} ms · 느린 1% {Low1PercentFps:F0} FPS · 최대 {MaxMs:F1} ms · 시작 5초 최대 {startup}";
        }
    }
}
