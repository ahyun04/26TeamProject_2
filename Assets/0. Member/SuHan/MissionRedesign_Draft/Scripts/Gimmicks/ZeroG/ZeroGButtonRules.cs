namespace TrustNoOne.Gimmicks
{
    /// <summary>
    /// [역할] 무중력 버튼 규칙 (엔진 없음 — dotnet 테스트 T62):
    ///  완료로 센 단체 미션 표시(칸마다 비트) 더하기 · 세기 · 버튼이 생길 때 · 자리 뽑기 · 무중력 길이 뽑기 · 밟음 판정 ·
    ///  같은 틱에 여럿이 밟을 때 고르기 · 디버그 한 줄.
    /// [이유] 호스트만 판정하고 결과(자리 · 밟은 사람 · 길이)를 [Networked] 로 나눈다 — 판정 규칙은 엔진 밖에서 테스트한다 (작업 규칙).
    ///  무작위 값은 밖에서 받는다 (ZeroGSchedule.Pick 과 같은 방식).
    /// [근거] 기획서 0장 "미션 2개 완료 후 4개의 버튼자리 중 1자리에 랜덤 배정" · "1-2분 사이 랜덤 시간" — 17f 명세 ZG114 · ZG115 · ZG121 ~ ZG123 · ZG129
    /// </summary>
    public static class ZeroGButtonRules
    {
        /// <summary>버튼이 생기는 단체 미션 완료 수 — 기획서 "미션 2개" · 질문 1 A 단체 미션 (ZG114)</summary>
        public const int DefaultRequiredTeamMissions = 2;

        /// <summary>무중력 길이 최소 60초 — 기획서 "1-2분" (ZG123)</summary>
        public const float DefaultMinZeroGSeconds = 60f;

        /// <summary>무중력 길이 최대 120초 — 기획서 "1-2분" (ZG123)</summary>
        public const float DefaultMaxZeroGSeconds = 120f;

        /// <summary>밟음 가로 거리 0.6 m — 버튼 그림 반지름 0.5 m + 여유 (Claude 제안 — ZG122)</summary>
        public const float DefaultPressRadius = 0.6f;

        /// <summary>밟음 높이 차 1 m — 4~12 는 한 층이라 같은 바닥이면 됨 (Claude 제안 — ZG122)</summary>
        public const float DefaultPressHeight = 1f;

        /// <summary>표시에 넣을 수 있는 칸 수 — 단체 미션 공개 배열 용량(16)과 같음</summary>
        public const int MaxSlots = 16;

        /// <summary>
        /// 칸 index 의 단체 미션이 지금 완료면 표시에 더한다. 한 번 더한 칸은 빼지 않는다 —
        /// 제한 시간 초과로 처음부터 다시 돼도 센 채 (ZG115). 범위 밖 칸은 그대로.
        /// </summary>
        public static int Latch(int mask, int index, bool completed)
        {
            if (!completed || index < 0 || index >= MaxSlots)
                return mask;

            return mask | (1 << index);
        }

        /// <summary>표시에 들어 있는 칸 수 (= 완료로 센 단체 미션 수)</summary>
        public static int Count(int mask)
        {
            int count = 0;

            for (int i = 0; i < MaxSlots; i++)
            {
                if ((mask & (1 << i)) != 0)
                    count++;
            }

            return count;
        }

        /// <summary>버튼이 생길 때인가 — 센 수가 필요한 수 이상 (필요한 수가 음수면 0 으로 — 판 시작하자마자)</summary>
        public static bool ReadyToSpawn(int completed, int required)
        {
            return completed >= (required < 0 ? 0 : required);
        }

        /// <summary>자리 뽑기: roll(0 ~ 1)로 0 ~ count−1 중 하나. 자리가 없으면 −1. NaN · 음수 → 0, 1 이상 → 마지막</summary>
        public static int PickSpot(int count, float roll)
        {
            if (count <= 0)
                return -1;

            float r = float.IsNaN(roll) || roll < 0f ? 0f : roll;
            int index = (int)(r * count);
            return index >= count ? count - 1 : index;
        }

        /// <summary>
        /// 무중력 길이 뽑기: [최소, 최대] 에서 roll 로 고르게 (ZG123). 음수 · NaN → 0, 최소가 최대보다 크면 바꿔 씀, roll 은 0 ~ 1 로 묶음.
        /// </summary>
        public static float PickZeroGSeconds(float min, float max, float roll)
        {
            float a = NonNegative(min);
            float b = NonNegative(max);

            if (a > b)
            {
                float t = a;
                a = b;
                b = t;
            }

            float r = float.IsNaN(roll) || roll < 0f ? 0f : roll > 1f ? 1f : roll;
            return a + (b - a) * r;
        }

        /// <summary>
        /// 밟음 판정: 발 위치 − 버튼 가운데 (dx, dy, dz). 가로 거리 ≤ radius 이고 높이 차 |dy| ≤ height 면 밟음 (경계 포함). NaN 은 아님 (ZG122)
        /// </summary>
        public static bool IsOnButton(float dx, float dy, float dz, float radius, float height)
        {
            if (float.IsNaN(dx) || float.IsNaN(dy) || float.IsNaN(dz) || float.IsNaN(radius) || float.IsNaN(height))
                return false;

            return dx * dx + dz * dz <= radius * radius && (dy < 0f ? -dy : dy) <= height;
        }

        /// <summary>
        /// 같은 틱에 여럿이 밟으면: 가로 거리 제곱이 작은 사람, 같으면 번호가 작은 사람 (ZG121). 아직 고른 사람이 없으면 (bestId &lt; 0) 언제나 참
        /// </summary>
        public static bool IsBetterPresser(float distanceSq, int id, float bestDistanceSq, int bestId)
        {
            if (bestId < 0)
                return true;

            if (distanceSq < bestDistanceSq)
                return true;

            return distanceSq == bestDistanceSq && id < bestId;
        }

        /// <summary>
        /// 디버그 한 줄 (ZG129). spot = 생긴 자리 (−1 = 아직), pressedBy = 밟은 사람 번호 (−1 = 아직), spotCount = 씬의 자리 수.
        /// 예) "단체 미션 1/2 · 기다림" / "자리 3 · 밟기 기다림" / "밟힘 (플레이어 2)" / "자리 없음 — 메뉴로 설치"
        /// </summary>
        public static string Describe(int completed, int required, int spot, int pressedBy, int spotCount)
        {
            if (pressedBy >= 0)
                return $"밟힘 (플레이어 {pressedBy})";

            if (spot >= 0)
                return $"자리 {spot + 1} · 밟기 기다림";

            if (spotCount <= 0)
                return "자리 없음 — 메뉴로 설치";

            return $"단체 미션 {completed}/{(required < 0 ? 0 : required)} · 기다림";
        }

        /// <summary>
        /// (17 플레이 테스트 후 ②) 남은 시간 게이지를 이 PC 에 그릴까 — 무중력 이동 단계(떠오르기 · 무중력 · 되돌기)이고 이 PC 가 버튼을 밟은 사람일 때만.
        /// 피드백 "무중력 버튼 누르면 남은 시간 … 누른 사람만 보이게" · 사용자 "A로 하자" (ZG139 — 17f ZG117 "게이지는 모두에게" 바뀜)
        /// </summary>
        public static bool ShowsGauge(bool zeroGMovementPhase, bool isPresser)
        {
            return zeroGMovementPhase && isPresser;
        }

        private static float NonNegative(float value)
        {
            return float.IsNaN(value) || value < 0f ? 0f : value;
        }
    }
}
