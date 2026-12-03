using System;
using System.Collections.Generic;

namespace TrustNoOne.Gimmicks
{
    /// <summary>바닥 · 벽 · 천장 표면 느낌 세 벌</summary>
    public enum SurfaceLook
    {
        /// <summary>P 깨끗한 칠 — 긁힘 · 얼룩 없이 반무광 칠 · 진한 모서리 그늘 · 바닥 은은한 반사 (기본)</summary>
        Paint,
        /// <summary>B 조금 쓴 시설 — 잔 긁힘 · 군데군데 얼룩</summary>
        Used,
        /// <summary>C 오래 쓴 시설 — 긁힘 · 얼룩 · 요철 모두 강함</summary>
        Worn,
    }

    /// <summary>표면 재질을 바꿀 모델 종류 (ithappy 메시 폴더로 고름)</summary>
    public enum SurfaceKind
    {
        /// <summary>바꾸지 않음</summary>
        None,
        Floor,
        Wall,
        Ceiling,
    }

    /// <summary>표면 느낌 숫자 한 벌 (바닥 기준 — 벽 · 천장은 SurfaceLookRules.Resolve 가 줄임)</summary>
    [Serializable]
    public struct SurfaceLookValues
    {
        /// <summary>금속성 0 ~ 1</summary>
        public float metal;
        /// <summary>매끈함 0 ~ 1 (높을수록 천장 빛이 바닥에 비침)</summary>
        public float smooth;
        /// <summary>미세 요철 세기 0 ~ 2</summary>
        public float normal;
        /// <summary>얼룩 세기 0 ~ 1.5</summary>
        public float grime;
        /// <summary>긁힘 세기 0 ~ 1.5</summary>
        public float scratch;
        /// <summary>자리마다 거칠기 차이 0 ~ 1</summary>
        public float rough;
        /// <summary>틈 그늘 0 ~ 1</summary>
        public float cavity;

        public SurfaceLookValues(float metal, float smooth, float normal, float grime, float scratch, float rough, float cavity)
        {
            this.metal = metal;
            this.smooth = smooth;
            this.normal = normal;
            this.grime = grime;
            this.scratch = scratch;
            this.rough = rough;
            this.cavity = cavity;
        }
    }

    /// <summary>반사 프로브 한 칸 (바닥 타일이 있는 격자 칸)</summary>
    public struct SurfaceProbeCell
    {
        /// <summary>칸 가운데 x · z (m)</summary>
        public float X, Z;
        /// <summary>칸 안 바닥 타일 수</summary>
        public int Count;

        public SurfaceProbeCell(float x, float z, int count)
        {
            X = x;
            Z = z;
            Count = count;
        }
    }

    /// <summary>
    /// [역할] 19b 재질 표면 규칙 (엔진 없음): 어떤 모델이 바닥 · 벽 · 천장인지 · 느낌 세 벌 (P · B · C) 기본 숫자 · 종류별 세기 ·
    ///  숫자 바로잡기 · 반사 프로브 격자 칸 · SSAO 경고 · 결과 한 줄. 에디터 메뉴 SurfaceLookInstaller 와 설정 파일 SurfaceLookProfile 이 같이 쓴다.
    /// [이유] 판정은 엔진 밖에서 테스트한다 (전역 규칙 8장). 시안 숫자를 한 곳에 두어 설정 · 시안 · 명세가 어긋나지 않게 한다.
    /// [근거] 19b 명세 SB3 (P · B · C 세 벌, 기본 P — 사용자 "A로 하자") · SB7 (시안 mock19b 숫자) · SB8 (종류별 세기) · SB11 (프로브 칸) · SB13 (SSAO)
    /// </summary>
    public static class SurfaceLookRules
    {
        // ── 모델 고르기 (4~12 조사: 바닥 Floor_type_A_006 · 벽 Wall_type_A_00x · 천장 Ceiling_type_A_007 / 036 — 모두 이 폴더) ──
        public const string FloorMeshFolder = "Assets/ithappy/Sci-Fi_Props/Meshes/Floor/";
        public const string WallMeshFolder = "Assets/ithappy/Sci-Fi_Props/Meshes/Wall/";
        public const string CeilingMeshFolder = "Assets/ithappy/Sci-Fi_Props/Meshes/Ceiling/";

