using System.Collections.Generic;
using Fusion;
using TrustNoOne.Gimmicks;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// [역할 · 에디터 전용] 무중력 사건을 열린 씬에 놓는 공통 단계 — 4~12 설치 메뉴 · `Apply Missions To 4~12` · 무중력 테스트 씬 메뉴가 같이 부른다.
///  1) 사건 관리자: 오브젝트 하나에 NetworkObject → ZeroGEventManager → 화면 ZeroGEventView (없는 것만, 숫자 칸은 건드리지 않음)
///  2) 플레이어 생성기(팀원 GameplayPlayerSpawner)의 Player Prefab 칸: 팀원 Player.prefab 이면 내 변형 Player_ZeroG 로 바꾼다
///     (이미 변형이면 그대로, 다른 프리팹이면 경고만 — 누가 일부러 바꾼 값을 덮지 않음). 관전자는 변형이 Spectator_ZeroG 로 연결 (17a ZG17)
///  3) 보이지 않는 천장 막: 씬의 천장 모델(ithappy Meshes/Ceiling) 그림 범위를 재서 아래 면부터 0.5 m 두께 상자 충돌체 하나로 덮는다.
///     4~12 천장 196장에는 충돌체가 없다 (가져오기 addColliders 0 — 17e 명세 1-2) → 없으면 무중력에서 천장을 뚫고 맵 밖으로 나가고
///     떠오르기가 천장을 못 찾아 1 m 만 뜬다. 메뉴를 다시 돌리면 다시 재서 맞춘다 (내 오브젝트)
///  4) (17f) 버튼 자리: 임시 버튼 프리팹 ZeroGButton (없을 때만 만듦 — 모델로 바꿔 끼운 것을 덮지 않음) · 자리 오브젝트 4곳 (있으면 옮기지 않음) ·
///     관리자의 버튼 자리 칸 채우기. 4~12 는 그림 2 를 지도에 겹쳐 읽은 좌표, 높이는 바닥을 재서 (17f 명세 ZG124 · ZG125)
/// [이유] 설치 코드를 한 벌로 두어 테스트 씬과 실제 씬의 관리자 모양이 어긋나지 않게 한다 (16c 암전 KillerBlackoutInstaller 와 같은 모양).
///  팀원 오브젝트는 생성기의 칸 하나만 바꾸고, 나머지는 내 루트 아래 내 오브젝트다. 팀원 타입은 이름으로 찾는다 (팀원 코드를 직접 참조하지 않음).
/// [근거] 17e 명세 ZG102 ~ ZG105 · ZG111 (질문 1 A · 접근법 A — 사용자 결정), 17b 명세 ZG50 · ZG62, 16c 명세 KB45 · KB46, 17f 명세 ZG119 · ZG124 · ZG125
/// </summary>
public static class ZeroGInstaller
{
    /// <summary>새로 만들 때의 관리자 오브젝트 이름</summary>
    public const string ManagerName = "ZeroGEventManager";

    /// <summary>보이지 않는 천장 막 오브젝트 이름 (다시 돌리면 이 이름으로 찾아 다시 맞춘다)</summary>
    public const string CeilingName = "ZeroGCeiling (보이지 않는 천장 — 무중력)";

    /// <summary>내 플레이어 변형 (메뉴 SuHan/Build Zero-G Test Scene 이 만든다)</summary>
    public const string PlayerVariantPath = "Assets/0. Member/SuHan/MissionRedesign_Draft/Prefabs/ZeroG/Player_ZeroG.prefab";

    /// <summary>팀원 원본 Player.prefab (생성기 칸이 이것일 때만 바꾼다 — ZeroGTestSceneBuilder 와 같은 GUID)</summary>
    public const string TeamPlayerPrefabGuid = "36eaf6db234c47649a9aad19fe7fb7cd";

    /// <summary>천장 모델 폴더 — 메시 파일이 이 폴더에 있으면 천장으로 본다 (4~12: Ceiling_type_A_007 · 196장 · 높이 4.0 m)</summary>
    public const string CeilingMeshFolder = "Assets/ithappy/Sci-Fi_Props/Meshes/Ceiling/";

    /// <summary>천장 막 두께(m) — 아래 면부터 위로 (Claude 제안: 한 틱에 0.5 m 넘게 움직이지 않으니 뚫지 않는 두께)</summary>
    public const float CeilingThickness = 0.5f;

