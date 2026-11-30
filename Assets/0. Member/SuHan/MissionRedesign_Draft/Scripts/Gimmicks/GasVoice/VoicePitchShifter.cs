using System;

namespace TrustNoOne.Gimmicks
{
    /// <summary>
    /// [역할] 헬륨 목소리 처리의 조절 값 묶음 — 관리자 Inspector 칸에서 온다. Sanitized 가 범위를 묶고, NeedsRebuild 가 "처리기를 새로 만들어야 하나"를 정한다.
    /// [이유] (테스트 후 추가 ①-2) 팀원 테스트 "목소리가 툭툭 끊긴다" → 사용자 "수치 조절 다 가능하게" — Play 중에 귀로 맞출 수 있게 칸으로 뺀다.
    /// [근거] 18b 명세 GV35 ~ GV38
    /// </summary>
    public struct VoicePitchSettings
    {
        public const float DefaultRatio = 1.5f;
        public const float DefaultGlideSeconds = 0.3f;
        public const float DefaultWindowSeconds = 0.04f;
        public const float DefaultSearchSeconds = 0.012f;
        public const float DefaultMix = 1f;

        /// <summary>헬륨 배수 (묶기는 VoicePitchShifter.TargetFor — 0.5 ~ 2.5)</summary>
        public float Ratio;

        /// <summary>시작 · 끝 전환 시간 (초) 0 ~ 2</summary>
        public float GlideSeconds;

        /// <summary>창 길이 (초) 0.01 ~ 0.2 — 길면 이어 붙이는 횟수가 줄고 메아리 느낌이 는다</summary>
        public float WindowSeconds;

        /// <summary>파형 맞춰 이어 붙이기 — 바늘이 건너뛸 때 다른 바늘과 파형이 가장 잘 맞는 자리로</summary>
        public bool AlignSplice;

        /// <summary>맞출 자리 찾는 범위 (초) 0.002 ~ 0.03 — 낮은 목소리(긴 주기)까지 맞추려면 길게</summary>
        public float SearchSeconds;

        /// <summary>바꾼 소리 섞는 양 0 ~ 1 — 1 보다 작으면 원래 목소리를 조금 남김</summary>
        public float Mix;

        public static VoicePitchSettings Default => new VoicePitchSettings
        {
            Ratio = DefaultRatio,
            GlideSeconds = DefaultGlideSeconds,
            WindowSeconds = DefaultWindowSeconds,
            AlignSplice = true,
            SearchSeconds = DefaultSearchSeconds,
            Mix = DefaultMix,
        };

        /// <summary>범위 묶기 — NaN · 무한은 기본값 (GV36)</summary>
        public VoicePitchSettings Sanitized()
        {
            return new VoicePitchSettings
            {
                Ratio = Ratio,   // 변조 배수는 TargetFor 가 묶는다 (변조 아님 → 1 과 함께)
                GlideSeconds = Clamp(GlideSeconds, 0f, 2f, DefaultGlideSeconds),
                WindowSeconds = Clamp(WindowSeconds, 0.01f, 0.2f, DefaultWindowSeconds),
                AlignSplice = AlignSplice,
                SearchSeconds = Clamp(SearchSeconds, 0.002f, 0.03f, DefaultSearchSeconds),
                Mix = Clamp(Mix, 0f, 1f, DefaultMix),
            };
        }

        /// <summary>
        /// (GV37) 처리기를 새로 만들어야 하나 — 지연선 크기 · 이어 붙이는 방식 · 전환 빠르기가 바뀌면 true.
        /// 배수 · 섞는 양은 처리 중에 바로 바뀌므로 false (새로 만들지 않음 — 소리가 끊기지 않게)
        /// </summary>
        public static bool NeedsRebuild(VoicePitchSettings a, VoicePitchSettings b)
        {
            VoicePitchSettings x = a.Sanitized();
            VoicePitchSettings y = b.Sanitized();
            return x.WindowSeconds != y.WindowSeconds || x.AlignSplice != y.AlignSplice
                   || x.SearchSeconds != y.SearchSeconds || x.GlideSeconds != y.GlideSeconds;
        }

