using System;
using System.Collections.Generic;

namespace TrustNoOne.Gimmicks
{
    /// <summary>씬의 라이트를 분위기 메뉴가 어떻게 다룰지</summary>
    public enum MoodLightRole
    {
        /// <summary>천장 등 — 아래로 비추는 스포트로 바꾼다</summary>
        Ceiling,
        /// <summary>그대로 둔다 (빨간 표시등 · 해 빛 등)</summary>
        Keep,
    }

    /// <summary>(19c-2) 먼지 묶음 하나에 넣을 숫자 (엔진 없는 묶음 — 바로잡기 · 테스트용)</summary>
    public struct MoodDustValues
    {
        public int Count;
        public float SizeMin;
        public float SizeMax;
        public float Alpha;
        public float Speed;

        public MoodDustValues(int count, float sizeMin, float sizeMax, float alpha, float speed)
        {
            Count = count;
            SizeMin = sizeMin;
            SizeMax = sizeMax;
            Alpha = alpha;
            Speed = speed;
        }
    }

    /// <summary>천장 등 한 개에 넣을 숫자 (엔진 없는 묶음 — 바로잡기 · 테스트용)</summary>
    public struct MoodSpotValues
    {
        public float Intensity;
        public float Range;
        public float SpotAngle;
        public float InnerAngle;

        public MoodSpotValues(float intensity, float range, float spotAngle, float innerAngle)
        {
            Intensity = intensity;
            Range = range;
            SpotAngle = spotAngle;
            InnerAngle = innerAngle;
        }
    }

    /// <summary>
    /// [역할] 19a 분위기 조명 규칙 (엔진 없음): 어떤 라이트가 천장 등인지 고르기 · 숫자 바로잡기 · URP 공유 설정 경고 문장 · 결과 한 줄 ·
    ///  밝고 또렷한 시설 기본값 상수 (①-2 — 처음 B 봉쇄된 시설에서 바뀜). 에디터 메뉴 MoodLightingInstaller 와 설정 파일 MoodLightingProfile 이 같이 쓴다.
    /// [이유] 판정은 엔진 밖에서 테스트한다 (전역 규칙 8장). 기본값을 한 곳에 두어 설정 파일 · 시안 · 명세 숫자가 어긋나지 않게 한다.
    ///  (①-3) 천장 조명판: 등 위 천장판 고르기 · 조명판 이름 · 결과 한 줄.
    ///  (19c-2) 떠다니는 먼지: 이름 · 기본값 · 바로잡기 · 나오는 빠르기 · 점 그림 · 결과 한 줄 (19c 명세 SD1 ~ SD10).
    /// [근거] 19a 명세 ML15 (A 밝고 또렷한 시설 — "공포 게임이 아님") · ML7 (이름으로 천장 등) · ML16 (시안 A 값) · ML12 (URP 는 읽기만 · 경고) · ML18 ~ ML22 (조명판)
    /// </summary>
    public static class MoodLightingRules
    {
        /// <summary>천장 등 이름 머리 — 4~12 의 천장 등 21개 이름이 "Spot Light (n)" (종류는 Point 였음 — 명세 0)</summary>
        public const string CeilingLightPrefix = "Spot Light";

        /// <summary>(19d) 대기실 StandBy 의 천장 등 이름 머리 — 방의 천장 등 자리 4곳이 "Point Light (8) ~ (11)" (19d 명세 SM4)</summary>
        public const string StandByLightPrefix = "Point Light";