    /// <summary>(17f) 임시 버튼 프리팹 — 없을 때만 만든다 (ZG124)</summary>
    public const string ButtonPrefabPath = "Assets/0. Member/SuHan/MissionRedesign_Draft/Prefabs/ZeroG/ZeroGButton.prefab";

    /// <summary>(17f) 버튼 재질 폴더 (테스트 씬 메뉴의 무중력 재질과 같은 곳)</summary>
    private const string ButtonMaterialFolder = "Assets/0. Member/SuHan/MissionRedesign_Draft/Materials/ZeroG";

    /// <summary>(17f) 버튼 자리 묶음 오브젝트 이름</summary>
    public const string ButtonGroupName = "ZeroGButtonSpots (무중력 버튼 자리 — 1곳만 생김)";

    /// <summary>
    /// (17f) 4~12 버튼 자리 (x, z) — 기획서 그림 2 를 위에서 본 지도(map412.json)에 겹쳐 읽음 (Verification~/Plan17/mock17f/button_spots.png, ±1 m).
    /// 1 은 그림 자리 z −14.7 이 벽에서 0.3 m 라 방 안쪽 −15.5 로 옮김 (Claude 제안 — ZG125)
    /// </summary>
    public static readonly Vector2[] Map412ButtonSpots =
    {
        new Vector2(-25.7f, -15.5f),
        new Vector2(-1.5f, -35.7f),
        new Vector2(12.1f, -0.3f),
        new Vector2(19.8f, -12.3f),
    };

    /// <summary>(17f) 바닥을 잴 때 쏘는 높이(m) — 4~12 천장 4.0 m · 천장 막 아래 (17e) · 사람 키 위</summary>
    private const float FloorProbeHeight = 2f;

    /// <summary>천장 아래 면 높이가 이만큼(m) 넘게 다르면 "높이가 여러 가지" 경고</summary>
    private const float HeightTolerance = 0.05f;

    /// <summary>생성기 타입 이름 (팀원 Assets/Scripts/GamePlay/GameplayPlayerSpawner.cs — 이름으로 찾는다)</summary>
    private const string SpawnerTypeName = "GameplayPlayerSpawner";

    /// <summary>
    /// 열린 씬에 관리자가 없으면 parent 아래에 만들고, 있으면 그것에 없는 컴포넌트만 붙인다 (꺼진 것 포함 — 기획자가 옮겨도 그것을 씀).
    /// 숫자 칸은 건드리지 않는다 — 새로 만들면 코드 기본값, 있으면 그 값이 남는다.
    /// </summary>
    public static ZeroGEventManager EnsureManager(Transform parent, out bool created)
    {
        ZeroGEventManager existing = Object.FindFirstObjectByType<ZeroGEventManager>(FindObjectsInactive.Include);
        created = existing == null;

        GameObject go;

        if (existing != null)
        {
            go = existing.gameObject;
        }
        else
        {
            go = new GameObject(ManagerName);
            go.transform.SetParent(parent, false);
        }

        GetOrAdd<NetworkObject>(go);
        ZeroGEventManager manager = GetOrAdd<ZeroGEventManager>(go);
        GetOrAdd<ZeroGEventView>(go);
        return manager;
    }

    /// <summary>
    /// 실제 맵 설치 (ZG102 ~ ZG105): 관리자 · 생성기 칸 · 천장 막. 결과 한 줄(로그용)을 돌려준다. 씬 저장은 부르는 쪽이 한다.
    /// </summary>
    public static string Install(Scene scene, Transform root)
    {
        EnsureManager(root, out bool managerCreated);
        string spawner = EnsurePlayerPrefab(scene);
        string ceiling = EnsureCeiling(scene, root);
        string buttons = EnsureButtonSpots(scene, root, Map412ButtonSpots, true);
        return $"무중력 관리자 {(managerCreated ? "새로 만듦" : "있음")} · 플레이어 생성기 {spawner} · 천장 막 {ceiling} · 버튼 자리 {buttons}";
    }

