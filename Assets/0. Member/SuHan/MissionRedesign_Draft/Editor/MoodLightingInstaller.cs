using System.Collections.Generic;
using System.Linq;
using TrustNoOne.Gimmicks;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// [역할 · 에디터 전용] 19a 분위기 조명을 열린 씬에 넣는다 (메뉴 SuHan/Apply Mood Lighting To 4~12 가 부름).
///  1) 설정 파일 MoodLighting_Facility · 볼륨 프로필 MoodVolume_Facility 를 내 Data/Lighting 에 만든다 (없을 때만 — 있으면 Inspector 값 그대로).
///     처음 B 봉쇄된 시설 파일 …_Lockdown 2개는 쓰지 않고 남겨 둔다 (사건 연출용 — ML17)
///  2) 이름이 "Spot Light" 로 시작하는 라이트 = 천장 등 → 아래로 비추는 실시간 스포트 · Soft 그림자 · 설정 파일 숫자 (바꾸기 전 값은 로그)
///     (19d) 대기실 StandBy 메뉴는 이름 머리 "Point Light" 를 넘긴다 (StandByMoodInstaller — 설정 파일 · 재질은 4~12 와 같은 파일)
///     나머지 라이트(빨간 표시등 · 해 빛)는 그대로
///  3) 씬 환경광 단색 · 안개 (설정 파일 값)
///  4) 내 루트 아래 전역 볼륨 (우선순위 10) — 팀원 Global Volume · 프로필은 그대로 두고 같은 항목만 내 값이 이긴다
///  5) URP 공유 설정을 읽기만 해서 그림자 꺼짐 · 물체당 빛 · 아틀라스 경고
///  6) (①-3) 천장 조명판: 천장 등마다 바로 위 천장판(ithappy Meshes/Ceiling)의 그림을 끄고, 내 묶음 아래 같은 자리 · 같은 크기로
///     빛 테두리 판 Ceiling_type_A_036 을 놓는다. 테두리(Emission 재질)는 내 흰빛 재질 MoodLightPanel_White 로 바꾼다.
///     원래 판은 지우지 않고 그림만 끈다 → 설정 파일에서 끄고 메뉴를 다시 돌리면 원래대로
/// [이유] 접근법 A — 팀원이 에디터에서 바로 결과를 보도록 천장 등 자체를 바꾼다. 숫자는 설정 파일 한 곳 · 규칙은 MoodLightingRules.
///  URP 는 공유 파일이라 바꾸지 않는다 (사용자가 넣음).
///  8) (19c-2) 떠다니는 먼지: 천장 등마다 아래 상자에 천천히 떠도는 먼지 파티클을 내 묶음 MoodLightingDust 아래 놓는다.
///     점 그림 · 재질은 코드로 만들어 내 폴더에 둔다 (없을 때만 — 그림은 규칙 DotAlpha). 끄면 묶음을 끔
///  9) (19d 테스트 후 ML24) 회색 반사: 씬 반사를 Custom 으로 · 코드로 만든 회색 큐브맵 MoodReflection_Gray (없을 때만) · 설정 파일 세기.
///     반사 프로브 (19b) 를 뺀 뒤 바닥 · 벽 광택을 돌려준다. 바꾸기 전 값은 로그 · 끄면 Unity 기본 (하늘 · 1)
/// 10) (19d 테스트 후 ML26) 미션 화면 안개: 내 루트에 MoodScreenFog 부품 — 미션 장치의 월드 공간 화면을 거리만큼 흐리게. 끄면 부품을 뺀다
/// [근거] 19a 명세 ML6 ~ ML13 · 1-1 · 1-3 · ①-2 ML15 ~ ML17 · ①-3 ML18 ~ ML22 · 19c 명세 SC14 (걷어낸 띠 빛 묶음 지우기) · SD1 ~ SD10 (먼지) · 19d 명세 SM3 (이름 머리) · ML24 · SM12 (회색 반사) · ML26 · SM15 (미션 화면 안개)
/// </summary>
public static class MoodLightingInstaller
{
    /// <summary>설정 · 볼륨 프로필을 둘 내 폴더</summary>
    public const string DataFolder = "Assets/0. Member/SuHan/MissionRedesign_Draft/Data/Lighting";