        /// <summary>표시 · 로그용 한 줄 — 예) "창 40 ms · 맞춤 켬 (12 ms) · 섞음 1.00 · 전환 0.30초"</summary>
        public string Describe()
        {
            VoicePitchSettings s = Sanitized();
            return $"창 {s.WindowSeconds * 1000f:0} ms · 맞춤 {(s.AlignSplice ? $"켬 ({s.SearchSeconds * 1000f:0} ms)" : "끔")} · 섞음 {s.Mix:0.00} · 전환 {s.GlideSeconds:0.00}초";
        }

        private static float Clamp(float value, float min, float max, float fallback)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
                return fallback;

            return Math.Max(min, Math.Min(max, value));
        }
    }

    /// <summary>
    /// [역할] 목소리의 음높이만 올리는 소리 처리 (헬륨 목소리). 소리 길이 · 말 빠르기는 그대로 — 기획서 3장 "말투는 유지하되 음높이만".
    ///  방식: 들어온 소리를 짧은 지연선(창)에 담고, 두 읽기 바늘이 지연을 줄여 가며 읽는다 (회전 테이프 머리).
    ///  바늘이 배수만큼 빨리 읽어 음높이가 오르고, 지연이 0 에 닿으면 창 길이만큼 뒤로 건너뛴다. 두 바늘은 반 바퀴 어긋나 있고
    ///  각 바늘의 크기는 sin²(π × 지연 / 그 바퀴 길이) — 건너뛰는 순간 그 바늘은 소리가 0 이라 이음매가 들리지 않는다.
    ///  (테스트 후 추가 ①-2) 파형 맞추기를 켜면 건너뛸 자리를 ±찾는 범위 안에서 다른 바늘과 파형이 가장 잘 맞는 곳(상관 최대)으로 고른다 —
    ///  두 바늘이 겹칠 때 파형이 어긋나 서로 지워지는 것(툭툭 끊김)을 줄인다. 두 바늘 크기 합으로 나눠 크기를 일정하게 둔다.
    ///  배수 · 섞는 양은 시작 · 끝에 전환 시간 동안 부드럽게 바뀐다. 배수 1 · 섞는 양 0 이면 들어온 소리를 그대로 돌려준다.
    /// [이유] 보내는 쪽 처리 (질문 2 A) — Photon Recorder 처리기(GasVoicePitchSender)와 혼자 들어 보기(GasVoiceMonitor)가 같은 클래스를 쓴다.
    ///  엔진 없는 순수 클래스라 dotnet 테스트(T60 · T61)로 주파수 · 길이 · 전환 · 맞춤을 잰다. Process 는 새 메모리를 만들지 않는다 (녹음 스레드에서 40 ms 마다).
    /// [스레드] SetTarget · SetMix 는 메인 스레드, Process 는 녹음 · 소리 스레드 — volatile 칸 두 개로만 건넨다.
    /// [근거] 기획서 3장 · 5장, 18b 명세 GV20 ~ GV24 (질문 1 B 1.5배) · GV35 ~ GV38 (테스트 후 추가)
    /// </summary>
    public sealed class VoicePitchShifter
    {
        /// <summary>배수의 허용 범위 — 이상한 칸 값이 귀를 다치게 하지 않게 (GV21)</summary>
        public const float MinRatio = 0.5f;
        public const float MaxRatio = 2.5f;

        private const int Taps = 2;

        private readonly int channels;
        private readonly int window;          // 창 길이(샘플) — 한 바퀴의 기본 지연
        private readonly int search;          // 맞출 자리 찾는 범위(샘플, ±) — 맞추기 끔이면 0
        private readonly int corr;            // 파형을 비교하는 길이(샘플) = 찾는 범위와 같게 (낮은 목소리 한 주기 이상)
        private readonly int compareStep;     // 비교할 때 건너뛰는 샘플 (약 12 kHz 로 비교 — 24 kHz 는 2, 48 kHz 는 4. 더 성기면 효과가 줄었음: 시험 1.1 → 2.3 dB)
        private readonly int searchStep;      // 먼저 성기게 찾는 간격 (24 kHz 는 1 = 전부, 48 kHz 는 2) → 그 둘레만 촘촘히
        private readonly float[][] lines;     // 채널마다 지연선
        private readonly double[][] delays;   // 채널 · 바늘마다 지금 지연(샘플)
        private readonly double[][] spans;    // 채널 · 바늘마다 이번 바퀴 길이(샘플)
        private int writePos;                 // 모든 채널이 같은 위치에 쓴다
        private readonly double glideSamples; // 전환에 걸리는 샘플 수 (0 이면 바로)

        private volatile float requested = 1f; // 메인 스레드가 정한 목표 배수
        private volatile float requestedMix = 1f;
        private float seenTarget = 1f;
        private double ratio = 1;               // 지금 배수
        private double wet;                     // 바꾼 소리를 섞는 양 0 ~ 1 (전환)
        private double ratioStep;

        /// <summary>지금 배수 (테스트 · 표시용 — 처리 스레드 값)</summary>
        public float CurrentRatio => (float)ratio;

        /// <summary>지금 전환 섞는 양 0 ~ 1 (0 = 원래 소리 그대로) — 칸 "섞는 양"을 곱하기 전</summary>
        public float Wet => (float)wet;

        /// <summary>목표 배수 (메인 스레드가 마지막으로 정한 값)</summary>
        public float Target => requested;

        /// <summary>칸 "섞는 양" 0 ~ 1</summary>
        public float Mix => requestedMix;

        /// <summary>파형 맞추기를 쓰나</summary>
        public bool Aligned => search > 0;

        /// <summary>(18b 처음 판과 같은 생성) 맞추기 끔 · 섞는 양 1</summary>
        public VoicePitchShifter(int sampleRate, int channelCount, float windowSeconds, float glideSeconds)
            : this(sampleRate, channelCount, new VoicePitchSettings
            {
                Ratio = 1f,
                GlideSeconds = float.IsNaN(glideSeconds) || glideSeconds < 0f ? 0f : glideSeconds,
                WindowSeconds = float.IsNaN(windowSeconds) ? VoicePitchSettings.DefaultWindowSeconds : Math.Max(0.005f, Math.Min(0.2f, windowSeconds)),
                AlignSplice = false,
                SearchSeconds = VoicePitchSettings.DefaultSearchSeconds,
                Mix = 1f,
            }, false)
        {
        }

        /// <param name="sampleRate">샘플 주파수 (Hz) — 녹음 원본 값. 1 미만이면 24000 (Recorder 기본)</param>
        /// <param name="channelCount">채널 수 (섞여 들어옴: 왼 · 오 · 왼 · 오 …). 1 미만이면 1</param>
        /// <param name="settings">조절 값 (Sanitized 로 묶어서 씀). Ratio 는 쓰지 않음 — SetTarget 으로</param>
        public VoicePitchShifter(int sampleRate, int channelCount, VoicePitchSettings settings)
            : this(sampleRate, channelCount, settings.Sanitized(), false)
        {
        }

        private VoicePitchShifter(int sampleRate, int channelCount, VoicePitchSettings s, bool _)
        {
            int rate = sampleRate >= 1 ? sampleRate : 24000;
            channels = channelCount >= 1 ? channelCount : 1;
            window = Math.Max(8, (int)(rate * (double)s.WindowSeconds));
            search = s.AlignSplice ? Math.Max(1, (int)(rate * (double)s.SearchSeconds)) : 0;
            corr = Math.Max(8, (int)(rate * (double)s.SearchSeconds));
            compareStep = Math.Max(2, rate / 12000);
            searchStep = Math.Max(1, rate / 24000);
            glideSamples = Math.Round(rate * (double)s.GlideSeconds);   // 정수 샘플 — 0.3f 는 float 로 0.3 이 아니라 7200.0003 이 되어 끝에 닿지 않았음 (18b 시험 제작)
            requestedMix = s.Mix;

            // 지연선: 창 + 건너뛸 때 더할 수 있는 범위(+search) + 비교 길이 + 보간 여유
            int length = window + search * 2 + corr + 8;
            lines = new float[channels][];
            delays = new double[channels][];
            spans = new double[channels][];

            for (int c = 0; c < channels; c++)
            {
                lines[c] = new float[length];
                delays[c] = new double[Taps];
                spans[c] = new double[Taps];

                // 두 바늘은 반 바퀴 어긋나게 출발 (크기 합 sin² + cos² = 1)
                delays[c][0] = 0;
                spans[c][0] = window;
                delays[c][1] = window / 2.0;
                spans[c][1] = window;
            }
        }

        /// <summary>
        /// (GV21) 변조 중인가 · 칸 배수 → 목표 배수. 변조가 아니면 1, 칸 값이 NaN · 0 이하면 1, 그 밖은 0.5 ~ 2.5 로 묶는다.
        /// </summary>
        public static float TargetFor(bool modulated, float heliumRatio)
        {
            if (!modulated || float.IsNaN(heliumRatio) || float.IsInfinity(heliumRatio) || heliumRatio <= 0f)
                return 1f;

            return Math.Max(MinRatio, Math.Min(MaxRatio, heliumRatio));
        }

        /// <summary>목표 배수를 정한다 (아무 스레드 — 보통 메인). 1 이면 원래 목소리로 돌아간다. 다음 Process 부터 전환 시간 동안 옮겨 간다</summary>
        public void SetTarget(float target)
        {
            requested = float.IsNaN(target) || float.IsInfinity(target) ? 1f : Math.Max(MinRatio, Math.Min(MaxRatio, target));
        }

        /// <summary>(GV38) 칸 "섞는 양" 0 ~ 1 — 바로 적용 (NaN → 1)</summary>
        public void SetMix(float mix)
        {
            requestedMix = float.IsNaN(mix) || float.IsInfinity(mix) ? 1f : Math.Max(0f, Math.Min(1f, mix));
        }

        /// <summary>소리 한 덩어리를 그 자리에서 바꾸고 같은 배열을 돌려준다 (null · 빈 배열도 그대로). 새 메모리를 만들지 않는다</summary>
        public float[] Process(float[] buffer)
        {
            if (buffer == null)
                return null;

            int frames = buffer.Length / channels;
            float mix = requestedMix;

            for (int f = 0; f < frames; f++)
            {
                Advance();

                for (int c = 0; c < channels; c++)
                {
                    int i = f * channels + c;
                    buffer[i] = Sample(c, buffer[i], mix);
                }

                writePos = (writePos + 1) % lines[0].Length;
            }

            return buffer;
        }

        /// <summary>16비트 소리 (Photon 마이크 방식일 때) — float 와 같은 처리, 넘치면 ±32767 로 자른다</summary>
        public short[] Process(short[] buffer)
        {
            if (buffer == null)
                return null;

            int frames = buffer.Length / channels;
            float mix = requestedMix;

            for (int f = 0; f < frames; f++)
            {
                Advance();

                for (int c = 0; c < channels; c++)
                {
                    int i = f * channels + c;
                    float y = Sample(c, buffer[i] / 32768f, mix) * 32768f;
                    buffer[i] = (short)Math.Max(-32767f, Math.Min(32767f, y));
                }

                writePos = (writePos + 1) % lines[0].Length;
            }

            return buffer;
        }

        /// <summary>한 프레임마다: 목표가 바뀌었으면 빠르기를 다시 재고, 배수 · 섞는 양을 한 걸음 옮긴다</summary>
        private void Advance()
        {
            float target = requested;

            if (target != seenTarget)
            {
                seenTarget = target;
                ratioStep = glideSamples > 0 ? Math.Abs(target - ratio) / glideSamples : double.MaxValue;
            }

            ratio = MoveTowards(ratio, seenTarget, ratioStep);

            // 섞는 양: 목표가 1 이 아니면 1 로, 1 이면 0 으로 — 배수와 같은 시간에 (GV22)
            double wetStep = glideSamples > 0 ? 1.0 / glideSamples : double.MaxValue;
            wet = MoveTowards(wet, seenTarget != 1f ? 1.0 : 0.0, wetStep);

            if (wet <= 0 && seenTarget == 1f)
                ratio = 1;
        }

        /// <summary>한 채널 한 샘플: 지연선에 쓰고, 바늘을 옮기고(건너뛰기 포함), 섞는 양이 0 이면 그대로, 아니면 두 바늘 소리를 섞어 돌려준다</summary>
        private float Sample(int channel, float input, float mix)
        {
            float[] line = lines[channel];
            double[] d = delays[channel];
            double[] span = spans[channel];
            line[writePos] = input;

            double speed = ratio - 1.0;   // 샘플마다 지연이 줄어드는 양 (배수 < 1 이면 늘어남)

            for (int k = 0; k < Taps; k++)
            {
                d[k] -= speed;

                if (d[k] < 0)
                {
                    // 위로 올림: 창 길이만큼 뒤로 건너뜀 (+ 맞추기면 다른 바늘과 파형이 맞는 자리)
                    double next = d[k] + window;
                    if (search > 0)
                        next += BestOffset(line, (int)next, d[1 - k]);
                    d[k] = next;
                    span[k] = next;
                }
                else if (d[k] > span[k])
                {
                    // 아래로 내림 (배수 < 1): 창 길이만큼 앞으로 — 맞추기 없음 (헬륨은 위로만)
                    d[k] -= window;
                    if (d[k] < 0)
                        d[k] = 0;
                    span[k] = window;
                }
            }

            float amount = (float)wet * mix;

            if (amount <= 0f)
                return input;

            double y = 0;
            double gains = 0;

            for (int k = 0; k < Taps; k++)
            {
                double x = span[k] > 0 ? d[k] / span[k] : 0;
                if (x < 0) x = 0;
                if (x > 1) x = 1;
                double g = Math.Sin(Math.PI * x);
                g *= g;
                y += Read(line, d[k]) * g;
                gains += g;
            }

            // 크기 합으로 나눔 — 맞추기로 바퀴 길이가 달라져도 크기가 일정 (끔이면 합이 1 이라 그대로)
            double shifted = gains > 1e-9 ? y / gains : input;
            return (float)(input + (shifted - input) * amount);
        }

        /// <summary>
        /// (GV35) 건너뛸 기본 지연 baseDelay 둘레 ±search 에서, 다른 바늘(otherDelay)이 지금부터 읽을 파형과 가장 잘 맞는(정규화 상관 최대) 차이를 고른다.
        /// 지연선 밖으로 나가는 후보는 건너뛴다. 소리가 거의 없으면 0.
        /// </summary>
        private int BestOffset(float[] line, int baseDelay, double otherDelay)
        {
            int n = line.Length;
            int other = (int)otherDelay;
            int best = 0;
            double bestScore = double.MinValue;

            // 성기게 한 번 (searchStep 간격) → 가장 좋은 곳 둘레 ±(searchStep − 1) 을 촘촘히 — 48 kHz 2채널 들어 보기도 무겁지 않게
            for (int o = -search; o <= search; o += searchStep)
                Score(line, baseDelay, other, o, n, ref best, ref bestScore);

            int center = best;

            for (int o = center - searchStep + 1; o < center + searchStep; o++)
            {
                if (o != center && o >= -search && o <= search)
                    Score(line, baseDelay, other, o, n, ref best, ref bestScore);
            }

            return best;
        }

        /// <summary>후보 차이 o 의 정규화 상관을 재서 더 좋으면 best 로 (지연선 밖 후보는 건너뜀)</summary>
        private void Score(float[] line, int baseDelay, int other, int o, int n, ref int best, ref double bestScore)
        {
            int cand = baseDelay + o;

            if (cand < corr || cand >= n - 2)
                return;

            double c = 0, e1 = 1e-12, e2 = 1e-12;

            for (int m = 0; m < corr; m += compareStep)
            {
                float a = Raw(line, cand - m);
                float b = Raw(line, other - m);
                c += a * b;
                e1 += a * a;
                e2 += b * b;
            }

            double score = c / Math.Sqrt(e1 * e2);

            if (score > bestScore)
            {
                bestScore = score;
                best = o;
            }
        }

        /// <summary>지연선에서 delay 샘플 전의 값 (정수, 음수 지연 = 0)</summary>
        private float Raw(float[] line, int delay)
        {
            int n = line.Length;
            int r = writePos - (delay > 0 ? delay : 0);

            while (r < 0)
                r += n;

            return line[r % n];
        }

        /// <summary>지연선에서 delay 샘플 전의 값 (사이 값은 두 샘플을 직선으로 이음)</summary>
        private float Read(float[] line, double delay)
        {
            int n = line.Length;
            double r = writePos - delay;

            while (r < 0)
                r += n;

            int i = (int)r;
            double t = r - i;
            float a = line[i % n];
            float b = line[(i + 1) % n];
            return (float)(a + (b - a) * t);
        }

        private static double MoveTowards(double current, double target, double step)
        {
            if (Math.Abs(target - current) <= step)
                return target;

            return current + Math.Sign(target - current) * step;
        }
    }
}
