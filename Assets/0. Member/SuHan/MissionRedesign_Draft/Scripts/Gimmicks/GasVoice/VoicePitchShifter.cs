using System;

namespace TrustNoOne.Gimmicks
{
    /// <summary>
    /// [역할] 목소리의 음높이만 올리는 소리 처리 (헬륨 목소리). 소리 길이 · 말 빠르기는 그대로 — 기획서 3장 "말투는 유지하되 음높이만".
    ///  방식: 들어온 소리를 짧은 지연선(창 0.04초)에 담고, 두 읽기 바늘이 지연선을 거꾸로 돌며 읽는다 (회전 테이프 머리).
    ///  바늘이 도는 빠르기만큼 소리가 빨리 읽혀 음높이가 배수만큼 오르고, 바늘이 한 바퀴 돌아 건너뛰는 곳은 두 바늘을 반씩 겹쳐(sin² 가중치) 이어 붙인다.
    ///  배수 · 섞는 양(원래 소리 ↔ 바꾼 소리)은 시작 · 끝에 glideSeconds 동안 부드럽게 바뀐다 (뚝 끊기는 소리 방지).
    ///  배수 1 · 섞는 양 0 이면 들어온 소리를 그대로 돌려준다 (평소 목소리는 한 샘플도 바뀌지 않음).
    /// [이유] 보내는 쪽 처리 (질문 2 A) — Photon Recorder 의 처리기(GasVoicePitchSender)와 혼자 들어 보기(GasVoiceMonitor)가 같은 클래스를 쓴다.
    ///  엔진 없는 순수 클래스라 dotnet 테스트(T60)로 주파수 · 길이 · 부드러운 전환을 잰다. Process 는 새 메모리를 만들지 않는다 (녹음 스레드에서 40 ms 마다 불림).
    /// [스레드] SetTarget 은 메인 스레드, Process 는 녹음 · 소리 스레드 — 목표 배수는 volatile 칸 하나로만 건넨다.
    /// [근거] 기획서 3장 · 5장 "헬륨가스를 마신 것처럼 음높이가 높아지는 효과", 18b 명세 GV20 ~ GV24 (질문 1 B 1.5배)
    /// </summary>
    public sealed class VoicePitchShifter
    {
        /// <summary>배수의 허용 범위 — 이상한 칸 값이 귀를 다치게 하지 않게 (GV21)</summary>
        public const float MinRatio = 0.5f;
        public const float MaxRatio = 2.5f;

        private readonly int channels;
        private readonly int window;          // 창 길이(샘플) — 바늘이 한 바퀴 도는 지연
        private readonly float[][] lines;     // 채널마다 지연선 (창 + 보간 여유)
        private readonly double[] phases;     // 채널마다 바늘 위치 0 ~ 1
        private int writePos;                 // 모든 채널이 같은 위치에 쓴다 (한 프레임 = 채널 수만큼 샘플)
        private readonly double glideSamples; // 전환에 걸리는 샘플 수 (0 이면 바로)

        private volatile float requested = 1f; // 메인 스레드가 정한 목표 배수
        private float seenTarget = 1f;          // 처리 스레드가 마지막으로 본 목표
        private double ratio = 1;               // 지금 배수
        private double wet;                     // 바꾼 소리를 섞는 양 0 ~ 1
        private double ratioStep;               // 샘플마다 배수가 움직이는 양 (목표가 바뀔 때 다시 잼)

        /// <summary>지금 배수 (테스트 · 표시용 — 처리 스레드 값)</summary>
        public float CurrentRatio => (float)ratio;

        /// <summary>지금 섞는 양 0 ~ 1 (0 = 원래 소리 그대로)</summary>
        public float Wet => (float)wet;

        /// <summary>목표 배수 (메인 스레드가 마지막으로 정한 값)</summary>
        public float Target => requested;