        // ── A 밝고 또렷한 시설 기본값 (시안 mock19a2_facility — ML16) ──
        /// <summary>천장 등 색 — 거의 흰색 (형광등 같은 깨끗한 빛)</summary>
        public const float DefaultCeilingR = 0.95f, DefaultCeilingG = 0.97f, DefaultCeilingB = 1f;
        /// <summary>천장 등 세기 (바닥이 고르게 밝은 값 — 날아 보이면 Play 중 낮춰 봄)</summary>
        public const float DefaultCeilingIntensity = 14f;
        /// <summary>
        /// 천장 등 범위 (m) — 10 (19c 테스트 후 ML23 · 그림자 시안 mock19c3 ③). 처음 18 은 등 21개가 바닥 한 곳에 평균 8개씩 겹쳐
        /// 한 등의 그림자를 옆 등이 채워 그림자가 약했음 ("그림자가 아직 너무 약한거같아서")
        /// </summary>
        public const float DefaultCeilingRange = 10f;
        /// <summary>바깥 각 (°) — 120 (ML23, 처음 160 — 넓게 퍼져 겹침이 컸음)</summary>
        public const float DefaultSpotAngle = 120f;
        /// <summary>안쪽 각 (°) — 여기까지는 가장 밝음. 70 (ML23, 처음 100)</summary>
        public const float DefaultInnerAngle = 70f;
        /// <summary>
        /// 그림자 진하기 — 0.85 (19d 테스트 후 ML27). 처음 0.8 (ML16 — 등이 넓게 겹쳐 그림자가 약했음) → 1 (ML23 — 각 · 범위도 줄임)
        /// → 플레이 테스트 "그림자가 조금 진하다" → 각 · 범위 · 환경광은 그대로 두고 진하기만 조금 낮춤 (사용자 "A로 하자")
        /// </summary>
        public const float DefaultShadowStrength = 0.85f;
        /// <summary>환경광 — 밝은 회색에서 20% 낮춤 (ML23, 처음 0.32 · 0.34 · 0.38 — 그림자 속이 너무 밝았음)</summary>
        public const float DefaultAmbientR = 0.256f, DefaultAmbientG = 0.272f, DefaultAmbientB = 0.304f;
        /// <summary>
        /// 안개 — (19d 테스트 후 ML25) 기본 켬 · 밝은 회청색 공기. 처음 값 (끔 · 0.025 · 거의 검은 남색 0.02 · 0.035 · 0.05) 은
        /// 방 안 10 m 에서 6% 만 덮고 색이 어두워 보이지 않았다. 0.035 지수제곱 = 10 m 12% · 20 m 39% · 30 m 67% 덮음
        /// (사용자 "추가로 fog도 넣어달라고 했는데" → 질문 → "B로 하자"). 색은 환경광 · 회색 반사 가로 색 (0.55) 근처 — 밝은 시설
        /// </summary>
        public const bool DefaultFogOn = true;
        public const float DefaultFogDensity = 0.035f;
        public const float DefaultFogR = 0.55f, DefaultFogG = 0.60f, DefaultFogB = 0.66f;

        // ── URP 권장 (명세 1-3 — 사용자가 넣는 공유 값) ──
        /// <summary>물체당 추가 라이트 (Forward 최대 8 — 넓은 바닥이 등 4개 넘게 받을 때 빛이 빠지지 않게)</summary>
        public const int RecommendedPerObjectLimit = 8;
        /// <summary>추가 라이트 그림자 아틀라스 (천장 등 21개)</summary>
        public const int RecommendedShadowAtlas = 4096;

        /// <summary>이름으로 천장 등인지 고른다 (종류 상관없이 — ML7). 빈 이름은 그대로 둠</summary>
        public static MoodLightRole Classify(string objectName) => Classify(objectName, CeilingLightPrefix);

        /// <summary>(19d 테스트 후 SM10) 어느 씬이든 천장 등 이름인가 — 4~12 "Spot Light" · StandBy "Point Light" (측정판 그림자 끄기가 씀)</summary>
        public static bool IsCeilingInAnyScene(string objectName) =>
            Classify(objectName, CeilingLightPrefix) == MoodLightRole.Ceiling || Classify(objectName, StandByLightPrefix) == MoodLightRole.Ceiling;

        /// <summary>
        /// (19d) 이름 머리를 받아 고른다 — 씬마다 천장 등 이름이 달라서 (4~12 "Spot Light" · StandBy "Point Light" — SM3 · SM4).
        /// 빈 이름 · 빈 머리는 그대로 (빈 머리로 모든 라이트를 천장 등으로 고르지 않게)
        /// </summary>
        public static MoodLightRole Classify(string objectName, string ceilingPrefix)
        {
            if (string.IsNullOrEmpty(objectName) || string.IsNullOrEmpty(ceilingPrefix))
                return MoodLightRole.Keep;
            return objectName.StartsWith(ceilingPrefix, StringComparison.Ordinal) ? MoodLightRole.Ceiling : MoodLightRole.Keep;
        }