    /// <summary>
    /// 생성기의 Player Prefab 칸 (ZG103): 팀원 Player.prefab → 내 변형으로 바꿈 · 이미 변형이면 그대로 · 비어 있으면 채움 · 다른 프리팹이면 경고만.
    /// 생성기가 없으면 경고. 변형이 없으면 오류 (메뉴 SuHan/Build Zero-G Test Scene 을 먼저).
    /// </summary>
    public static string EnsurePlayerPrefab(Scene scene)
    {
        GameObject variant = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerVariantPath);
        NetworkObject variantObject = variant != null ? variant.GetComponent<NetworkObject>() : null;

        if (variantObject == null)
        {
            Debug.LogError($"[ZeroGInstaller] 내 플레이어 변형이 없습니다: {PlayerVariantPath} — 먼저 메뉴 SuHan/Build Zero-G Test Scene 을 돌리세요.");
            return "실패 (변형 없음)";
        }

        List<MonoBehaviour> spawners = FindByTypeName(scene, SpawnerTypeName);

        if (spawners.Count == 0)
        {
            Debug.LogWarning($"[ZeroGInstaller] 씬 {scene.name} 에 플레이어 생성기({SpawnerTypeName})가 없어 Player Prefab 칸을 바꾸지 않았습니다.");
            return "없음";
        }

        int changed = 0, kept = 0, other = 0;

        foreach (MonoBehaviour spawner in spawners)
        {
            SerializedObject so = new SerializedObject(spawner);
            SerializedProperty field = so.FindProperty("playerPrefab");

            if (field == null)
            {
                Debug.LogWarning($"[ZeroGInstaller] {spawner.name}: Player Prefab 칸(playerPrefab)을 찾지 못했습니다 — 팀원 코드의 칸 이름이 바뀌었는지 확인하세요.");
                other++;
                continue;
            }

            Object current = field.objectReferenceValue;

            if (current == variantObject)
            {
                kept++;
                continue;
            }

            string currentGuid = current != null ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(current)) : string.Empty;

            if (current != null && currentGuid != TeamPlayerPrefabGuid)
            {
                // 누가 일부러 다른 프리팹을 넣었다 — 덮지 않는다 (메모리 "메뉴가 팀원 값을 덮음")
                Debug.LogWarning($"[ZeroGInstaller] {spawner.name}: Player Prefab 이 팀원 Player 도 내 변형도 아닌 {AssetDatabase.GetAssetPath(current)} 라 그대로 둡니다.");
                other++;
                continue;
            }

