namespace TrustNoOne.Gimmicks
{
    /// <summary>[역할] 피폭 숫자 묶음 (관리자 Inspector 칸에서 만든다). 기본값 = 기획서 3장 · 6장 표</summary>
    public struct GasExposureSettings
    {
        /// <summary>가스 속에 이만큼(초) 연속이면 피폭 1회 — 기획서 "2초 연속 노출"</summary>
        public float ExposeSeconds;

        /// <summary>직전 피폭에서 이만큼(초) 안에 다음 피폭이면 단계 +1 — 기획서 "3초 이내에 추가 노출" (GV4)</summary>
        public float StackWindowSeconds;

        /// <summary>1 · 2 · 3단계(3회 이상) 변조 시간(초) — 기획서 30 · 60 · 90</summary>
        public float Stage1Seconds;
        public float Stage2Seconds;
        public float Stage3Seconds;

        public static GasExposureSettings Default => new GasExposureSettings
        {
            ExposeSeconds = 2f,
            StackWindowSeconds = 3f,
            Stage1Seconds = 30f,
            Stage2Seconds = 60f,
            Stage3Seconds = 90f,
        };
    }

    /// <summary>[역할] 한 사람의 피폭 상태 (호스트가 들고 있는 전체 — 화면 · 목소리에 필요한 것만 관리자가 [Networked] 로 옮긴다)</summary>
    public struct GasExposure
    {
        /// <summary>0 = 변조 없음, 1 ~ 3 = 단계 (3 = "3회 이상")</summary>
        public int Stage;

        /// <summary>변조가 끝나는 시각 (Runner.SimulationTime 기준)</summary>
        public float EndTime;

        /// <summary>마지막 피폭 순간의 남은 시간 = 막대가 가득일 때의 길이(초)</summary>
        public float StageSeconds;

        /// <summary>마지막 피폭 시각 — 단계 상승 3초 판단 (GV4)</summary>
        public float LastHitTime;

        /// <summary>한 번이라도 피폭됐나 (LastHitTime 이 의미 있나)</summary>
        public bool HasHit;

        /// <summary>지금 가스 속에 연속으로 있은 시간(초) — 벗어나면 0 (GV3)</summary>
        public float InGasSeconds;

        /// <summary>피폭 횟수 (판 안에서 계속 셈) — 화면이 "바뀌었나"로 안개를 띄운다 (GV10)</summary>
        public int Hits;
    }

    /// <summary>Step 한 번의 결과 — 관리자가 로그 · [Networked] 쓰기를 고른다</summary>
    public enum GasExposureEvent
    {
        None,
        Exposed,
        Recovered,
    }

    /// <summary>
    /// [역할] 가스 피폭 → 목소리 변조의 시간 규칙 (엔진 없음 — dotnet 테스트 T59). 호스트 관리자(GasVoiceManager)가 플레이어마다 매 틱 Step 을 부른다.
    ///  - 가스 속에 ExposeSeconds(2초) 연속 → 피폭 1회, 노출 시간은 0 부터 다시 (계속 서 있으면 2초마다 다음 피폭). 벗어나면 0 (GV3)
    ///  - 직전 피폭에서 StackWindowSeconds(3초) 안이면 단계 +1 (최대 3), 아니면 다시 1단계 (GV4)
    ///  - 피폭 순간부터 그 단계 시간(30 · 60 · 90초)으로 새로 잰다. 다시 1단계인데 남은 시간이 더 길면 그대로 (GV5)
    ///  - 끝 시각이 지나면 회복 (단계 0 — GV6)
    /// [이유] 기획서 숫자 · 기획서끼리 어긋난 곳(질문 1 · 2)을 한 곳에 모아 엔진 밖에서 시험한다 (작업 규칙).
    /// [근거] 기획서 2장 · 3장 · 6장, 18a 명세 GV3 ~ GV6 · GV12 (사용자 결정 질문 2 B)
    /// </summary>
    public static class GasExposureRules
    {
        public const int MaxStage = 3;

