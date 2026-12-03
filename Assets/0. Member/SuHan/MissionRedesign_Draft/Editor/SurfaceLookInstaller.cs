using System.Collections.Generic;
using System.Linq;
using TrustNoOne.Gimmicks;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// [역할 · 에디터 전용] 19b 재질 표면을 열린 씬에 넣는다 (메뉴 SuHan/Apply Surface Look To 4~12 가 부름), 그리고 느낌만 바꾼다 (SuHan/Surface Look/…).
///  1) 설정 파일 SurfaceLook_Facility 를 내 Data/Lighting 에 만든다 (없을 때만 — 있으면 Inspector 값 그대로)
///  2) 무늬 그림 2장 (Textures/Surface) 가져오기 설정을 맞추고, 재질 3개 (바닥 · 벽 · 천장, 셰이더 SuHan/SurfaceDetail) 를 만들거나 숫자를 다시 쓴다
///  3) ithappy 바닥 · 벽 · 천장 메시 (폴더로 고름) 의 "Color" 칸만 내 재질로 바꾼다 — 다른 칸(빛 테두리 등)과 다른 모델은 그대로
///  4) 내 루트 아래 반사 프로브 묶음: 바닥 타일을 12 m 격자로 묶어 칸마다 실시간 프로브 하나 (굽기 파일 없음).
///     (19d 테스트 후 SB22) 프로브는 코드로 찍기 — 묶음에 붙인 MoodProbeRefresh 가 판 시작 2 프레임 뒤 · 1초 뒤 두 번 찍는다
///  5) 공유 렌더러의 SSAO 를 읽기만 해서 없으면 넣을 값을 경고. (19c SC15) 있으면 Method · Samples 도 읽어 자글거리는 값이면 경고
///  설정 파일에서 끄고 다시 돌리면 Color 칸을 원래대로 되돌리고 (프리팹 원본과 같으면 덮어쓰기 자체를 지움) 프로브를 지운다.
/// [이유] 접근법 A — 원본 ithappy 재질 · 그림은 고치지 않고 내 재질로 바꿔 끼운다. 느낌 바꾸기는 재질 숫자만 바꿔 씬을 다시 저장하지 않는다
///  (Play 중에도 바로 바뀜 — 팀원에게 보여 주기). SSAO 는 공유 파일이라 사용자가 넣는다.
///  (①-2) 재질 3개를 설정 파일 칸에 기억시키고, 숫자 쓰기는 설정 파일 ApplyToMaterials 한 곳에서 (Inspector 에서 바꾸면 바로 보임).
/// [근거] 19b 명세 SB5 ~ SB14 · SB16 ~ SB18
/// </summary>
public static class SurfaceLookInstaller
{
    public const string DataFolder = "Assets/0. Member/SuHan/MissionRedesign_Draft/Data/Lighting";
    public const string ProfilePath = DataFolder + "/SurfaceLook_Facility.asset";

    public const string MaterialFolder = "Assets/0. Member/SuHan/MissionRedesign_Draft/Materials/Surface";
    public const string FloorMaterialPath = MaterialFolder + "/Surface_Floor.mat";
    public const string WallMaterialPath = MaterialFolder + "/Surface_Wall.mat";
    public const string CeilingMaterialPath = MaterialFolder + "/Surface_Ceiling.mat";

    public const string ShaderPath = "Assets/0. Member/SuHan/MissionRedesign_Draft/Shaders/SurfaceDetail.shader";
    public const string MaskTexturePath = "Assets/0. Member/SuHan/MissionRedesign_Draft/Textures/Surface/SurfaceMask.png";
    public const string NormalTexturePath = "Assets/0. Member/SuHan/MissionRedesign_Draft/Textures/Surface/SurfaceNormal.png";

    /// <summary>ithappy 팔레트 재질 · 그림 (읽기만)</summary>
    public const string PaletteMaterialPath = "Assets/ithappy/Sci-Fi_Props/Materials/Color.mat";
    public const string PaletteTexturePath = "Assets/ithappy/Sci-Fi_Props/Textures/Color.png";

    /// <summary>내 루트 아래 프로브 묶음 이름 (다시 돌리면 이 이름으로 찾아 안을 새로 만듦)</summary>
    public const string ProbeGroupName = "SurfaceReflectionProbes (반사 프로브 — 19b)";