    /// <summary>분위기 숫자 설정 파일</summary>
    public const string ProfilePath = DataFolder + "/MoodLighting_Facility.asset";

    /// <summary>후처리 볼륨 프로필</summary>
    public const string VolumeProfilePath = DataFolder + "/MoodVolume_Facility.asset";

    /// <summary>내 루트 아래 볼륨 오브젝트 이름 (다시 돌리면 이 이름으로 찾음)</summary>
    public const string VolumeObjectName = "MoodLightingVolume (분위기 후처리 — 19a)";

    /// <summary>볼륨 우선순위 — 팀원 Global Volume(0)보다 높게 (ML10)</summary>
    public const float VolumePriority = 10f;

    /// <summary>(①-3) 내 루트 아래 조명판 묶음 이름</summary>
    public const string PanelGroupName = "MoodLightingPanels (천장 조명판 — 19a)";

    /// <summary>(①-3) 조명판 프리팹 (ithappy 원본 — 고치지 않고 놓기만)</summary>
    public const string PanelPrefabPath = "Assets/ithappy/Sci-Fi_Props/Prefabs/Ceiling/" + MoodLightingRules.PanelPrefabName + ".prefab";

    /// <summary>(①-3) 천장판으로 보는 메시 폴더 (ZeroGInstaller 천장 막과 같은 기준)</summary>
    public const string CeilingMeshFolder = "Assets/ithappy/Sci-Fi_Props/Meshes/Ceiling/";

    /// <summary>(①-3) 테두리 원래 재질 (ithappy — 복사해서 씀)</summary>
    public const string GlowSourceMaterialPath = "Assets/ithappy/Sci-Fi_Props/Materials/Emission.mat";

    /// <summary>(①-3) 내 흰빛 재질</summary>
    public const string PanelMaterialPath = "Assets/0. Member/SuHan/MissionRedesign_Draft/Materials/Lighting/MoodLightPanel_White.mat";

    /// <summary>(19c 테스트 후) 걷어낸 띠 빛 묶음 이름 — 남아 있으면 메뉴가 지운다 (SC14)</summary>
    public const string RemovedStripGroupName = "MoodLightingStrips (띠 빛 — 19c)";

    /// <summary>(19c-2) 내 루트 아래 먼지 묶음 이름</summary>
    public const string DustGroupName = "MoodLightingDust (떠다니는 먼지 — 19c)";

    /// <summary>(19c-2) 먼지 재질 (URP Particles/Simple Lit · 반투명 — 천장 등 빛을 받아 등 아래에서만 보임)</summary>
    public const string DustMaterialPath = "Assets/0. Member/SuHan/MissionRedesign_Draft/Materials/Lighting/MoodDust.mat";

    /// <summary>(19d 테스트 후 ML24) 회색 반사 큐브맵 (코드로 만듦 — 무작위 없음)</summary>
    public const string ReflectionCubemapPath = "Assets/0. Member/SuHan/MissionRedesign_Draft/Textures/Lighting/MoodReflection_Gray.asset";

    /// <summary>(19c-2) 먼지 점 그림 (코드로 만듦 — 같은 바이트)</summary>
    public const string DustTexturePath = "Assets/0. Member/SuHan/MissionRedesign_Draft/Textures/Lighting/MoodDust_Dot.png";