            field.objectReferenceValue = variantObject;
            so.ApplyModifiedPropertiesWithoutUndo();
            changed++;
        }

        return changed > 0 ? $"Player_ZeroG 로 바꿈 {changed}개" : kept > 0 ? "이미 Player_ZeroG" : $"그대로 (다른 값 {other}개 — 위 경고)";
    }

    /// <summary>
    /// 보이지 않는 천장 막 (ZG102): 천장 모델 그림 범위의 가로(x · z) 전체 × 아래 면부터 두께 0.5 m 인 상자 충돌체 하나.
    /// 층(레이어)은 Default (SimpleKCC 가 부딪히는 층). 그림(렌더러)은 없다. 이미 있으면 다시 재서 맞춘다. 천장 모델이 없으면 만들지 않는다 (있던 것은 그대로).
    /// </summary>
    public static string EnsureCeiling(Scene scene, Transform root)
    {
        List<Renderer> ceilings = FindCeilingRenderers(scene);
        BoxCollider existing = FindCeilingBox(scene);

        if (ceilings.Count == 0)
        {
            Debug.LogWarning($"[ZeroGInstaller] 씬 {scene.name} 에 천장 모델({CeilingMeshFolder})이 없어 천장 막을 놓지 않았습니다.");
            return existing != null ? "그대로 (천장 모델 없음)" : "없음 (천장 모델 없음)";
        }

        Bounds bounds = ceilings[0].bounds;
        float lowest = float.PositiveInfinity, highest = float.NegativeInfinity;

        foreach (Renderer ceiling in ceilings)
        {
            bounds.Encapsulate(ceiling.bounds);
            lowest = Mathf.Min(lowest, ceiling.bounds.min.y);
            highest = Mathf.Max(highest, ceiling.bounds.min.y);
        }

        // 천장 높이가 여러 가지면 가장 낮은 아래 면에 맞춘다 (높은 방은 그만큼 낮게 막힘 — Claude 제안, 4~12 는 모두 4.0 m)
        if (highest - lowest > HeightTolerance)
            Debug.LogWarning($"[ZeroGInstaller] 천장 아래 면 높이가 {lowest:0.00} ~ {highest:0.00} m 로 여러 가지입니다 — 가장 낮은 {lowest:0.00} m 에 맞췄습니다 (높은 방은 그만큼 일찍 막힘).");

        bool created = existing == null;
        GameObject go = created ? new GameObject(CeilingName) : existing.gameObject;

        if (created)
            go.transform.SetParent(root, false);

        BoxCollider box = existing != null ? existing : go.AddComponent<BoxCollider>();
        go.layer = 0;   // Default — 팀원 Player 프리팹 SimpleKCC 가 부딪히는 층이 Default 하나 (CollisionLayerMask m_Bits 1 — 17e 명세 1-2)
        go.transform.SetPositionAndRotation(new Vector3(bounds.center.x, lowest + CeilingThickness * 0.5f, bounds.center.z), Quaternion.identity);

        // 부모 크기가 1 이 아니어도 실제 크기가 맞게 나눈다 (내 루트는 보통 1)
        Vector3 scale = go.transform.lossyScale;
        Vector3 size = new Vector3(bounds.size.x, CeilingThickness, bounds.size.z);
        box.center = Vector3.zero;
        box.size = new Vector3(size.x / NonZero(scale.x), size.y / NonZero(scale.y), size.z / NonZero(scale.z));
        box.isTrigger = false;

        return $"{(created ? "새로 만듦" : "다시 맞춤")} (천장 {ceilings.Count}장 · 아래 면 {lowest:0.00} m · 가로 {size.x:0.0} × {size.z:0.0} m)";
    }

    /// <summary>
    /// (17f — ZG124 · ZG125) 버튼 자리: 씬에 자리(ZeroGButtonSpot)가 있으면 그대로 두고(에디터에서 옮긴 자리를 지킴) 그림만 채우고,
    /// 없으면 parent 아래 묶음 오브젝트에 spots (x, z) 대로 만든다. 높이: measureFloor 면 위 2 m 에서 아래로 쏘아 바닥을 재고 (못 찾으면 0 + 경고), 아니면 0.
    /// 그 뒤 관리자의 버튼 자리 칸(buttonSpots)을 이름 순서로 채운다. 결과 한 줄을 돌려준다.
    /// </summary>
    public static string EnsureButtonSpots(Scene scene, Transform parent, Vector2[] spots, bool measureFloor)
    {
        GameObject prefab = EnsureButtonPrefab(out bool prefabCreated);
        string glow = EnsureButtonGlow();   // ①-2: 프리팹이 있어도 매번 (ZG130)
        List<ZeroGButtonSpot> found = new List<ZeroGButtonSpot>();

        foreach (GameObject top in scene.GetRootGameObjects())
            found.AddRange(top.GetComponentsInChildren<ZeroGButtonSpot>(true));

        bool created = found.Count == 0;
        string heights = string.Empty;

        if (created)
        {
            Transform group = new GameObject(ButtonGroupName).transform;
            group.SetParent(parent, false);

            if (measureFloor)
                Physics.SyncTransforms();   // 방금 연 씬의 충돌체 위치를 물리에 반영 (에디터에서 쏘기 전)

            for (int i = 0; i < spots.Length; i++)
            {
                float y = measureFloor ? MeasureFloor(spots[i], i) : 0f;
                GameObject spotObject = new GameObject($"버튼 자리 {i + 1}");
                spotObject.transform.SetParent(group, false);
                spotObject.transform.position = new Vector3(spots[i].x, y, spots[i].y);
                found.Add(spotObject.AddComponent<ZeroGButtonSpot>());
                heights += (i > 0 ? " / " : "") + $"{y:0.00}";
            }
        }

        found.Sort((a, b) => string.CompareOrdinal(a.gameObject.name, b.gameObject.name));
        int visuals = 0;

        foreach (ZeroGButtonSpot spot in found)
        {
            SerializedObject so = new SerializedObject(spot);
            SerializedProperty visual = so.FindProperty("visual");

            if (visual.objectReferenceValue == null && prefab != null)
            {
                GameObject instance = spot.transform.childCount > 0
                    ? spot.transform.GetChild(0).gameObject
                    : (GameObject)PrefabUtility.InstantiatePrefab(prefab, spot.transform);
                instance.transform.localPosition = Vector3.zero;
                instance.SetActive(false);   // 판에서 관리자가 켠다 — 씬에서는 꺼 둔다
                visual.objectReferenceValue = instance;
                so.ApplyModifiedPropertiesWithoutUndo();
                visuals++;
            }
        }

        ZeroGEventManager manager = Object.FindFirstObjectByType<ZeroGEventManager>(FindObjectsInactive.Include);

        if (manager == null)
        {
            Debug.LogWarning("[ZeroGInstaller] 씬에 무중력 관리자가 없어 버튼 자리 칸을 채우지 못했습니다.");
        }
        else
        {
            SerializedObject so = new SerializedObject(manager);
            SerializedProperty array = so.FindProperty("buttonSpots");
            array.arraySize = found.Count;

            for (int i = 0; i < found.Count; i++)
                array.GetArrayElementAtIndex(i).objectReferenceValue = found[i];

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        return $"{(created ? $"새로 만듦 {found.Count}곳 (높이 {heights})" : $"있음 {found.Count}곳 (자리 그대로)")} · 그림 채움 {visuals} · 프리팹 {(prefabCreated ? "새로 만듦" : "있음")} · 빛 {glow}";
    }

    /// <summary>(17f) 자리 (x, z) 위 2 m 에서 아래로 쏘아 바닥 높이. 못 찾으면 0 + 경고 (ZG125)</summary>
    private static float MeasureFloor(Vector2 spot, int index)
    {
        Vector3 from = new Vector3(spot.x, FloorProbeHeight, spot.y);

        if (Physics.Raycast(from, Vector3.down, out RaycastHit hit, FloorProbeHeight + 3f, ~0, QueryTriggerInteraction.Ignore))
        {
            Debug.Log($"[ZeroGInstaller] 버튼 자리 {index + 1}: 바닥 {hit.point.y:0.00} m ({hit.collider.name})");
            return hit.point.y;
        }

        Debug.LogWarning($"[ZeroGInstaller] 버튼 자리 {index + 1} ({spot.x:0.0}, {spot.y:0.0}) 아래에서 바닥을 찾지 못해 높이 0 으로 둡니다 — 에디터에서 옮겨 맞추세요.");
        return 0f;
    }

    /// <summary>
    /// (17f — ZG124) 임시 버튼 프리팹: 회색 받침 원판 (지름 1.0 · 두께 0.04) + 빨간 빛나는 원판 (지름 0.7 · 두께 0.04, 받침 위). 충돌체 없음.
    /// 이미 있으면 그대로 (나중에 모델로 바꿔 끼운 것을 덮지 않음). 재질도 없을 때만 만든다.
    /// </summary>
    public static GameObject EnsureButtonPrefab(out bool created)
    {
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(ButtonPrefabPath);
        created = existing == null;

        if (existing != null)
            return existing;

        Material baseMaterial = EnsureButtonMaterial("ZeroG_ButtonBase", new Color(0.35f, 0.37f, 0.40f), Color.black);
        // 빨강: 그림 1 의 빛나는 빨간 원판 — 빛(Emission) 2배 (Claude 제안)
        Material redMaterial = EnsureButtonMaterial("ZeroG_ButtonRed", new Color(0.90f, 0.15f, 0.15f), new Color(2.0f, 0.25f, 0.25f));

        GameObject root = new GameObject("ZeroGButton");
        CreateDisc(root.transform, "받침 (회색)", 1.0f, 0.04f, 0.02f, baseMaterial);
        CreateDisc(root.transform, "버튼 (빨강)", 0.7f, 0.04f, 0.06f, redMaterial);
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, ButtonPrefabPath);
        Object.DestroyImmediate(root);
        Debug.Log($"[ZeroGInstaller] 임시 버튼 프리팹 만듦: {ButtonPrefabPath}");
        return prefab;
    }

    /// <summary>
    /// (17f ①-2 — ZG130 · ZG131) 버튼 빛 맞추기: 빨간 재질의 빛 색이 검정이 아닌데 빛 켜짐(_EMISSION)이 꺼져 있으면 켜고 저장한다.
    /// 처음 판은 만들 때 켰는데도 저장된 재질에 켜짐이 남지 않았다 (m_ValidKeywords 비어 있음 — 원인은 Unity 안의 재질 갱신으로 추측).
    /// 이미 켜져 있거나 빛 색을 검정으로 바꿔 두었으면 손대지 않는다 (나중에 바꾼 재질을 덮지 않게). 재질이 없으면 "재질 없음".
    /// </summary>
    public static string EnsureButtonGlow()
    {
        Material red = AssetDatabase.LoadAssetAtPath<Material>($"{ButtonMaterialFolder}/ZeroG_ButtonRed.mat");

        if (red == null || !red.HasProperty("_EmissionColor"))
            return "재질 없음";

        if (red.GetColor("_EmissionColor").maxColorComponent <= 0f)
            return "꺼 둠 (빛 색 검정 — 그대로)";

        if (red.IsKeywordEnabled("_EMISSION"))
            return "켜져 있음";

        red.EnableKeyword("_EMISSION");
        red.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        EditorUtility.SetDirty(red);
        AssetDatabase.SaveAssetIfDirty(red);
        Debug.Log("[ZeroGInstaller] 버튼 빛 켬 — ZeroG_ButtonRed 에 _EMISSION (빛 색 그대로)");
        return "켬";
    }

    /// <summary>원기둥 하나 (지름 · 두께 · 가운데 높이) — 충돌체는 지운다 (밟을 때 걸리지 않게, 판정은 위치로 — ZG119)</summary>
    private static void CreateDisc(Transform parent, string name, float diameter, float thickness, float centerY, Material material)
    {
        GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);   // 기본 원기둥: 지름 1 · 높이 2
        disc.name = name;
        Object.DestroyImmediate(disc.GetComponent<Collider>());
        disc.transform.SetParent(parent, false);
        disc.transform.localPosition = new Vector3(0f, centerY, 0f);
        disc.transform.localScale = new Vector3(diameter, thickness * 0.5f, diameter);
        disc.GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    private static Material EnsureButtonMaterial(string name, Color color, Color emission)
    {
        string path = $"{ButtonMaterialFolder}/{name}.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);

        if (material != null)
            return material;

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        material = new Material(shader != null ? shader : Shader.Find("Standard"));
        material.SetColor("_BaseColor", color);
        material.color = color;

        if (emission.maxColorComponent > 0f)
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", emission);
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;   // ①-2: 빛 있음으로 표시 (ZG131)
        }

        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    /// <summary>씬의 천장 모델 렌더러 — 메시 파일이 천장 폴더에 있는 것 (꺼진 것 포함)</summary>
    private static List<Renderer> FindCeilingRenderers(Scene scene)
    {
        List<Renderer> result = new List<Renderer>();

        foreach (GameObject top in scene.GetRootGameObjects())
        {
            foreach (MeshFilter filter in top.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh mesh = filter.sharedMesh;
                Renderer renderer = filter.GetComponent<Renderer>();

                if (mesh == null || renderer == null)
                    continue;

                if (AssetDatabase.GetAssetPath(mesh).StartsWith(CeilingMeshFolder))
                    result.Add(renderer);
            }
        }

        return result;
    }

    private static BoxCollider FindCeilingBox(Scene scene)
    {
        foreach (GameObject top in scene.GetRootGameObjects())
        {
            foreach (BoxCollider box in top.GetComponentsInChildren<BoxCollider>(true))
            {
                if (box.gameObject.name == CeilingName)
                    return box;
            }
        }

        return null;
    }

    private static List<MonoBehaviour> FindByTypeName(Scene scene, string typeName)
    {
        List<MonoBehaviour> result = new List<MonoBehaviour>();

        foreach (GameObject top in scene.GetRootGameObjects())
        {
            foreach (MonoBehaviour behaviour in top.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (behaviour != null && behaviour.GetType().Name == typeName)
                    result.Add(behaviour);
            }
        }

        return result;
    }

    private static float NonZero(float value)
    {
        return Mathf.Abs(value) < 1e-4f ? 1f : value;
    }

    private static T GetOrAdd<T>(GameObject target) where T : Component
    {
        T component = target.GetComponent<T>();
        return component != null ? component : target.AddComponent<T>();
    }
}