        /// <summary>
        /// Inspector 에서 잘못 넣은 숫자를 바로잡는다: 세기 음수 · NaN → 0, 범위 0.1 m 이상, 바깥 각 1 ~ 179° (NaN → 기본 150),
        /// 안쪽 각 0 ~ 바깥 각 (NaN → 0). (①-2) 바깥 각 NaN 은 기본 바깥 각 상수 (지금 160)
        /// </summary>
        public static MoodSpotValues Sanitize(MoodSpotValues v)
        {
            float intensity = float.IsNaN(v.Intensity) || v.Intensity < 0f ? 0f : v.Intensity;
            float range = float.IsNaN(v.Range) || v.Range < 0.1f ? 0.1f : v.Range;
            float spot = float.IsNaN(v.SpotAngle) ? DefaultSpotAngle : Math.Min(179f, Math.Max(1f, v.SpotAngle));
            float inner = float.IsNaN(v.InnerAngle) ? 0f : Math.Min(spot, Math.Max(0f, v.InnerAngle));
            return new MoodSpotValues(intensity, range, spot, inner);
        }

        /// <summary>URP 공유 설정을 읽은 값으로 경고 문장을 만든다 (바꾸지 않음 — ML12). 문제가 없으면 빈 목록</summary>
        public static List<string> CheckUrp(bool additionalLightShadows, int perObjectLimit, int shadowAtlas)
        {
            var warnings = new List<string>();
            if (!additionalLightShadows)
                warnings.Add("URP 추가 라이트 그림자가 꺼져 있어 천장 등 그림자가 보이지 않습니다 — URP_Asset → Lighting → Additional Lights → Cast Shadows 켬");
            if (perObjectLimit < RecommendedPerObjectLimit)
                warnings.Add($"URP 물체당 추가 라이트가 {perObjectLimit}개 — {RecommendedPerObjectLimit} 로 올리면 넓은 바닥에서 빛이 덜 빠집니다 (Per Object Limit)");
            if (shadowAtlas < RecommendedShadowAtlas)
                warnings.Add($"URP 추가 라이트 그림자 아틀라스가 {shadowAtlas} — {RecommendedShadowAtlas} 권장 (천장 등 그림자가 흐려짐 · Shadow Atlas Resolution)");
            return warnings;
        }

        // ── ①-3 천장 조명판 (ML18 ~ ML22) ──
        /// <summary>조명판으로 쓸 ithappy 천장 프리팹 이름 — 네모 빛 테두리 (시안 mock19_fixtures A)</summary>
        public const string PanelPrefabName = "Ceiling_type_A_036";
        /// <summary>조명판 빛 세기 (흰빛 × 이 값 — Bloom 문턱 1 을 넘어 은은히 번짐)</summary>
        public const float DefaultPanelGlow = 4f;
        /// <summary>조명판 오브젝트 이름 머리 (뒤에 천장 등 이름)</summary>
        public const string PanelNamePrefix = "조명판 — ";

        /// <summary>천장 등 이름으로 내 조명판 이름 (다시 돌리면 이 이름으로 찾음)</summary>
        public static string PanelName(string lightName) => PanelNamePrefix + (lightName ?? "");

        /// <summary>
        /// 천장판이 등 바로 위인가: 등의 가로 · 세로가 판의 범위 안 (경계 포함)이고 판 가운데 높이가 등보다 높을 때. NaN 이 하나라도 있으면 아님.
        /// 여러 판이 맞으면 가장 낮은 판을 고른다 (설치 코드).
        /// </summary>
        public static bool IsTileAbove(float lightX, float lightY, float lightZ, float minX, float maxX, float minZ, float maxZ, float tileCenterY)
        {
            if (float.IsNaN(lightX) || float.IsNaN(lightY) || float.IsNaN(lightZ) || float.IsNaN(minX) || float.IsNaN(maxX)
                || float.IsNaN(minZ) || float.IsNaN(maxZ) || float.IsNaN(tileCenterY))
                return false;
            return lightX >= minX && lightX <= maxX && lightZ >= minZ && lightZ <= maxZ && tileCenterY > lightY;
        }