    /// <param name="ceilingPrefix">천장 등 이름 머리 — 4~12 는 기본 "Spot Light", StandBy 는 "Point Light" (19d SM3 · SM4)</param>
    public static string Apply(Scene scene, Transform root, string ceilingPrefix = MoodLightingRules.CeilingLightPrefix)
    {
        MoodLightingProfile profile = EnsureProfile();
        VolumeProfile volumeProfile = EnsureVolumeProfile();
        RemoveStripGroup(root);

        int changed = 0, kept = 0;
        var ceilingLights = new List<Light>();
        MoodSpotValues spot = profile.SpotValues;
        foreach (Light light in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Light>(true)))
        {
            if (MoodLightingRules.Classify(light.gameObject.name, ceilingPrefix) != MoodLightRole.Ceiling)
            {
                kept++;
                continue;
            }

            Debug.Log($"[MoodLightingInstaller] {light.name} 바꾸기 전: {light.type} · 세기 {light.intensity} · 범위 {light.range} · 색 {light.color} · 그림자 {light.shadows} · {light.lightmapBakeType} · 회전 {light.transform.eulerAngles}");
            ApplyCeiling(light, profile, spot);
            ceilingLights.Add(light);
            changed++;
        }

        // 씬 환경 (열린 씬 = 활성 씬 — 설치 메뉴가 Single 로 엶)
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = profile.ambientColor;
        RenderSettings.fog = profile.fog;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = profile.fogColor;
        RenderSettings.fogDensity = Mathf.Max(0f, profile.fogDensity);
        string reflection = ApplyReflection(profile);
        string screenFog = ApplyScreenFog(root, profile.screenFog);

        EnsureVolumeObject(root, volumeProfile);
        string panels = PlacePanels(scene, root, ceilingLights, profile);
        string dust = PlaceDust(root, ceilingLights, profile);

        List<string> warnings = CheckUrp();
        foreach (string w in warnings)
            Debug.LogWarning("[MoodLightingInstaller] " + w);