        /// <param name="sampleRate">샘플 주파수 (Hz) — 녹음 원본 값. 1 미만이면 24000 (Recorder 기본)</param>
        /// <param name="channelCount">채널 수 (섞여 들어옴: 왼 · 오 · 왼 · 오 …). 1 미만이면 1</param>
        /// <param name="windowSeconds">창 길이 (초) — 0.04 (질문 1 시안과 같은 값). 0.005 ~ 0.2 로 묶음</param>
        /// <param name="glideSeconds">시작 · 끝 전환 시간 (초) — 0.3 (Claude 제안). 음수 · NaN 이면 0</param>
        public VoicePitchShifter(int sampleRate, int channelCount, float windowSeconds, float glideSeconds)
        {
            int rate = sampleRate >= 1 ? sampleRate : 24000;
            channels = channelCount >= 1 ? channelCount : 1;

            float win = float.IsNaN(windowSeconds) ? 0.04f : Math.Max(0.005f, Math.Min(0.2f, windowSeconds));
            window = Math.Max(8, (int)(rate * win));

            float glide = float.IsNaN(glideSeconds) || glideSeconds < 0f ? 0f : glideSeconds;
            glideSamples = Math.Round(rate * (double)glide);   // 정수 샘플 — 0.3f 는 float 로 0.3 이 아니라 7200.0003 이 되어 끝에 닿지 않았음 (시험 제작에서 찾음)

            lines = new float[channels][];
            phases = new double[channels];

            for (int c = 0; c < channels; c++)
            {
                lines[c] = new float[window + 4];
                phases[c] = 0;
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

        /// <summary>목표 배수를 정한다 (아무 스레드 — 보통 메인). 1 이면 원래 목소리로 돌아간다. 다음 Process 부터 glideSeconds 동안 옮겨 간다</summary>
        public void SetTarget(float target)
        {
            requested = float.IsNaN(target) || float.IsInfinity(target) ? 1f : Math.Max(MinRatio, Math.Min(MaxRatio, target));
        }

        /// <summary>소리 한 덩어리를 그 자리에서 바꾸고 같은 배열을 돌려준다 (null · 빈 배열도 그대로). 새 메모리를 만들지 않는다</summary>
        public float[] Process(float[] buffer)
        {
            if (buffer == null)
                return null;

            int frames = buffer.Length / channels;

            for (int f = 0; f < frames; f++)
            {
                Advance();

                for (int c = 0; c < channels; c++)
                {
                    int i = f * channels + c;
                    buffer[i] = Sample(c, buffer[i]);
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

            for (int f = 0; f < frames; f++)
            {
                Advance();

                for (int c = 0; c < channels; c++)
                {
                    int i = f * channels + c;
                    float y = Sample(c, buffer[i] / 32768f) * 32768f;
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

        /// <summary>한 채널 한 샘플: 지연선에 쓰고, 섞는 양이 0 이면 그대로, 아니면 두 바늘 소리를 섞어 돌려준다</summary>
        private float Sample(int channel, float input)
        {
            float[] line = lines[channel];
            line[writePos] = input;

            // 바늘은 배수만큼 빨리 읽는다 = 지연이 샘플마다 (배수 − 1) 씩 줄어든다 → 위치 0 ~ 1 을 거꾸로 돈다
            double phase = phases[channel] - (ratio - 1.0) / window;
            phase -= Math.Floor(phase);
            phases[channel] = phase;

            if (wet <= 0)
                return input;

            double p2 = phase + 0.5;
            if (p2 >= 1.0)
                p2 -= 1.0;

            // sin² 두 개의 합 = 1 → 이어 붙이는 곳에서도 크기가 일정
            double g1 = Math.Sin(Math.PI * phase);
            double g2 = Math.Sin(Math.PI * p2);
            double shifted = Read(line, phase * window) * g1 * g1 + Read(line, p2 * window) * g2 * g2;

            return (float)(input + (shifted - input) * wet);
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