        /// <summary>조명판 결과 한 줄</summary>
        public static string DescribePanels(bool on, int placed, int missing)
        {
            if (!on)
                return "천장 조명판 끔 (원래 천장판 켬)";
            return missing == 0 ? $"천장 조명판 {placed}개" : $"천장 조명판 {placed}개 · 위 천장판 못 찾음 {missing}개 (위 로그)";
        }

        // ── 19c-2 떠다니는 먼지 (SD1 ~ SD10) ──
        /// <summary>등 하나 아래 먼지 알갱이 수 — A 은은 150 과 B 잘 보임 300 사이 (사용자 "a~b사이" · 시안 mock19c2b)</summary>
        public const int DefaultDustCount = 200;
        /// <summary>알갱이 크기 m (0.6 ~ 1.2 cm — 사용자가 Play 에서 맞춘 값 SD11, 처음 시안 1.8 ~ 3.5 cm 는 "너무 잘보이는데")</summary>
        public const float DefaultDustSizeMin = 0.006f, DefaultDustSizeMax = 0.012f;
        /// <summary>진하기 (0.25 — "완전 은은하게" 맞춘 값 SD11, 처음 0.65)</summary>
        public const float DefaultDustAlpha = 0.25f;
        /// <summary>떠도는 속도 m/s (0.03 — 아주 느리게, SD11 · 처음 0.05)</summary>
        public const float DefaultDustSpeed = 0.03f;
        /// <summary>먼지가 떠 있는 상자 (가로 · 높이 · 세로 m) — 천장 등 아래, 등끼리 간격 약 6 ~ 8 m 와 겹치지 않을 만큼</summary>
        public const float DustBoxX = 5f, DustBoxY = 3f, DustBoxZ = 5f;
        /// <summary>상자 가운데 높이 m (바닥 0.1 ~ 3.1 — 천장 4 m 아래)</summary>
        public const float DustCenterY = 1.6f;
        /// <summary>알갱이 수명 초 (나타났다 사라지는 사이 — 평균 11초)</summary>
        public const float DustLifeMin = 8f, DustLifeMax = 14f;
        /// <summary>먼지 묶음 무작위 씨앗 시작 (다시 돌려도 같은 움직임 — 등 순서대로 +1)</summary>
        public const int DustSeedBase = 19200;
        /// <summary>개수 최대 (Inspector 실수로 너무 많이 넣는 것 막기)</summary>
        public const int MaxDustCount = 1000;
        /// <summary>부드러운 점 그림 크기 (픽셀)</summary>
        public const int DustTextureSize = 32;
        /// <summary>먼지 묶음 이름 머리 (뒤에 천장 등 이름)</summary>
        public const string DustNamePrefix = "먼지 — ";

        /// <summary>천장 등 이름으로 먼지 묶음 이름 (다시 돌리면 이 이름으로 찾음)</summary>
        public static string DustName(string lightName) => DustNamePrefix + (lightName ?? "");

        /// <summary>Inspector 숫자 바로잡기: 개수 0 ~ 1000 · 크기 0.001 m 이상 (NaN → 기본) · 큰 쪽 ≥ 작은 쪽 · 진하기 0 ~ 1 (NaN → 기본) · 속도 음수 · NaN → 0</summary>
        public static MoodDustValues SanitizeDust(MoodDustValues v)
        {
            int count = Math.Min(MaxDustCount, Math.Max(0, v.Count));
            float min = float.IsNaN(v.SizeMin) ? DefaultDustSizeMin : Math.Max(0.001f, v.SizeMin);
            float max = float.IsNaN(v.SizeMax) ? DefaultDustSizeMax : Math.Max(0.001f, v.SizeMax);
            if (max < min)
                max = min;
            float alpha = float.IsNaN(v.Alpha) ? DefaultDustAlpha : Math.Min(1f, Math.Max(0f, v.Alpha));
            float speed = float.IsNaN(v.Speed) || v.Speed < 0f ? 0f : v.Speed;
            return new MoodDustValues(count, min, max, alpha, speed);
        }

