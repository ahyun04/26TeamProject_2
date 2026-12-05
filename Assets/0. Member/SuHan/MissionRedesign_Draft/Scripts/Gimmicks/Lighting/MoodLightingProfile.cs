using UnityEngine;

namespace TrustNoOne.Gimmicks
{
    /// <summary>
    /// [역할] 19a 분위기 조명 숫자를 한 곳에 모은 설정 파일 (천장 등 · 환경광 · 안개). 메뉴 SuHan/Apply Mood Lighting To 4~12 가
    ///  이 값을 씬에 넣는다. 후처리 값은 볼륨 프로필 MoodVolume_Facility 에 따로 있다 (Unity 볼륨 Inspector 로 Play 중에도 바로 바뀜).
    /// [이유] 눈으로 맞출 숫자를 코드가 아니라 Inspector 칸에서 바꾸고 메뉴를 다시 돌리면 되게 한다. 기본값은 MoodLightingRules 상수 (시안 A).
    ///  (19c-2) 떠다니는 먼지 칸: 켬 · 개수 · 크기 · 진하기 · 속도.
    /// [근거] 19a 명세 ML16 · ML11 · ML17 · 19c 명세 SD1 ~ SD3
    /// </summary>
    [CreateAssetMenu(menuName = "SuHan/Mood Lighting Profile", fileName = "MoodLighting_Facility")]
    public class MoodLightingProfile : ScriptableObject
    {
        [Header("천장 등 (이름이 Spot Light 로 시작하는 라이트)")]
        [Tooltip("천장 등 색. 기본 = 거의 흰색 (시안 A)")]
        public Color ceilingColor = new Color(MoodLightingRules.DefaultCeilingR, MoodLightingRules.DefaultCeilingG, MoodLightingRules.DefaultCeilingB);

        [Tooltip("천장 등 세기. 높이면 바닥이 밝아진다 (기본 14 — 날아 보이면 11 정도)")]
        public float ceilingIntensity = MoodLightingRules.DefaultCeilingIntensity;

        [Tooltip("빛이 닿는 거리 m (기본 10 — 늘리면 등끼리 겹쳐 그림자가 약해짐)")]
        public float ceilingRange = MoodLightingRules.DefaultCeilingRange;

        [Tooltip("바깥 각 ° — 빛이 퍼지는 크기 (기본 120 — 넓히면 등끼리 겹쳐 그림자가 약해짐)")]
        public float spotAngle = MoodLightingRules.DefaultSpotAngle;

        [Tooltip("안쪽 각 ° — 여기까지 가장 밝음, 바깥 각까지 서서히 어두워짐 (기본 70)")]
        public float innerSpotAngle = MoodLightingRules.DefaultInnerAngle;

        [Tooltip("그림자 진하기 0 ~ 1 (기본 0.85). Play 중에는 Hierarchy 에서 Spot Light 를 모두 골라 Light → Shadows → Strength 로 맞춰 보고 여기에 옮긴 뒤 메뉴를 다시 돌린다")]
        [Range(0f, 1f)]
        public float shadowStrength = MoodLightingRules.DefaultShadowStrength;

        [Header("환경광 (빛이 안 닿는 곳의 밝기)")]
        [Tooltip("단색 환경광. 낮출수록 등 사이가 어둡고 대비가 강해진다 (기본 밝은 회색에서 20% 낮춘 0.256 · 0.272 · 0.304)")]
        public Color ambientColor = new Color(MoodLightingRules.DefaultAmbientR, MoodLightingRules.DefaultAmbientG, MoodLightingRules.DefaultAmbientB);

        [Header("안개 (밝은 회청색 공기 — 19d 테스트 후 ML25)")]
        [Tooltip("안개 켜기 (기본 켬). Play 중에는 Lighting 창 → Environment → Other Settings → Fog 로 바로 맞춰 보고 여기에 옮긴 뒤 메뉴를 다시 돌린다")]
        public bool fog = MoodLightingRules.DefaultFogOn;

        [Tooltip("안개 색 (기본 밝은 회청색 0.55 · 0.60 · 0.66 = 8C99A8 — 어두운 색이면 먼 곳이 검게 묻힘)")]
        public Color fogColor = new Color(MoodLightingRules.DefaultFogR, MoodLightingRules.DefaultFogG, MoodLightingRules.DefaultFogB);