        return MoodLightingRules.Describe(changed, kept, warnings.Count) + " · " + panels + " · " + dust + " · " + reflection + " · " + screenFog;
    }

    // (ML26) 미션 화면 안개 부품: 내 루트에 하나 (있으면 그대로) / 끄면 뺀다. 화면 찾기 · 흐리기는 Play 중 부품이 한다
    private static string ApplyScreenFog(Transform root, bool on)
    {
        MoodScreenFog fog = root.GetComponent<MoodScreenFog>();
        if (on && fog == null)
        {
            root.gameObject.AddComponent<MoodScreenFog>();
            Debug.Log("[MoodLightingInstaller] 미션 화면 안개 부품 붙임");
        }
        else if (!on && fog != null)
        {
            Object.DestroyImmediate(fog);
            Debug.Log("[MoodLightingInstaller] 미션 화면 안개 부품 뺌");
        }
        return MoodLightingRules.DescribeScreenFog(on);
    }

    // (ML24) 씬 반사: 켬 → Custom · 회색 큐브맵 · 설정 세기 / 끔 → Unity 기본 (하늘 · 1). 바꾸기 전 값은 로그 (팀원 씬 값)
    private static string ApplyReflection(MoodLightingProfile profile)
    {
        Texture before = RenderSettings.customReflectionTexture;
        Debug.Log($"[MoodLightingInstaller] 씬 반사 바꾸기 전: {RenderSettings.defaultReflectionMode} · 세기 {RenderSettings.reflectionIntensity} · 그림 {(before != null ? before.name : "없음")}");
        if (!profile.grayReflection)
        {
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.customReflectionTexture = null;
            RenderSettings.reflectionIntensity = 1f;
            return MoodLightingRules.DescribeReflection(false, 1f);
        }

        Cubemap cube = EnsureReflectionCubemap();
        float intensity = MoodLightingRules.SanitizeReflectionIntensity(profile.reflectionIntensity);
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
        RenderSettings.customReflectionTexture = cube;
        RenderSettings.reflectionIntensity = intensity;
        return MoodLightingRules.DescribeReflection(true, intensity);
    }

    // 회색 반사 큐브맵: 없을 때만 규칙 ReflectionFaceY · ReflectionColor 로 여섯 면을 채워 만든다 (무작위 없음 — 다시 만들어도 같은 그림)
    private static Cubemap EnsureReflectionCubemap()
    {
        var existing = AssetDatabase.LoadAssetAtPath<Cubemap>(ReflectionCubemapPath);
        if (existing != null)
            return existing;

        EnsureAssetFolder(ReflectionCubemapPath.Substring(0, ReflectionCubemapPath.LastIndexOf('/')));
        int n = MoodLightingRules.ReflectionCubeSize;
        var cube = new Cubemap(n, TextureFormat.RGBA32, true) { name = "MoodReflection_Gray" };
        var pixels = new Color[n * n];
        for (int face = 0; face < 6; face++)
        {
            for (int row = 0; row < n; row++)
                for (int x = 0; x < n; x++)
                {
                    MoodLightingRules.ReflectionColor(MoodLightingRules.ReflectionFaceY(face, x, row, n), out float r, out float g, out float b);
                    pixels[row * n + x] = new Color(r, g, b, 1f);
                }
            cube.SetPixels(pixels, (CubemapFace)face);
        }
        cube.Apply(true);
        AssetDatabase.CreateAsset(cube, ReflectionCubemapPath);
        AssetDatabase.SaveAssets();
        Debug.Log($"[MoodLightingInstaller] 회색 반사 큐브맵 만듦: {ReflectionCubemapPath}");
        return cube;
    }

    // (19c 테스트 후) 점광원 띠 빛은 바닥에 점점이 찍혀 걷어냄 — 이미 씬에 저장된 묶음을 한 번 지운다. 없으면 아무 일 없음 (SC14)
    private static void RemoveStripGroup(Transform root)
    {
        Transform group = root.Find(RemovedStripGroupName);
        if (group == null)
            return;
        int count = group.GetComponentsInChildren<Light>(true).Length;
        Object.DestroyImmediate(group.gameObject);
        Debug.Log($"[MoodLightingInstaller] 띠 빛 묶음 지움 ({count}개) — 19c 테스트 후 점광원 안 씀");
    }

    // 천장 등 한 개: 아래로 비추는 실시간 스포트 (ML8). 켬/끔은 그대로
    private static void ApplyCeiling(Light light, MoodLightingProfile profile, MoodSpotValues spot)
    {
        light.type = LightType.Spot;
        light.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        light.color = profile.ceilingColor;
        light.intensity = spot.Intensity;
        light.range = spot.Range;
        light.spotAngle = spot.SpotAngle;
        light.innerSpotAngle = spot.InnerAngle;
        light.shadows = LightShadows.Soft;
        light.shadowStrength = Mathf.Clamp01(profile.shadowStrength);
        light.lightmapBakeType = LightmapBakeType.Realtime;
        EditorUtility.SetDirty(light);
        EditorUtility.SetDirty(light.transform);
    }

    private static void EnsureFolder()
    {
        if (AssetDatabase.IsValidFolder(DataFolder))
            return;
        string parent = DataFolder.Substring(0, DataFolder.LastIndexOf('/'));
        AssetDatabase.CreateFolder(parent, DataFolder.Substring(DataFolder.LastIndexOf('/') + 1));
    }

    // 설정 파일: 있으면 그대로 (ML11)
    private static MoodLightingProfile EnsureProfile()
    {
        var existing = AssetDatabase.LoadAssetAtPath<MoodLightingProfile>(ProfilePath);
        if (existing != null)
            return existing;

        EnsureFolder();
        var profile = ScriptableObject.CreateInstance<MoodLightingProfile>();
        AssetDatabase.CreateAsset(profile, ProfilePath);
        AssetDatabase.SaveAssets();
        Debug.Log($"[MoodLightingInstaller] 설정 파일 만듦 (A 기본값): {ProfilePath}");
        return profile;
    }

    // 볼륨 프로필: 있으면 그대로 (ML11). 처음엔 시안 A 값 (ML16 — 색이 죽지 않게 Neutral · 노이즈 없음)
    private static VolumeProfile EnsureVolumeProfile()
    {
        var existing = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
        if (existing != null)
            return existing;

        EnsureFolder();
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, VolumeProfilePath);

        Add<Tonemapping>(profile).mode.Override(TonemappingMode.Neutral);
        var color = Add<ColorAdjustments>(profile);
        color.postExposure.Override(0.3f);
        color.contrast.Override(10f);
        color.saturation.Override(0f);
        var bloom = Add<Bloom>(profile);
        bloom.intensity.Override(0.8f);
        bloom.threshold.Override(1f);
        Add<Vignette>(profile).intensity.Override(0.15f);

        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
        Debug.Log($"[MoodLightingInstaller] 볼륨 프로필 만듦 (A 기본값): {VolumeProfilePath}");
        return profile;
    }

    // 볼륨 항목은 프로필 파일 안의 하위 에셋이어야 저장된다 (Unity 볼륨 Inspector 가 하는 것과 같게)
    private static T Add<T>(VolumeProfile profile) where T : VolumeComponent
    {
        T component = profile.Add<T>(true);
        component.active = true;
        component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
        AssetDatabase.AddObjectToAsset(component, profile);
        return component;
    }

    private static void EnsureVolumeObject(Transform root, VolumeProfile volumeProfile)
    {
        Transform found = root.Find(VolumeObjectName);
        GameObject go;
        if (found != null)
        {
            go = found.gameObject;
        }
        else
        {
            go = new GameObject(VolumeObjectName);
            go.transform.SetParent(root, false);
            Debug.Log("[MoodLightingInstaller] 볼륨 오브젝트 새로 만듦");
        }

        // 플레이어 카메라 볼륨 마스크 = Default (Player.prefab m_Bits 1)
        go.layer = 0;
        Volume volume = go.GetComponent<Volume>();
        if (volume == null)
            volume = go.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = VolumePriority;
        volume.weight = 1f;
        volume.sharedProfile = volumeProfile;
        EditorUtility.SetDirty(volume);
    }

    // ── ①-3 천장 조명판 (ML18 ~ ML22) ──
    private static string PlacePanels(Scene scene, Transform root, List<Light> ceilingLights, MoodLightingProfile profile)
    {
        Transform group = root.Find(PanelGroupName);
        if (group == null)
        {
            group = new GameObject(PanelGroupName).transform;
            group.SetParent(root, false);
        }

        // 천장판 후보: 씬의 ithappy 천장 메시 (꺼진 것 포함 — 다시 돌릴 때 내가 끈 원래 판도 찾게), 내 조명판은 뺌
        var tiles = scene.GetRootGameObjects()
            .SelectMany(r => r.GetComponentsInChildren<MeshFilter>(true))
            .Where(mf => mf.sharedMesh != null && !mf.transform.IsChildOf(group)
                         && AssetDatabase.GetAssetPath(mf.sharedMesh).StartsWith(CeilingMeshFolder))
            .ToList();

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PanelPrefabPath);
        Material source = AssetDatabase.LoadAssetAtPath<Material>(GlowSourceMaterialPath);
        if (prefab == null || source == null)
        {
            Debug.LogWarning($"[MoodLightingInstaller] 조명판 프리팹 · 재질을 찾지 못해 조명판을 놓지 않았습니다: {PanelPrefabPath} · {GlowSourceMaterialPath}");
            return "천장 조명판 없음 (프리팹 · 재질 못 찾음)";
        }
        Material glow = EnsurePanelMaterial(source, profile);

        int placed = 0, missing = 0;
        foreach (Light light in ceilingLights)
        {
            Vector3 p = light.transform.position;
            MeshFilter tile = null;
            float tileY = float.MaxValue;
            foreach (MeshFilter mf in tiles)
            {
                Bounds b = WorldBounds(mf);
                if (MoodLightingRules.IsTileAbove(p.x, p.y, p.z, b.min.x, b.max.x, b.min.z, b.max.z, b.center.y) && b.center.y < tileY)
                {
                    tile = mf;
                    tileY = b.center.y;
                }
            }

            if (tile == null)
            {
                Debug.LogWarning($"[MoodLightingInstaller] {light.name} 위에서 천장판을 찾지 못해 조명판을 놓지 않았습니다 (위치 {p})");
                missing++;
                continue;
            }

            // 원래 판: 지우지 않고 그림만 끔 / 켬 (ML20)
            var tileRenderer = tile.GetComponent<Renderer>();
            if (tileRenderer != null && tileRenderer.enabled == profile.ceilingPanels)
            {
                tileRenderer.enabled = !profile.ceilingPanels;
                EditorUtility.SetDirty(tileRenderer);
            }

            string name = MoodLightingRules.PanelName(light.name);
            Transform panel = group.Find(name);
            if (panel == null)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                go.name = name;
                go.transform.SetParent(group, true);
                panel = go.transform;
            }

            // 같은 자리 · 같은 회전 · 같은 크기 (ML19)
            panel.SetPositionAndRotation(tile.transform.position, tile.transform.rotation);
            panel.localScale = tile.transform.lossyScale;
            foreach (Renderer r in panel.GetComponentsInChildren<Renderer>(true))
            {
                r.sharedMaterials = r.sharedMaterials.Select(m => m == source || m == glow ? glow : m).ToArray();
                EditorUtility.SetDirty(r);
            }
            placed++;
        }

        group.gameObject.SetActive(profile.ceilingPanels);
        return MoodLightingRules.DescribePanels(profile.ceilingPanels, placed, missing);
    }

    // 메시 범위를 월드로 (꺼진 그림의 Renderer.bounds 를 믿지 않으려고 메시 상자 8 꼭짓점을 직접 옮김)
    private static Bounds WorldBounds(MeshFilter mf)
    {
        Bounds local = mf.sharedMesh.bounds;
        Vector3 c = local.center, e = local.extents;
        var world = new Bounds(mf.transform.TransformPoint(c), Vector3.zero);
        for (int x = -1; x <= 1; x += 2)
            for (int y = -1; y <= 1; y += 2)
                for (int z = -1; z <= 1; z += 2)
                    world.Encapsulate(mf.transform.TransformPoint(c + Vector3.Scale(e, new Vector3(x, y, z))));
        return world;
    }

    // 흰빛 재질: 없으면 ithappy Emission 을 복사해 만들고, 색 · 세기는 매번 설정 파일 값으로 (ML21)
    private static Material EnsurePanelMaterial(Material source, MoodLightingProfile profile)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(PanelMaterialPath);
        if (mat == null)
        {
            string folder = PanelMaterialPath.Substring(0, PanelMaterialPath.LastIndexOf('/'));
            if (!AssetDatabase.IsValidFolder(folder))
                AssetDatabase.CreateFolder(folder.Substring(0, folder.LastIndexOf('/')), folder.Substring(folder.LastIndexOf('/') + 1));
            mat = new Material(source);
            AssetDatabase.CreateAsset(mat, PanelMaterialPath);
            Debug.Log($"[MoodLightingInstaller] 조명판 흰빛 재질 만듦: {PanelMaterialPath}");
        }

        // 원래 테두리는 팔레트 그림의 청록 칸을 빛으로 씀 → 그림을 빼고 단색 흰빛으로
        mat.SetTexture("_BaseMap", null);
        mat.SetColor("_BaseColor", Color.white);
        mat.SetTexture("_EmissionMap", null);
        mat.SetColor("_EmissionColor", profile.panelGlowColor * Mathf.Max(0f, profile.panelGlowIntensity));
        mat.EnableKeyword("_EMISSION");
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
        return mat;
    }

    // ── 19c-2 떠다니는 먼지 (SD1 ~ SD10) ──
    private static string PlaceDust(Transform root, List<Light> ceilingLights, MoodLightingProfile profile)
    {
        Transform group = root.Find(DustGroupName);
        if (group == null)
        {
            group = new GameObject(DustGroupName).transform;
            group.SetParent(root, false);
        }

        Material material = EnsureDustMaterial();
        if (material == null)
            return "먼지 없음 (파티클 셰이더 못 찾음 — 위 로그)";

        MoodDustValues values = profile.DustValues;
        var keep = new HashSet<Transform>();
        int index = 0;
        // 등 이름 순서로 씨앗을 줌 → 다시 돌려도 같은 움직임 (SD4)
        foreach (Light light in ceilingLights.OrderBy(l => l.name, System.StringComparer.Ordinal))
        {
            string name = MoodLightingRules.DustName(light.name);
            Transform t = group.Find(name);
            if (t == null)
            {
                t = new GameObject(name).transform;
                t.SetParent(group, false);
            }
            Vector3 p = light.transform.position;
            t.SetPositionAndRotation(new Vector3(p.x, MoodLightingRules.DustCenterY, p.z), Quaternion.identity);

            ParticleSystem ps = t.GetComponent<ParticleSystem>();
            if (ps == null)
                ps = t.gameObject.AddComponent<ParticleSystem>();
            ConfigureDust(ps, values, material, (uint)(MoodLightingRules.DustSeedBase + index));
            EditorUtility.SetDirty(ps);
            EditorUtility.SetDirty(t);
            keep.Add(t);
            index++;
        }

        // 천장 등이 줄었으면 남는 먼지 묶음만 지움
        for (int i = group.childCount - 1; i >= 0; i--)
            if (!keep.Contains(group.GetChild(i)))
                Object.DestroyImmediate(group.GetChild(i).gameObject);
        group.gameObject.SetActive(profile.dust);
        return MoodLightingRules.DescribeDust(profile.dust, index);
    }

    // 먼지 묶음 하나: 상자 안에서 나타나 천천히 떠돌다 사라짐 (시안 mock19c2b — DustMockCapture 와 같은 값)
    private static void ConfigureDust(ParticleSystem ps, MoodDustValues v, Material material, uint seed)
    {
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ps.useAutoRandomSeed = false;
        ps.randomSeed = seed;

        ParticleSystem.MainModule main = ps.main;
        main.duration = 10f;
        main.loop = true;
        main.prewarm = true; // 판 시작부터 이미 떠 있게
        main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(MoodLightingRules.DustLifeMin, MoodLightingRules.DustLifeMax);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(v.SizeMin, v.SizeMax);
        main.startColor = new Color(1f, 0.98f, 0.95f, v.Alpha); // 아주 살짝 따뜻한 흰색
        main.maxParticles = v.Count;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 0f; // 무중력이든 아니든 떠 있음

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = MoodLightingRules.DustRate(v.Count);

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(MoodLightingRules.DustBoxX, MoodLightingRules.DustBoxY, MoodLightingRules.DustBoxZ);

        ParticleSystem.NoiseModule noise = ps.noise;
        noise.enabled = true;
        noise.strength = v.Speed;
        noise.frequency = 0.25f;
        noise.scrollSpeed = 0.05f;

        ParticleSystem.VelocityOverLifetimeModule velocity = ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(-v.Speed, v.Speed);
        velocity.y = new ParticleSystem.MinMaxCurve(-v.Speed * 0.5f, v.Speed * 0.5f);
        velocity.z = new ParticleSystem.MinMaxCurve(-v.Speed, v.Speed);

        // 나타날 때 · 사라질 때 서서히 (갑자기 튀어나오지 않게)
        ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime;
        color.enabled = true;
        var fade = new Gradient();
        fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                     new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
        color.color = fade;

        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        EditorUtility.SetDirty(renderer);
    }

    // 먼지 재질: 없으면 만들고, 그림 · 반투명 값은 매번 넣음 (13a 배관 연기와 같은 반투명 설정)
    private static Material EnsureDustMaterial()
    {
        Texture2D dot = EnsureDustTexture();
        var material = AssetDatabase.LoadAssetAtPath<Material>(DustMaterialPath);
        if (material == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Simple Lit");
            if (shader == null)
            {
                Debug.LogWarning("[MoodLightingInstaller] URP 파티클 셰이더 (Particles/Simple Lit) 를 찾지 못해 먼지를 놓지 않았습니다");
                return null;
            }
            EnsureAssetFolder(DustMaterialPath.Substring(0, DustMaterialPath.LastIndexOf('/')));
            material = new Material(shader) { name = "MoodDust" };
            AssetDatabase.CreateAsset(material, DustMaterialPath);
            Debug.Log($"[MoodLightingInstaller] 먼지 재질 만듦: {DustMaterialPath}");
        }

        material.SetTexture("_BaseMap", dot);
        material.SetColor("_BaseColor", Color.white);
        material.SetFloat("_Surface", 1f);
        material.SetFloat("_Blend", 0f);
        material.SetOverrideTag("RenderType", "Transparent");
        material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        material.SetInt("_ZWrite", 0);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssets();
        return material;
    }

    // 먼지 점 그림: 없을 때만 규칙 DotAlpha 로 만들어 PNG 로 저장 (무작위 없음 — 다시 만들어도 같은 그림)
    private static Texture2D EnsureDustTexture()
    {
        var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(DustTexturePath);
        if (existing != null)
            return existing;

        EnsureAssetFolder(DustTexturePath.Substring(0, DustTexturePath.LastIndexOf('/')));
        int n = MoodLightingRules.DustTextureSize;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, MoodLightingRules.DotAlpha(x, y, n)));
        tex.Apply();
        System.IO.File.WriteAllBytes(DustTexturePath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);

        AssetDatabase.ImportAsset(DustTexturePath);
        var importer = (TextureImporter)AssetImporter.GetAtPath(DustTexturePath);
        importer.alphaIsTransparency = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.SaveAndReimport();
        Debug.Log($"[MoodLightingInstaller] 먼지 점 그림 만듦: {DustTexturePath}");
        return AssetDatabase.LoadAssetAtPath<Texture2D>(DustTexturePath);
    }

    // Assets/… 폴더를 한 칸씩 만든다 (있으면 그대로)
    private static void EnsureAssetFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder))
            return;
        string parent = folder.Substring(0, folder.LastIndexOf('/'));
        EnsureAssetFolder(parent);
        AssetDatabase.CreateFolder(parent, folder.Substring(folder.LastIndexOf('/') + 1));
    }

    // URP 공유 설정은 읽기만 (ML12)
    private static List<string> CheckUrp()
    {
        RenderPipelineAsset asset = GraphicsSettings.currentRenderPipeline;
        if (!(asset is UniversalRenderPipelineAsset))
            return new List<string> { "지금 렌더 파이프라인이 URP 가 아니어서 URP 설정을 읽지 못했습니다" };

        var so = new SerializedObject(asset);
        SerializedProperty shadows = so.FindProperty("m_AdditionalLightShadowsSupported");
        SerializedProperty limit = so.FindProperty("m_AdditionalLightsPerObjectLimit");
        SerializedProperty atlas = so.FindProperty("m_AdditionalLightsShadowmapResolution");
        if (shadows == null || limit == null || atlas == null)
            return new List<string> { "URP 설정 칸 이름을 찾지 못했습니다 (URP 버전이 바뀌었는지 확인)" };

        return MoodLightingRules.CheckUrp(shadows.boolValue, limit.intValue, atlas.intValue);
    }
}