        /// <summary>초당 나오는 알갱이 = 개수 ÷ 평균 수명 → 늘 개수만큼 떠 있음. 0 이하면 0</summary>
        public static float DustRate(int count) => count <= 0 ? 0f : count / ((DustLifeMin + DustLifeMax) * 0.5f);

        /// <summary>부드러운 점 그림 한 픽셀의 진하기: 가운데에서 거리 ÷ 반지름 d → (1 − d)² (가장자리 0). 크기 2 미만이면 0</summary>
        public static float DotAlpha(int x, int y, int size)
        {
            if (size < 2)
                return 0f;
            float c = (size - 1) * 0.5f;
            float dx = x - c, dy = y - c;
            float d = (float)Math.Sqrt(dx * dx + dy * dy) / c;
            float a = Math.Max(0f, 1f - d);
            return a * a;
        }

        /// <summary>먼지 결과 한 줄 (SD6)</summary>
        public static string DescribeDust(bool on, int groups) => on ? $"먼지 {groups}묶음" : "먼지 끔";

        // ── (19d 테스트 후 ML24) 회색 반사 — 반사 프로브 (19b) 를 뺀 뒤 바닥 · 벽 광택을 돌려주는 씬 반사 하나 ──
        // 프로브는 청록 빛 띠를 그대로 비춰 바닥에 파란 덩어리 · 칸 경계가 생겼다 (SB23). 색 없는 회색 위 · 아래 차이만 둔다
        /// <summary>회색 반사 켬 (기본) — 끄면 Unity 기본 하늘 반사 1 로 돌림</summary>
        public const bool DefaultGrayReflection = true;
        /// <summary>반사 세기 0 ~ 1 (기본 0.5 — Play 중 Lighting 창 Intensity Multiplier 로 맞춰 봄)</summary>
        public const float DefaultReflectionIntensity = 0.5f;
        /// <summary>위쪽 색 — 천장 등처럼 밝은 흰빛 (천장 등 색 0.95 · 0.97 · 1 보다 조금 낮게)</summary>
        public const float ReflectionTopR = 0.85f, ReflectionTopG = 0.87f, ReflectionTopB = 0.90f;
        /// <summary>가로 방향 색 — 벽 같은 회색</summary>
        public const float ReflectionHorizonR = 0.55f, ReflectionHorizonG = 0.56f, ReflectionHorizonB = 0.58f;
        /// <summary>아래쪽 색 — 바닥 같은 어두운 회색</summary>
        public const float ReflectionBottomR = 0.30f, ReflectionBottomG = 0.30f, ReflectionBottomB = 0.32f;
        /// <summary>큐브맵 한 면 크기 (부드러운 차이뿐이라 작아도 됨)</summary>
        public const int ReflectionCubeSize = 64;

        /// <summary>방향 높이 y (−1 아래 ~ 1 위) 의 반사 색: 가로 → 위 / 가로 → 아래 사이를 곧게 섞음. 범위 밖은 끝 색 · NaN 은 가로 색</summary>
        public static void ReflectionColor(float y, out float r, out float g, out float b)
        {
            if (float.IsNaN(y))
                y = 0f;
            y = Math.Max(-1f, Math.Min(1f, y));
            float t = Math.Abs(y);
            if (y >= 0f)
            {
                r = ReflectionHorizonR + (ReflectionTopR - ReflectionHorizonR) * t;
                g = ReflectionHorizonG + (ReflectionTopG - ReflectionHorizonG) * t;
                b = ReflectionHorizonB + (ReflectionTopB - ReflectionHorizonB) * t;
            }
            else
            {
                r = ReflectionHorizonR + (ReflectionBottomR - ReflectionHorizonR) * t;
                g = ReflectionHorizonG + (ReflectionBottomG - ReflectionHorizonG) * t;
                b = ReflectionHorizonB + (ReflectionBottomB - ReflectionHorizonB) * t;
            }
        }