        /// <summary>바꿀 재질 칸 이름 — ithappy 팔레트 재질 (Emission 같은 다른 칸은 그대로)</summary>
        public const string PaletteMaterialName = "Color";

        /// <summary>처음 넣을 때 느낌 (사용자 결정 A — 참고 게임 방향)</summary>
        public const SurfaceLook DefaultLook = SurfaceLook.Paint;

        // ── 무늬 크기 (시안 mock19b) ──
        /// <summary>1 m 당 무늬 반복 수 (0.5 = 2 m 마다 한 번 — 바닥 타일 4 m 의 절반)</summary>
        public const float DefaultTiling = 0.5f;
        /// <summary>큰 얼룩 배율 (무늬보다 약 6.7배 크게 반복 — 바둑판처럼 안 보이게)</summary>
        public const float DefaultMacroScale = 0.15f;

        // ── 반사 프로브 (SB11) ──
        /// <summary>
        /// (19d 테스트 후 SB23) 반사 프로브 기본 끔 — 켜면 청록 빛 띠가 바닥에 파란 덩어리로 비치고 12 m 칸 경계에서 딱 끊겨 보였다
        /// (사용자 "타일 구역이 자연스럽지가 않고 대기실은 파란색으로 띄고 있는 부분" → 끈 모습 스크린샷 → "B로 하자")
        /// </summary>
        public const bool DefaultReflectionProbes = false;
        /// <summary>격자 칸 한 변 m (바닥 타일 4 m × 3 — 방 하나 크기)</summary>
        public const float DefaultProbeCell = 12f;
        /// <summary>프로브 높이 범위 m (바닥 0 ~ 천장 약 4)</summary>
        public const float ProbeHeight = 4.5f;
        /// <summary>프로브 그림 크기 (128 — 반무광이라 작아도 충분, 시작 뒤 두 번 그림 — SB22)</summary>
        public const int DefaultProbeResolution = 128;

        // ── (19d 테스트 후 SB22) 시작 뒤 다시 찍기 ──
        // 판 시작 순간(OnAwake)에 찍힌 그림은 바닥이 파랗게 · 구역마다 어색하게 비쳤고, 측정판으로 껐다 켜서 다시 찍으면 사라졌다
        // (사용자 "2번을 껏다 키니까 증상이 사라졌네"). 그래서 코드로 찍기로 바꾸고 MoodProbeRefresh 가 아래 시점에 두 번 찍는다.
        /// <summary>첫 촬영 — 판 시작 몇 프레임 뒤 (씬이 다 켜진 뒤)</summary>
        public const int ProbeRefreshFirstFrames = 2;
        /// <summary>둘째 촬영 — 첫 촬영 몇 초 뒤 (첫 촬영으로 생긴 반사를 서로 비추게 — 반사 속 바닥이 하늘 대신 방을 비춤)</summary>
        public const float ProbeRefreshSecondSeconds = 1f;
        /// <summary>찍는 횟수</summary>
        public const int ProbeRefreshPasses = 2;

        /// <summary>다시 찍기 로그 한 줄</summary>
        public static string DescribeRefresh(int count, int pass, int passes) => $"반사 프로브 {count}개 다시 찍음 ({pass}/{passes})";

        // ── SSAO 권장 (사용자가 공유 렌더러에 넣음 — 시안 P 값) ──
        public const float RecommendedSsaoIntensity = 2.5f;
        public const float RecommendedSsaoRadius = 0.5f;
        public const float RecommendedSsaoDirect = 0.25f;
        /// <summary>
        /// (19c 테스트 후 SC15) SSAO 방식 권장 — Interleaved Gradient (URP AOMethodOptions 1). Blue Noise (0) 는 노이즈 그림을 매 프레임 바꿔서
        /// (URP ScreenSpaceAmbientOcclusionPass — TAA 로 섞을 것을 전제) 안티에일리어싱이 없는 우리 화면에서 그늘이 자글거림 (사용자 영상 · 진단 2번)
        /// </summary>
        public const int RecommendedSsaoMethod = 1;
        /// <summary>(SC15) SSAO 샘플 권장 — High (URP AOSampleOption 0 = 12개 · 1 Medium 8개 · 2 Low 4개) — 세기 2.5 에서 얼룩이 덜 남게</summary>
        public const int RecommendedSsaoSamples = 0;

