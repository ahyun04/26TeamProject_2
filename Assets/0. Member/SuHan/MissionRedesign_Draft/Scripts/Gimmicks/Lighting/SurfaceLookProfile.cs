using UnityEngine;

namespace TrustNoOne.Gimmicks
{
    /// <summary>
    /// [역할] 19b 재질 표면 숫자를 한 곳에 모은 설정 파일 — 지금 느낌 (P · B · C) · 세 벌의 숫자 · 무늬 크기 · 반사 프로브.
    ///  메뉴 SuHan/Apply Surface Look To 4~12 가 4~12 에 넣고, SuHan/Surface Look/… 메뉴는 느낌만 바꿔 재질 3개에 다시 쓴다 (씬은 그대로).
    /// [이유] 팀원에게 바꿔 가며 보여 주고 (사용자 "스위칭 가능하게"), 눈으로 맞춘 숫자는 Inspector 칸에서 바꾼 뒤 메뉴를 다시 돌리면 되게 한다.
    ///  기본값은 SurfaceLookRules 상수 (시안 mock19b).
    ///  (①-2) 재질 3개를 기억하고 Inspector 에서 숫자 · 느낌을 바꾸는 순간 (OnValidate) 재질에 바로 쓴다 — Play 중에도 바로 보임.
/// [근거] 19b 명세 SB3 · SB4 · SB7 · SB9 · SB11 · SB16 ~ SB18
    /// </summary>
    [CreateAssetMenu(menuName = "SuHan/Surface Look Profile", fileName = "SurfaceLook_Facility")]
    public class SurfaceLookProfile : ScriptableObject
    {
        [Header("켜기 · 지금 느낌")]
        [Tooltip("끄고 메뉴를 다시 돌리면 바닥 · 벽 · 천장을 원래 ithappy Color 재질로 되돌리고 반사 프로브를 지운다")]
        public bool surfaceOn = true;

        [Tooltip("P 깨끗한 칠 (기본 — 참고 게임 방향) · B 조금 쓴 시설 · C 오래 쓴 시설")]
        public SurfaceLook look = SurfaceLookRules.DefaultLook;

        [Header("느낌별 숫자 (바닥 기준 — 벽 0.6배 · 천장 0.4배)")]
        [Tooltip("P 깨끗한 칠: 긁힘 · 얼룩 0 · 매끈 0.75 · 옅은 요철")]
        public SurfaceLookValues paint = SurfaceLookRules.Preset(SurfaceLook.Paint);

        [Tooltip("B 조금 쓴 시설: 잔 긁힘 · 군데군데 얼룩")]
        public SurfaceLookValues used = SurfaceLookRules.Preset(SurfaceLook.Used);

        [Tooltip("C 오래 쓴 시설: 긁힘 · 얼룩 · 요철 모두 강함")]
        public SurfaceLookValues worn = SurfaceLookRules.Preset(SurfaceLook.Worn);

        [Header("무늬 크기")]
        [Tooltip("1 m 당 무늬 반복 수 (기본 0.5 = 2 m 마다). 키우면 무늬가 잘아진다")]
        public float tiling = SurfaceLookRules.DefaultTiling;

        [Tooltip("큰 얼룩 배율 (기본 0.15). 작을수록 얼룩 덩어리가 커진다")]
        public float macroScale = SurfaceLookRules.DefaultMacroScale;

        [Header("반사 프로브 (바닥 위 격자 칸마다 하나 — 기본 끔 · SB23)")]
        [Tooltip("켜면 칸마다 프로브를 놓는다. 기본 끔 — 청록 빛 띠가 바닥에 파란 덩어리로 비치고 칸 경계가 보여서 (19d 테스트 후). 끄면 바닥 반사가 하늘 반사로 돌아감")]
        public bool reflectionProbes = SurfaceLookRules.DefaultReflectionProbes;

        [Tooltip("격자 칸 한 변 m (기본 12 — 방 하나 크기)")]
        public float probeCell = SurfaceLookRules.DefaultProbeCell;

        [Tooltip("프로브 그림 크기 (기본 128)")]
        public int probeResolution = SurfaceLookRules.DefaultProbeResolution;

        [Header("재질 (메뉴가 채움 — 위 숫자를 바꾸면 바로 이 재질에 씀)")]
        [Tooltip("바닥 재질 Surface_Floor (SuHan/Apply Surface Look To 4~12 가 채움)")]
        public Material floorMaterial;

        [Tooltip("벽 재질 Surface_Wall")]
        public Material wallMaterial;

        [Tooltip("천장 재질 Surface_Ceiling")]
        public Material ceilingMaterial;

        /// <summary>지금 느낌의 숫자 (바닥 기준)</summary>
        public SurfaceLookValues Current => look == SurfaceLook.Used ? used : (look == SurfaceLook.Worn ? worn : paint);

        // Inspector 에서 값을 바꾸는 순간 (에디터 전용 콜백 — Play 중에도 불림) 재질에 바로 쓴다 (SB16)
        private void OnValidate()
        {
            ApplyToMaterials();
        }

        /// <summary>지금 느낌 숫자를 재질 3개에 쓴다 (종류별 세기 · 바로잡기는 SurfaceLookRules). 그림은 설치 메뉴가 넣는다 (SB17)</summary>
        public void ApplyToMaterials()
        {
            Write(floorMaterial, SurfaceKind.Floor);
            Write(wallMaterial, SurfaceKind.Wall);
            Write(ceilingMaterial, SurfaceKind.Ceiling);
        }

        // 셰이더가 Lit 칸 이름을 다시 씀 (SurfaceDetail.hlsl 머리 주석 · 명세 1-3)
        private void Write(Material mat, SurfaceKind kind)
        {
            if (mat == null)
                return;
            SurfaceLookValues v = SurfaceLookRules.Resolve(Current, kind);
            float t = float.IsNaN(tiling) || tiling <= 0f ? SurfaceLookRules.DefaultTiling : tiling;
            float macro = float.IsNaN(macroScale) || macroScale <= 0f ? SurfaceLookRules.DefaultMacroScale : macroScale;
            mat.SetTextureScale("_DetailAlbedoMap", new Vector2(t, t));
            mat.SetFloat("_ClearCoatSmoothness", macro);
            mat.SetFloat("_Metallic", v.metal);
            mat.SetFloat("_Smoothness", v.smooth);
            mat.SetFloat("_DetailNormalMapScale", v.normal);
            mat.SetFloat("_DetailAlbedoMapScale", v.grime);
            mat.SetFloat("_Parallax", v.scratch);
            mat.SetFloat("_ClearCoatMask", v.rough);
            mat.SetFloat("_OcclusionStrength", v.cavity);
#if UNITY_EDITOR
            // 바꾼 숫자가 재질 파일에 저장되게 (SB18 — Play 를 끝내도 남음)
            UnityEditor.EditorUtility.SetDirty(mat);
#endif
        }
    }
}