        /// <summary>
        /// 큐브맵 면 (0 +X · 1 −X · 2 +Y · 3 −Y · 4 +Z · 5 −Z — Unity CubemapFace 순서) 의 칸 (x, row) 이 가리키는 방향의 높이 y (−1 ~ 1).
        /// row 0 = 면의 위쪽 줄 (Unity 큐브맵 면은 위에서 아래로 줄을 담음). 없는 면 · 크기 0 은 0
        /// </summary>
        public static float ReflectionFaceY(int face, int x, int row, int size)
        {
            if (size <= 0 || face < 0 || face > 5)
                return 0f;
            float u = (x + 0.5f) / size * 2f - 1f;
            float v = (row + 0.5f) / size * 2f - 1f;
            float len = (float)Math.Sqrt(1f + u * u + v * v);
            if (face == 2)
                return 1f / len;
            if (face == 3)
                return -1f / len;
            return -v / len; // 옆면: 위쪽 줄일수록 위를 가리킴
        }

        /// <summary>반사 세기 바로잡기: 0 ~ 1 · NaN → 0</summary>
        public static float SanitizeReflectionIntensity(float v) => float.IsNaN(v) ? 0f : Math.Max(0f, Math.Min(1f, v));

        // ── (19d 테스트 후 ML26) 미션 화면 안개 — 월드 공간 UI (Canvas · 글자) 는 셰이더가 장면 안개를 계산하지 않아 멀리서도 또렷했다 ──
        /// <summary>미션 화면 안개 켬 (기본)</summary>
        public const bool DefaultScreenFog = true;
        /// <summary>미션 화면을 다시 찾는 간격 (초) — 판 중에 생기는 장치도 잡게</summary>
        public const float ScreenFogRescanSeconds = 2f;

        /// <summary>
        /// 거리 distance (m) 에서 안개가 덮는 양 0 ~ 1 — Unity 안개 식과 같음. fogMode = UnityEngine.FogMode 값
        /// (1 선형: (거리 - 시작) / (끝 - 시작) · 2 지수: 1 - e^-(진하기·거리) · 3 지수제곱: 1 - e^-(진하기·거리)²). 모르는 방식 · NaN · 음수 → 0
        /// </summary>
        public static float FogAmount(int fogMode, float density, float start, float end, float distance)
        {
            if (float.IsNaN(distance) || distance <= 0f)
                return 0f;
            float amount;
            switch (fogMode)
            {
                case 1:
                    if (float.IsNaN(start) || float.IsNaN(end) || end <= start)
                        return 0f;
                    amount = (distance - start) / (end - start);
                    break;
                case 2:
                    if (float.IsNaN(density) || density <= 0f)
                        return 0f;
                    amount = 1f - (float)Math.Exp(-density * distance);
                    break;
                case 3:
                    if (float.IsNaN(density) || density <= 0f)
                        return 0f;
                    float k = density * distance;
                    amount = 1f - (float)Math.Exp(-k * k);
                    break;
                default:
                    return 0f;
            }
            return Math.Max(0f, Math.Min(1f, amount));
        }

        /// <summary>화면 투명도 = 1 - 안개 양 (화면이 안개 낀 기계 쪽으로 사라짐). NaN → 1 (또렷하게)</summary>
        public static float ScreenFogAlpha(float fogAmount) =>
            float.IsNaN(fogAmount) ? 1f : Math.Max(0f, Math.Min(1f, 1f - fogAmount));

        /// <summary>미션 화면 안개 결과 한 줄</summary>
        public static string DescribeScreenFog(bool on) => on ? "미션 화면 안개" : "미션 화면 안개 끔";

        /// <summary>회색 반사 결과 한 줄</summary>
        public static string DescribeReflection(bool on, float intensity) =>
            on ? $"회색 반사 {intensity.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)}" : "회색 반사 끔 (하늘 반사 1)";

        /// <summary>메뉴 결과 한 줄</summary>
        public static string Describe(int ceilingChanged, int otherKept, int urpWarnings)
        {
            string urp = urpWarnings == 0 ? "URP 설정 맞음" : $"URP 경고 {urpWarnings}개 (위 로그)";
            return $"분위기 조명: 천장 등 {ceilingChanged}개 바꿈 · 다른 라이트 {otherKept}개 그대로 · 환경광 · 안개 · 후처리 볼륨 · {urp}";
        }
    }
}