        /// <summary>느낌별 기본 숫자 (시안 mock19b — P 는 mock19b_paint, B · C 는 mock19b_surface). P 매끈함 0.75 는 체크리스트에서 사용자가 맞춘 값 (SB20 — 시안 0.6)</summary>
        public static SurfaceLookValues Preset(SurfaceLook look)
        {
            switch (look)
            {
                case SurfaceLook.Used:
                    return new SurfaceLookValues(0.2f, 0.5f, 0.8f, 0.45f, 0.55f, 0.5f, 0.6f);
                case SurfaceLook.Worn:
                    return new SurfaceLookValues(0.3f, 0.45f, 1.3f, 0.9f, 1.0f, 0.7f, 0.8f);
                default:
                    return new SurfaceLookValues(0f, 0.75f, 0.12f, 0f, 0f, 0.25f, 0.3f);
            }
        }

        /// <summary>메뉴 · 로그에 쓰는 느낌 이름</summary>
        public static string LookName(SurfaceLook look)
        {
            switch (look)
            {
                case SurfaceLook.Used: return "B 조금 쓴 시설";
                case SurfaceLook.Worn: return "C 오래 쓴 시설";
                default: return "P 깨끗한 칠";
            }
        }

        /// <summary>메시 에셋 경로로 종류를 고른다 (폴더 머리 — 대소문자 구분). 빈 경로 · 다른 폴더 → None</summary>
        public static SurfaceKind ClassifyMesh(string meshAssetPath)
        {
            if (string.IsNullOrEmpty(meshAssetPath))
                return SurfaceKind.None;
            if (meshAssetPath.StartsWith(FloorMeshFolder, StringComparison.Ordinal))
                return SurfaceKind.Floor;
            if (meshAssetPath.StartsWith(WallMeshFolder, StringComparison.Ordinal))
                return SurfaceKind.Wall;
            if (meshAssetPath.StartsWith(CeilingMeshFolder, StringComparison.Ordinal))
                return SurfaceKind.Ceiling;
            return SurfaceKind.None;
        }

        /// <summary>종류별 세기 — 바닥 1 · 벽 0.6 · 천장 0.4 (사람 손발이 닿는 순서 — SB8)</summary>
        public static float KindStrength(SurfaceKind kind)
        {
            switch (kind)
            {
                case SurfaceKind.Floor: return 1f;
                case SurfaceKind.Wall: return 0.6f;
                case SurfaceKind.Ceiling: return 0.4f;
                default: return 0f;
            }
        }

        /// <summary>종류별 매끈함 더하기 — 바닥 0 · 벽 −0.05 · 천장 −0.1 (위로 갈수록 덜 번쩍이게)</summary>
        public static float KindSmoothOffset(SurfaceKind kind)
        {
            switch (kind)
            {
                case SurfaceKind.Wall: return -0.05f;
                case SurfaceKind.Ceiling: return -0.1f;
                default: return 0f;
            }
        }

        /// <summary>
        /// 바닥 기준 숫자를 종류에 맞춰 재질에 넣을 값으로: 금속성 · 요철 · 얼룩 · 긁힘은 종류 세기를 곱하고, 매끈함은 더하기 뒤 0 ~ 1,
        /// 거칠기 차이 · 틈 그늘은 그대로 0 ~ 1. 음수 · NaN → 0, 위 범위를 넘으면 자름 (요철 2 · 얼룩 · 긁힘 1.5 · 나머지 1)
        /// </summary>
        public static SurfaceLookValues Resolve(SurfaceLookValues v, SurfaceKind kind)
        {
            float k = KindStrength(kind);
            return new SurfaceLookValues(
                Clamp(v.metal * k, 1f),
                Clamp(Fix(v.smooth) + KindSmoothOffset(kind), 1f),
                Clamp(v.normal * k, 2f),
                Clamp(v.grime * k, 1.5f),
                Clamp(v.scratch * k, 1.5f),
                Clamp(v.rough, 1f),
                Clamp(v.cavity, 1f));
        }

        private static float Fix(float x) => float.IsNaN(x) ? 0f : x;

        private static float Clamp(float x, float max)
        {
            x = Fix(x);
            return x < 0f ? 0f : (x > max ? max : x);
        }