        // 틱 시각(1/64초 등)의 작은 오차로 2초 · 3초 경계가 한 틱 밀리지 않게
        private const float Epsilon = 0.0001f;

        /// <summary>
        /// 한 틱: 회복 검사 → 노출 시간 더하기 → 2초가 차면 피폭(Expose). 피폭과 회복이 같은 틱이면 피폭을 돌려준다.
        /// now 가 NaN 이면 아무것도 하지 않는다. dt 음수 · NaN 은 0.
        /// </summary>
        public static GasExposureEvent Step(ref GasExposure state, bool inGas, float now, float dt, GasExposureSettings settings)
        {
            if (float.IsNaN(now))
                return GasExposureEvent.None;

            GasExposureEvent result = GasExposureEvent.None;

            if (state.Stage > 0 && now >= state.EndTime)
            {
                state.Stage = 0;
                state.StageSeconds = 0f;
                result = GasExposureEvent.Recovered;
            }

            if (!inGas)
            {
                state.InGasSeconds = 0f;
                return result;
            }

            state.InGasSeconds += NonNegative(dt);

            if (state.InGasSeconds < NonNegative(settings.ExposeSeconds) - Epsilon)
                return result;

            Expose(ref state, now, settings);
            return GasExposureEvent.Exposed;
        }

        /// <summary>
        /// 피폭 한 번 (Step 이 2초가 찼을 때 · 테스트 키 F1 이 직접). 노출 시간 0, 단계 정하기, 끝 시각 · 막대 길이, 횟수 +1.
        /// </summary>
        public static void Expose(ref GasExposure state, float now, GasExposureSettings settings)
        {
            if (float.IsNaN(now))
                return;

            bool stacked = state.HasHit && state.Stage > 0 && now - state.LastHitTime <= NonNegative(settings.StackWindowSeconds) + Epsilon;
            int stage = stacked ? (state.Stage < MaxStage ? state.Stage + 1 : MaxStage) : 1;
            float end = now + StageDuration(stage, settings);

            // GV5: 다시 1단계인데 남은 시간이 더 길면 그대로 (줄이지 않음)
            if (!stacked && state.Stage > 0 && state.EndTime > end)
                end = state.EndTime;

            state.Stage = stage;
            state.EndTime = end;
            state.StageSeconds = end - now;
            state.LastHitTime = now;
            state.HasHit = true;
            state.InGasSeconds = 0f;
            state.Hits++;
        }

        /// <summary>단계(1 ~ 3)의 변조 시간(초). 범위 밖은 가까운 단계, 음수 · NaN 은 0</summary>
        public static float StageDuration(int stage, GasExposureSettings settings)
        {
            float seconds = stage <= 1 ? settings.Stage1Seconds : stage == 2 ? settings.Stage2Seconds : settings.Stage3Seconds;
            return NonNegative(seconds);
        }

        /// <summary>변조 중인가</summary>
        public static bool IsActive(int stage, float endTime, float now)
        {
            return stage > 0 && now < endTime;
        }

        /// <summary>남은 변조 시간(초) — 변조가 없으면 0</summary>
        public static float Remaining(int stage, float endTime, float now)
        {
            if (stage <= 0 || float.IsNaN(now) || float.IsNaN(endTime))
                return 0f;

            float left = endTime - now;
            return left > 0f ? left : 0f;
        }

        /// <summary>막대 채움 0 ~ 1 = 남은 / 마지막 피폭 순간의 남은 (GV9)</summary>
        public static float Fraction(int stage, float endTime, float stageSeconds, float now)
        {
            if (stageSeconds <= 0f || float.IsNaN(stageSeconds))
                return 0f;

            float value = Remaining(stage, endTime, now) / stageSeconds;
            return value < 0f ? 0f : value > 1f ? 1f : value;
        }

        /// <summary>기록 지우기 (죽음 · 탈출 · 새 판 — GV8 · GV14)</summary>
        public static void Clear(ref GasExposure state)
        {
            state = default;
        }

        private static float NonNegative(float value)
        {
            return float.IsNaN(value) || value < 0f ? 0f : value;
        }
    }
}