    public static string Apply(Scene scene, Transform root)
    {
        SurfaceLookProfile profile = EnsureProfile();
        Material palette = AssetDatabase.LoadAssetAtPath<Material>(PaletteMaterialPath);
        if (palette == null)
        {
            Debug.LogWarning($"[SurfaceLookInstaller] ithappy 팔레트 재질을 찾지 못했습니다: {PaletteMaterialPath}");
            return "재질 표면 못 넣음 (팔레트 재질 없음)";
        }

        Material floor = null, wall = null, ceiling = null;
        if (profile.surfaceOn)
        {
            EnsureTextureImport();
            floor = EnsureMaterial(FloorMaterialPath);
            wall = EnsureMaterial(WallMaterialPath);
            ceiling = EnsureMaterial(CeilingMaterialPath);
            if (floor == null || wall == null || ceiling == null)
                return "재질 표면 못 넣음 (셰이더 없음 — 위 경고)";
            WriteAll(profile);
        }

        var mine = new HashSet<Material>(new[]
        {
            AssetDatabase.LoadAssetAtPath<Material>(FloorMaterialPath),
            AssetDatabase.LoadAssetAtPath<Material>(WallMaterialPath),
            AssetDatabase.LoadAssetAtPath<Material>(CeilingMaterialPath),
        }.Where(m => m != null));

        int nFloor = 0, nWall = 0, nCeiling = 0;
        var floorCenters = new List<Vector3>();
        foreach (MeshFilter mf in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MeshFilter>(true)))
        {
            if (mf.sharedMesh == null)
                continue;
            SurfaceKind kind = SurfaceLookRules.ClassifyMesh(AssetDatabase.GetAssetPath(mf.sharedMesh));
            if (kind == SurfaceKind.None)
                continue;
            var renderer = mf.GetComponent<MeshRenderer>();
            if (renderer == null)
                continue;

            if (kind == SurfaceKind.Floor && renderer.enabled)
                floorCenters.Add(renderer.bounds.center);

            Material target = kind == SurfaceKind.Floor ? floor : (kind == SurfaceKind.Wall ? wall : ceiling);
            bool changed = profile.surfaceOn ? SwapIn(renderer, palette, mine, target) : SwapOut(renderer, palette, mine);
            if (!changed)
                continue;
            if (kind == SurfaceKind.Floor) nFloor++;
            else if (kind == SurfaceKind.Wall) nWall++;
            else nCeiling++;
        }

        int probes = PlaceProbes(root, profile, floorCenters);

        List<string> warnings = CheckSsao();
        foreach (string w in warnings)
            Debug.LogWarning("[SurfaceLookInstaller] " + w);