        /// <summary>
        /// 바닥 타일 가운데들을 한 변 cell m 격자로 묶어 프로브 칸 목록을 만든다 (칸 가운데 = 칸 경계 + cell/2). NaN 좌표 · cell ≤ 0 은 뺌.
        /// 순서는 x 다음 z 오름차순 (다시 돌려도 같은 이름 순서)
        /// </summary>
        public static List<SurfaceProbeCell> ProbeCells(IList<float> xs, IList<float> zs, float cell)
        {
            var result = new List<SurfaceProbeCell>();
            if (xs == null || zs == null || float.IsNaN(cell) || cell <= 0f)
                return result;

            var counts = new SortedDictionary<(int, int), int>();
            int n = Math.Min(xs.Count, zs.Count);
            for (int i = 0; i < n; i++)
            {
                if (float.IsNaN(xs[i]) || float.IsNaN(zs[i]))
                    continue;
                var key = ((int)Math.Floor(xs[i] / cell), (int)Math.Floor(zs[i] / cell));
                counts.TryGetValue(key, out int c);
                counts[key] = c + 1;
            }

            foreach (var pair in counts)
                result.Add(new SurfaceProbeCell((pair.Key.Item1 + 0.5f) * cell, (pair.Key.Item2 + 0.5f) * cell, pair.Value));
            return result;
        }

        /// <summary>공유 렌더러에 SSAO 가 없으면 넣을 값을 알려 주는 경고 (바꾸지 않음 — SB13). 있으면 빈 목록</summary>
        public static List<string> CheckSsao(bool hasActiveSsao)
        {
            var warnings = new List<string>();
            if (!hasActiveSsao)
                warnings.Add($"렌더러에 SSAO 가 없어 모서리 그늘이 약합니다 — Assets/URP_Asset_Renderer → Add Renderer Feature → Screen Space Ambient Occlusion · "
                             + $"Intensity {RecommendedSsaoIntensity} · Radius {RecommendedSsaoRadius} · Direct Lighting Strength {RecommendedSsaoDirect} · Method Interleaved Gradient · Samples High");
            return warnings;
        }

        /// <summary>
        /// (SC15) 있는 SSAO 의 방식 경고 (바꾸지 않음): Method 가 Interleaved Gradient 가 아니면 · Samples 가 High 가 아니면 넣을 값 안내.
        /// 칸을 못 읽었으면 (음수) 그 사실만. 맞으면 빈 목록
        /// </summary>
        public static List<string> CheckSsaoNoise(int method, int samples)
        {
            var warnings = new List<string>();
            if (method < 0 || samples < 0)
            {
                warnings.Add("SSAO Method · Samples 칸을 읽지 못했습니다 (URP 버전이 바뀌었는지 확인)");
                return warnings;
            }
            if (method != RecommendedSsaoMethod)
                warnings.Add("SSAO Method 가 Blue Noise 라 그늘 점무늬가 매 프레임 바뀌어 화면이 자글거립니다 (안티에일리어싱 없음) — Assets/URP_Asset_Renderer → Screen Space Ambient Occlusion → Method → Interleaved Gradient");
            if (samples != RecommendedSsaoSamples)
                warnings.Add("SSAO Samples 가 High 가 아니라 그늘에 얼룩이 남습니다 — Assets/URP_Asset_Renderer → Screen Space Ambient Occlusion → Samples → High");
            return warnings;
        }

        /// <summary>메뉴 결과 한 줄 (끔이면 되돌린 수)</summary>
        public static string Describe(bool on, SurfaceLook look, int floor, int wall, int ceiling, int probes, int ssaoWarnings)
        {
            string ssao = ssaoWarnings == 0 ? "SSAO 있음" : $"SSAO 경고 {ssaoWarnings}개 (위 로그)"; // (SC15) 방식 경고도 있어 "없음" 대신 경고 수
            if (!on)
                return $"재질 표면 끔: 원래 재질로 되돌림 바닥 {floor} · 벽 {wall} · 천장 {ceiling} · 반사 프로브 지움 · {ssao}";
            return $"재질 표면 {LookName(look)}: 바닥 {floor} · 벽 {wall} · 천장 {ceiling} · 반사 프로브 {probes}개 · {ssao}";
        }
    }
}