        [Tooltip("안개 진하기 (지수제곱, 기본 0.035 — 10 m 12% · 20 m 39% 덮음)")]
        public float fogDensity = MoodLightingRules.DefaultFogDensity;

        [Header("천장 조명판 (등 위 천장판을 빛 테두리 판으로 — ①-3)")]
        [Tooltip("켜면 등 바로 위 천장판을 끄고 같은 자리에 빛 테두리 판(Ceiling_type_A_036)을 놓는다. 끄면 원래 천장판으로 되돌린다")]
        public bool ceilingPanels = true;

        [Tooltip("조명판 테두리 빛 색 (기본 = 천장 등 색과 같은 흰빛)")]
        public Color panelGlowColor = new Color(MoodLightingRules.DefaultCeilingR, MoodLightingRules.DefaultCeilingG, MoodLightingRules.DefaultCeilingB);

        [Tooltip("조명판 빛 세기 (기본 4 — 높이면 더 번쩍임)")]
        public float panelGlowIntensity = MoodLightingRules.DefaultPanelGlow;

        [Header("떠다니는 먼지 (천장 등 아래 — 19c-2)")]
        [Tooltip("켜면 천장 등마다 아래 5 × 3 × 5 m 에 천천히 떠도는 먼지를 놓는다. 끄면 먼지 묶음을 끈다")]
        public bool dust = true;

        [Tooltip("등 하나 아래 알갱이 수 (기본 200 — 150 이면 더 은은, 300 이면 잘 보임)")]
        public int dustCount = MoodLightingRules.DefaultDustCount;

        [Tooltip("알갱이 크기 m — 작은 쪽 (기본 0.006)")]
        public float dustSizeMin = MoodLightingRules.DefaultDustSizeMin;

        [Tooltip("알갱이 크기 m — 큰 쪽 (기본 0.012)")]
        public float dustSizeMax = MoodLightingRules.DefaultDustSizeMax;

        [Tooltip("진하기 0 ~ 1 (기본 0.25 — 높이면 잘 보임)")]
        [Range(0f, 1f)]
        public float dustAlpha = MoodLightingRules.DefaultDustAlpha;

        [Tooltip("떠도는 속도 m/s (기본 0.03 — 아주 느리게)")]
        public float dustSpeed = MoodLightingRules.DefaultDustSpeed;

        [Header("회색 반사 (바닥 · 벽 광택 — 19d 테스트 후 ML24)")]
        [Tooltip("켜면 씬 반사를 내 회색 반사 그림 (위 흰빛 · 가로 회색 · 아래 어두운 회색) 으로 바꾼다. 끄면 Unity 기본 하늘 반사 1")]
        public bool grayReflection = MoodLightingRules.DefaultGrayReflection;

        [Tooltip("반사 세기 0 ~ 1 (기본 0.5). Play 중에는 Lighting 창 → Environment → Intensity Multiplier 로 바로 맞춰 보고 여기에 옮긴 뒤 메뉴를 다시 돌린다")]
        [Range(0f, 1f)]
        public float reflectionIntensity = MoodLightingRules.DefaultReflectionIntensity;

        [Header("미션 화면 안개 (19d 테스트 후 ML26)")]
        [Tooltip("켜면 미션 장치의 월드 공간 화면 (글자 · 게이지) 이 내 카메라와의 거리만큼 안개 식대로 흐려진다. UI 셰이더는 장면 안개를 받지 않아서. 끄면 메뉴가 부품을 뺀다")]
        public bool screenFog = MoodLightingRules.DefaultScreenFog;

        /// <summary>바로잡은 먼지 숫자</summary>
        public MoodDustValues DustValues =>
            MoodLightingRules.SanitizeDust(new MoodDustValues(dustCount, dustSizeMin, dustSizeMax, dustAlpha, dustSpeed));

        /// <summary>바로잡은 천장 등 숫자</summary>
        public MoodSpotValues SpotValues =>
            MoodLightingRules.Sanitize(new MoodSpotValues(ceilingIntensity, ceilingRange, spotAngle, innerSpotAngle));
    }
}