        return SurfaceLookRules.Describe(profile.surfaceOn, profile.look, nFloor, nWall, nCeiling, probes, warnings.Count);
    }

    /// <summary>느낌만 바꾼다 — 설정 파일의 look 과 재질 3개 숫자 (씬 · 모델은 그대로, Play 중에도 바로 보임)</summary>
    public static string SetLook(SurfaceLook look)
    {
        SurfaceLookProfile profile = EnsureProfile();
        profile.look = look;
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
        if (AssetDatabase.LoadAssetAtPath<Material>(FloorMaterialPath) == null)
            return $"재질 표면 느낌 {SurfaceLookRules.LookName(look)} 로 저장 — 재질이 아직 없어 SuHan/Apply Surface Look To 4~12 를 먼저 돌리세요";
        WriteAll(profile);
        return $"재질 표면 느낌 {SurfaceLookRules.LookName(look)} 로 바꿈 (재질 3개 숫자만 — 씬 그대로)";
    }

    // Color 칸 → 내 재질 (이미 내 재질이면 종류에 맞는 것으로). 프리팹 인스턴스 덮어쓰기가 기록되게 SerializedObject 로 바꾼다
    private static bool SwapIn(Renderer renderer, Material palette, HashSet<Material> mine, Material target)
    {
        var so = new SerializedObject(renderer);
        SerializedProperty mats = so.FindProperty("m_Materials");
        bool changed = false;
        for (int i = 0; i < mats.arraySize; i++)
        {
            SerializedProperty el = mats.GetArrayElementAtIndex(i);
            var m = el.objectReferenceValue as Material;
            if (m == null || m == target || (m != palette && !mine.Contains(m)))
                continue;
            el.objectReferenceValue = target;
            changed = true;
        }
        if (changed)
            so.ApplyModifiedPropertiesWithoutUndo();
        return changed;
    }

    // 내 재질 칸 → 원래대로: 프리팹 원본 칸이 팔레트면 덮어쓰기를 지우고, 아니면 팔레트를 넣음 (SB14)
    private static bool SwapOut(Renderer renderer, Material palette, HashSet<Material> mine)
    {
        var source = PrefabUtility.GetCorrespondingObjectFromSource(renderer) as Renderer;
        var so = new SerializedObject(renderer);
        SerializedProperty mats = so.FindProperty("m_Materials");
        bool changed = false;
        for (int i = 0; i < mats.arraySize; i++)
        {
            SerializedProperty el = mats.GetArrayElementAtIndex(i);
            var m = el.objectReferenceValue as Material;
            if (m == null || !mine.Contains(m))
                continue;
            changed = true;
            Material[] sourceMats = source != null ? source.sharedMaterials : null;
            if (sourceMats != null && i < sourceMats.Length && sourceMats[i] == palette && el.prefabOverride)
            {
                PrefabUtility.RevertPropertyOverride(el, InteractionMode.AutomatedAction);
                so.Update();
                mats = so.FindProperty("m_Materials");
            }
            else
            {
                el.objectReferenceValue = palette;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }
        return changed;
    }

    private static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder))
            return;
        string parent = folder.Substring(0, folder.LastIndexOf('/'));
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, folder.Substring(folder.LastIndexOf('/') + 1));
    }

    // 설정 파일: 있으면 그대로 (19a ML11 과 같은 규칙)
    private static SurfaceLookProfile EnsureProfile()
    {
        var existing = AssetDatabase.LoadAssetAtPath<SurfaceLookProfile>(ProfilePath);
        if (existing != null)
            return existing;

        EnsureFolder(DataFolder);
        var profile = ScriptableObject.CreateInstance<SurfaceLookProfile>();
        AssetDatabase.CreateAsset(profile, ProfilePath);
        AssetDatabase.SaveAssets();
        Debug.Log($"[SurfaceLookInstaller] 설정 파일 만듦 (기본 P 깨끗한 칠): {ProfilePath}");
        return profile;
    }

    // 무늬 그림 가져오기: 노멀은 Normal map, 마스크는 선형 (sRGB 끔) · 알파 그대로 · 둘 다 반복 · 비스듬히 볼 때 또렷하게 (aniso 4)
    private static void EnsureTextureImport()
    {
        if (AssetImporter.GetAtPath(NormalTexturePath) is TextureImporter n
            && (n.textureType != TextureImporterType.NormalMap || n.wrapMode != TextureWrapMode.Repeat || n.anisoLevel != 4))
        {
            n.textureType = TextureImporterType.NormalMap;
            n.wrapMode = TextureWrapMode.Repeat;
            n.anisoLevel = 4;
            n.SaveAndReimport();
            Debug.Log("[SurfaceLookInstaller] 노멀 그림 가져오기 설정 맞춤 (Normal map · 반복)");
        }

        if (AssetImporter.GetAtPath(MaskTexturePath) is TextureImporter m
            && (m.sRGBTexture || m.alphaSource != TextureImporterAlphaSource.FromInput || m.wrapMode != TextureWrapMode.Repeat || m.anisoLevel != 4))
        {
            m.sRGBTexture = false;
            m.alphaSource = TextureImporterAlphaSource.FromInput;
            m.wrapMode = TextureWrapMode.Repeat;
            m.anisoLevel = 4;
            m.SaveAndReimport();
            Debug.Log("[SurfaceLookInstaller] 마스크 그림 가져오기 설정 맞춤 (선형 · 알파 · 반복)");
        }
    }

    private static Material EnsureMaterial(string path)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null)
            return mat;

        var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
        if (shader == null)
        {
            Debug.LogWarning($"[SurfaceLookInstaller] 셰이더를 찾지 못했습니다: {ShaderPath}");
            return null;
        }
        EnsureFolder(MaterialFolder);
        mat = new Material(shader);
        AssetDatabase.CreateAsset(mat, path);
        Debug.Log($"[SurfaceLookInstaller] 재질 만듦: {path}");
        return mat;
    }

    // 재질 3개: 설정 파일 칸에 기억시키고 (비어 있을 때만 — SB17) 그림을 넣은 뒤, 숫자는 설정 파일이 쓴다
    private static void WriteAll(SurfaceLookProfile profile)
    {
        if (profile.floorMaterial == null) profile.floorMaterial = AssetDatabase.LoadAssetAtPath<Material>(FloorMaterialPath);
        if (profile.wallMaterial == null) profile.wallMaterial = AssetDatabase.LoadAssetAtPath<Material>(WallMaterialPath);
        if (profile.ceilingMaterial == null) profile.ceilingMaterial = AssetDatabase.LoadAssetAtPath<Material>(CeilingMaterialPath);
        EditorUtility.SetDirty(profile);

        foreach (Material mat in new[] { profile.floorMaterial, profile.wallMaterial, profile.ceilingMaterial })
        {
            if (mat == null)
                continue;
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(PaletteTexturePath));
            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_DetailAlbedoMap", AssetDatabase.LoadAssetAtPath<Texture2D>(MaskTexturePath));
            mat.SetTexture("_DetailNormalMap", AssetDatabase.LoadAssetAtPath<Texture2D>(NormalTexturePath));
            EditorUtility.SetDirty(mat);
        }
        profile.ApplyToMaterials();
        AssetDatabase.SaveAssets();
    }

    // 반사 프로브: 묶음 안을 지우고 다시 놓는다 (내가 만든 오브젝트만 — SB11 · SB12)
    private static int PlaceProbes(Transform root, SurfaceLookProfile profile, List<Vector3> floorCenters)
    {
        Transform group = root.Find(ProbeGroupName);
        if (group != null)
        {
            for (int i = group.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(group.GetChild(i).gameObject);
        }

        if (!profile.surfaceOn || !profile.reflectionProbes)
        {
            if (group != null)
                Object.DestroyImmediate(group.gameObject);
            return 0;
        }

        if (group == null)
        {
            group = new GameObject(ProbeGroupName).transform;
            group.SetParent(root, false);
        }

        float cell = float.IsNaN(profile.probeCell) || profile.probeCell <= 0f ? SurfaceLookRules.DefaultProbeCell : profile.probeCell;
        List<SurfaceProbeCell> cells = SurfaceLookRules.ProbeCells(
            floorCenters.Select(c => c.x).ToList(), floorCenters.Select(c => c.z).ToList(), cell);
        float floorY = floorCenters.Count > 0 ? floorCenters.Min(c => c.y) : 0f;

        // (SB22) 시작 뒤 다시 찍는 부품 (다시 돌려도 하나)
        if (group.GetComponent<MoodProbeRefresh>() == null)
            group.gameObject.AddComponent<MoodProbeRefresh>();

        int n = 0;
        foreach (SurfaceProbeCell c in cells)
        {
            var go = new GameObject($"반사 프로브 {++n:00}");
            go.transform.SetParent(group, false);
            go.transform.position = new Vector3(c.X, floorY + SurfaceLookRules.ProbeHeight * 0.5f, c.Z);
            var probe = go.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting; // (SB22) 시작 순간 촬영은 잘못 찍혀 — MoodProbeRefresh 가 찍음
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.resolution = Mathf.Clamp(Mathf.ClosestPowerOfTwo(Mathf.Max(16, profile.probeResolution)), 16, 1024);
            probe.size = new Vector3(cell, SurfaceLookRules.ProbeHeight, cell);
            probe.boxProjection = true;
            probe.blendDistance = 1f;
            probe.importance = 1;
        }
        return n;
    }

    // 공유 렌더러의 SSAO 는 읽기만 (SB13)
    private static List<string> CheckSsao()
    {
        if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset asset))
            return new List<string> { "지금 렌더 파이프라인이 URP 가 아니어서 SSAO 를 확인하지 못했습니다" };

        SerializedProperty list = new SerializedObject(asset).FindProperty("m_RendererDataList");
        var data = list != null && list.arraySize > 0 ? list.GetArrayElementAtIndex(0).objectReferenceValue as ScriptableRendererData : null;
        if (data == null)
            return new List<string> { "URP 렌더러를 읽지 못했습니다 (m_RendererDataList)" };

        var ssao = data.rendererFeatures.OfType<ScreenSpaceAmbientOcclusion>().FirstOrDefault(f => f != null && f.isActive);
        if (ssao == null)
            return SurfaceLookRules.CheckSsao(false);

        // (19c 테스트 후 SC15) 방식도 읽기만 — Blue Noise 면 자글거림 경고
        var s = new SerializedObject(ssao);
        int method = s.FindProperty("m_Settings.AOMethod")?.intValue ?? -1;
        int samples = s.FindProperty("m_Settings.Samples")?.intValue ?? -1;
        Debug.Log($"[SurfaceLookInstaller] SSAO 있음: Intensity {s.FindProperty("m_Settings.Intensity")?.floatValue} · Radius {s.FindProperty("m_Settings.Radius")?.floatValue} · Direct {s.FindProperty("m_Settings.DirectLightingStrength")?.floatValue} · Method {method} · Samples {samples}");
        return SurfaceLookRules.CheckSsaoNoise(method, samples);
    }
}
