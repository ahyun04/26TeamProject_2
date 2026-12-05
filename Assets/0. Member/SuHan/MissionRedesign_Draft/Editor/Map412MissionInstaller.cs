using System.Collections.Generic;
using TrustNoOne.Gimmicks;
using TrustNoOne.Missions;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// [역할 · 에디터 전용, 1클릭 도구] 4~12 맵 씬(Assets/Scenes/4~12.unity)에 미션 장치를 놓고 1층 아이템 NavMesh 를 굽는다 (9a 명세).
/// [자리 — MP1 · MP2 · MP6 · MP7] 하나짜리 장치 8개(밸브 · 차단기 · 전선 · 필터+청소기 · 안테나 · 압력 · 코드 · 장비 조립)와 방화문은
///  맵 중심 (0.35, −20.8) 둘레 가운데 구역(x −10 ~ 10 · z −30 ~ −12) 안, 발전기 3대 · 생명 유지 본체 3대는 맵 곳곳.
///  좌표는 씬의 바닥 · 벽 좌표를 분석해 정한 임시값이다 (벽에서 0.15m · 장치끼리 0.4m · 스폰에서 3m — 검사 스크립트 `MissionDesign/Verification~/Layout/`).
///  기획자가 옮긴다 → 같은 이름이 이미 있으면 건너뛴다 (MP3).
/// [공유 데이터 — MP5] 미션 풀 · TG 데이터를 건드리지 않는다. 씬에 이미 있는 MissionManager(실제 게임 풀) · PlayerHealthActorGate 를 그대로 쓴다.
///  (13a PL10 — 바뀜) 없는 새 미션(TG012 배관)만 풀 끝에 추가한다 (GamePlayMissionInstaller.AddMissingDefinitions). 풀 숫자 · 기존 정의 값은 그대로.
/// [배관 — 13a PL24] 배관 3개를 서로 다른 방 벽에 등을 대고 놓는다 (검사 스크립트로 고름). 테이프는 자리 관리자가 TG012 판에만 만든다 (PL23).
/// [NavMesh 파일 — 13a PL26] 맵 담당이 씬 폴더로 옮긴 데이터 파일 자리를 그대로 쓴다 (KeepNavMeshAssetPath).
/// [좌표 장치 — 13b CO11 · CO33] 1대를 가운데 홀에 놓는다 (스폰 방 남동쪽 벽에 등). 자리는 씬의 실제 위치로 검사 스크립트를 돌려 골랐다 (CO36 —
///  맵 담당이 장치 대부분을 이 배치표의 처음 자리에서 옮겨 두었다. 이름이 있으면 건너뛰므로 배치표 숫자는 "처음 놓을 자리"일 뿐이다).
/// [공유 씬 — MP11] 4~12.unity 는 맵 담당이 만든 씬 — 이 메뉴로만 바꾼다 (미션 루트 하나 추가 · 선반 막기 · NavMesh · 미션 목록 설정 · 저장).
/// [선반 — 11a 명세 BC12] 씬의 선반(모델 폴더 Shelf*.fbx)에 막는 몸체를 붙인다 (이미 막혀 있으면 건너뜀, 모델 파일은 그대로).
/// [미션 목록 — 10 명세 ML12] 왼쪽 미션 목록 패널을 왼쪽 위 글자 칸 하나로 바꾼다 (공통 단계 SetupMissionList — 글자 칸이 없을 때만).
/// [아이템 자리 — 12b 명세] NavMesh 굽기 뒤 공통 단계 ItemSpotInstaller (자리 관리자 · 구역 상자 6개 · 선반 칸 · 크기표). 배치표의 고정 청소기는 빼고 씬에서도 지운다.
/// [살인마 암전 — 16c KB47 · KB48] 메뉴 `SuHan/Install Killer Blackout To 4~12` 는 암전 관리자만 놓고 저장한다 (NavMesh · 선반 · 아이템 자리는 건드리지 않음).
///  Apply 도 저장 직전에 같은 공통 단계(KillerBlackoutInstaller.Ensure)를 부른다 — 이미 있으면 숫자를 덮지 않는다.
/// [무중력 — 17e ZG105] 메뉴 `SuHan/Install Zero-G To 4~12` 는 공통 단계 ZeroGInstaller.Install (관리자 · 플레이어 생성기 칸 → Player_ZeroG ·
///  보이지 않는 천장 막) 만 하고 저장한다. Apply 도 저장 직전에 같은 단계를 부른다.
/// [근거] 9a 명세 MP1 ~ MP11 (질문 1 · 2 · 3 사용자 결정, 접근 1), 10 명세 ML10 ~ ML12, 11a 명세 BC3 · BC12, 12b 명세 IS4 · IS18, 16c 명세 KB42 · KB45 ~ KB48,
///  17e 명세 ZG102 ~ ZG105 (접근법 A — 사용자 결정)
/// </summary>
public static class Map412MissionInstaller
{
    private const string ScenePath = "Assets/Scenes/4~12.unity";

    // 맵 중심 = 바닥 범위(x −25.65 ~ 26.35, z −42.8 ~ 1.2)의 가운데 (9a 명세 1-1)
    private static readonly Vector3 MapCenter = new Vector3(0.35f, 0f, -20.8f);

    // 9a 명세 3장 배치표. Yaw = 장치 앞(+Z)이 보는 쪽 — 넓은 공간을 보게 돌렸다.
    //  벽걸이(밸브 · 차단기 · 필터)는 바로 뒤에 벽이 있는 면에 붙인다 (밸브 · 차단기 높이는 GamePlay 와 같게 1.18 · 1.25m). 벽과 닿는 것이 정상이라 겹침 검사를 끈다
    private static readonly MissionPlacement[] Placements =
    {
        // ── 가운데 구역 (맵 중앙 — MP1 · MP2) ──
        // 압력: 조작대는 북쪽 통로 입구 앞, 피스톤 3개는 남쪽 6.7m 뒤 (z −27.1 ~ −28.9) — 가운데 넓은 곳을 차지하는 가장 큰 장치
        new MissionPlacement { Name = "Pressure", PrefabPath = LegacyMissionConverter.PressureStationPath, Position = new Vector3(3.4f, 0f, -21.3f), Yaw = 0f, CheckOverlap = true },
        new MissionPlacement { Name = "Assembly", PrefabPath = LegacyMissionConverter.AssemblyStationPath, Position = new Vector3(8.7f, 0f, -22f), Yaw = -90f, CheckOverlap = true },
        // 안테나 1대 (MP6 — 단체 TG009 는 1번이면 완료)
        new MissionPlacement { Name = "Antenna", PrefabPath = LegacyMissionConverter.AntennaStationPath, Position = new Vector3(9f, 0f, -29.2f), Yaw = 0f, CheckOverlap = true },
        // 방화문: 북쪽 통로의 동쪽 벽(x 5.85)에 등을 대고 서쪽을 본다. 폭 약 8m 라 북쪽 끝이 구역 선을 1m쯤 넘는다
        new MissionPlacement { Name = "FireDoor", PrefabPath = LegacyMissionConverter.FireDoorStationPath, Position = new Vector3(5.6f, 0f, -14.8f), Yaw = -90f, CheckOverlap = true },
        // 차단기: 오른쪽 작은 방의 서쪽 벽(동쪽 면 x 6.85)에 걸기
        new MissionPlacement { Name = "Breaker", PrefabPath = LegacyMissionConverter.BreakerStationPath, Position = new Vector3(6.9f, 1.25f, -15f), Yaw = 90f },
        // 코드: 스폰 방 서쪽 (스폰 지점에서 4.5m)
        new MissionPlacement { Name = "Code", PrefabPath = LegacyMissionConverter.CodeStationPath, Position = new Vector3(-8f, 0f, -20.5f), Yaw = 90f, CheckOverlap = true },
        // 밸브: 스폰 방 남동쪽 벽의 가운데 쪽 면(x −2.82)에 걸기
        new MissionPlacement { Name = "Valve", PrefabPath = LegacyMissionConverter.ValveStationPath, Position = new Vector3(-2.72f, 1.18f, -20.6f), Yaw = 90f },
        // 필터: 1.1 × 1.1m 얇은 판이고 기준점이 판 가운데라 벽걸이로 다룬다 — 스폰 방 남쪽 벽(남쪽 면 z −23.3)에 등을 대고, 아래 끝이 바닥 바로 위(0.05m)가 되게
        //  (9a 테스트 후: 바닥 높이 0.03 에 놓았더니 아래 절반이 바닥에 묻혔다 — 진단 로그로 모델 범위 확인, MP12)
        new MissionPlacement { Name = "Filter", PrefabPath = LegacyMissionConverter.FilterStationPath, Position = new Vector3(-5.6f, 0.6f, -23.38f), Yaw = 180f },
        // 청소기: 12b 부터 고정 자리 없음 — 자리 관리자가 필터 미션이 뽑힌 판에만 구역 · 선반에 만든다 (IS17 · IS18). 옛 고정 청소기는 Apply 가 지운다
        new MissionPlacement { Name = "Wiring", PrefabPath = LegacyMissionConverter.WiringStationPath, Position = new Vector3(-7.5f, 0f, -25.9f), Yaw = 0f, CheckOverlap = true },

        // ── 맵 곳곳 (기획서 "시설 곳곳에 있는 발전기 3대", 생명 유지 "본체는 총 3개" — MP1) ──
        // 발전기 모델은 4 × 2m (로컬 X 4m, 기준점 가운데 — 9a 테스트 후 진단 로그로 확인, MP12). 벽에서 1.3m 이상 떨어진 자리를 검사 스크립트로 골랐다
        new MissionPlacement { Name = "Generator_A", PrefabPath = LegacyMissionConverter.GeneratorStationPath, Position = new Vector3(-20f, 0f, -12f), Yaw = 90f, CheckOverlap = true },
        new MissionPlacement { Name = "Generator_B", PrefabPath = LegacyMissionConverter.GeneratorStationPath, Position = new Vector3(12.5f, 0f, -4f), Yaw = 180f, CheckOverlap = true },
        new MissionPlacement { Name = "Generator_C", PrefabPath = LegacyMissionConverter.GeneratorStationPath, Position = new Vector3(-3f, 0f, -39f), Yaw = -90f, CheckOverlap = true },
        new MissionPlacement { Name = "LifeSupport", PrefabPath = LegacyMissionConverter.LifeSupportStationPath, Position = new Vector3(23.5f, 0f, -27f), Yaw = -90f, CheckOverlap = true },
        new MissionPlacement { Name = "LifeSupport_B", PrefabPath = LegacyMissionConverter.LifeSupportStationPath, Position = new Vector3(-20.5f, 0f, -22f), Yaw = 90f, CheckOverlap = true },
        new MissionPlacement { Name = "LifeSupport_C", PrefabPath = LegacyMissionConverter.LifeSupportStationPath, Position = new Vector3(4f, 0f, -40f), Yaw = 0f, CheckOverlap = true },

        // ── 13a 배관 3개 (기획서 "맵 곳곳에 배치된 누수 배관" — PL7 · PL24) ──
        // 벽에 등을 대고 앞(+Z)이 방 쪽: 관 가운데가 벽 면에서 0.40m (위쪽 꺾인 관은 벽으로 들어감). 검사 스크립트(layout412.py — Pipe 크기 추가) 문제 없음 · 뒤 벽 있음
        //  A 위쪽 통로 북쪽 벽(면 z −7.32) · B 선반 방 서쪽 벽(면 x −17.12, 선반 줄 사이 — 선반이 90° 돌아가 있어 끝 칸 앞을 피함) · C 오른쪽 방 동쪽 벽(면 x 25.85)
        new MissionPlacement { Name = "Pipe_A", PrefabPath = LegacyMissionConverter.PipeLeakStationPath, Position = new Vector3(-3f, 0f, -7.72f), Yaw = 180f, CheckOverlap = true },
        new MissionPlacement { Name = "Pipe_B", PrefabPath = LegacyMissionConverter.PipeLeakStationPath, Position = new Vector3(-16.72f, 0f, -32.75f), Yaw = 90f, CheckOverlap = true },
        new MissionPlacement { Name = "Pipe_C", PrefabPath = LegacyMissionConverter.PipeLeakStationPath, Position = new Vector3(25.45f, 0f, -20f), Yaw = -90f, CheckOverlap = true },

        // ── 13b 좌표 장치 1대 (CO11 · CO33) ──
        // 스폰 방 남동쪽 벽(면 x −2.82)에 등을 대고 동쪽 가운데 홀을 본다 — 맵 중심에서 약 3m, 앞에 두 사람이 나란히 설 1.2m.
        //  검사 스크립트(layout412.py — Coord 크기 추가, 장치 위치는 씬에서 읽은 실제 값)로 벽 · 바닥 · 스폰 3m · 장치 0.4m · 소품 · 아이템 구역 문제 없음
        new MissionPlacement { Name = "Coordinate", PrefabPath = LegacyMissionConverter.CoordinateStationPath, Position = new Vector3(-2.25f, 0f, -22.5f), Yaw = 90f, CheckOverlap = true },
    };

    // 1층 아이템 NavMesh (MP8): 바닥 전체(x −25.65 ~ 26.35, z −42.8 ~ 1.2) + 여유, 높이 지면 −0.5 ~ +2.0m (6b 보강 NS2 — "1층").
    //  서쪽 바깥벽 밖 2m 바닥 띠도 구워질 수 있지만, 아이템은 "장치에서 걸어갈 수 있는 곳"만 고르므로(NS5) 거기 놓이지 않는다
    private static readonly Bounds NavMeshVolume = new Bounds(new Vector3(0.35f, 0.75f, -20.8f), new Vector3(54f, 2.5f, 46f));
    private const string NavMeshPath = MissionMapInstaller.GameDataFolder + "/Map4to12_ItemNavMesh.asset";

    // 아이템 구역 처음 값 (12b 명세 1-4 · IS4): 기획 그림의 빨간 박스를 방 안쪽 경계(벽 좌표)로 옮긴 상자 — 높이는 바닥 0 ~ 2m.
    //  기획 그림은 위 = −x · 오른쪽 = +z 로 돌아가 있다 (선반 3줄이 세로). 기획자가 씬에서 옮기거나 크기를 바꾼다
    private static readonly ItemZoneSpec[] ItemZones =
    {
        // 1 선반 방 (그림 왼쪽 위 동그라미): 바닥 구역 없음 — 선반 칸에만 (테스트 후 추가 IS22 "선반에 있는 구역은 바닥에 스폰 말고 선반에만")
        // 2 ㄱ자 방 (그림 가운데 오른쪽) — 상자 2개
        new ItemZoneSpec { Name = "Zone 2a (구역 — ㄱ자 방)", Center = new Vector3(-6.3f, 1f, -17.8f), Size = new Vector3(5f, 2f, 9f) },
        new ItemZoneSpec { Name = "Zone 2b (구역 — ㄱ자 방)", Center = new Vector3(-1.8f, 1f, -15.8f), Size = new Vector3(4f, 2f, 5f) },
        // 3 아래 왼쪽 방 (그림 아래 왼쪽) — 상자 2개
        new ItemZoneSpec { Name = "Zone 3a (구역 — 아래 왼쪽 방)", Center = new Vector3(12.35f, 1f, -38.15f), Size = new Vector3(10.9f, 2f, 8.3f) },
        new ItemZoneSpec { Name = "Zone 3b (구역 — 아래 왼쪽 방)", Center = new Vector3(14.35f, 1f, -32.5f), Size = new Vector3(6.9f, 2f, 3f) },
        // 4 아래 가운데 방 (그림 아래 가운데)
        new ItemZoneSpec { Name = "Zone 4 (구역 — 아래 가운데 방)", Center = new Vector3(22.35f, 1f, -15.7f), Size = new Vector3(6.9f, 2f, 13.2f) },
    };

    // 옛 고정 청소기 이름 (9a 배치표 — 12b IS18 에서 지운다)
    private const string OldVacuumName = "Vacuum";

    // 처음 구현 때 만든 선반 방 바닥 구역 (12b IS22 에서 지운다 — 선반 방은 선반 칸에만)
    private const string OldShelfRoomZoneName = "Zone 1 (구역 — 선반 방)";

    // 배치표 · NavMesh · 구역 값보다 뒤에 둔다 — 정적 필드는 적힌 순서로 초기화된다
    private static readonly MissionMapSpec Spec = new MissionMapSpec
    {
        Label = "4~12",
        ScenePath = ScenePath,
        Placements = Placements,
        FaceFocus = MapCenter,
        NavMeshVolume = NavMeshVolume,
        NavMeshAssetPath = NavMeshPath,
        // 13a PL26: 맵 담당이 옮긴 씬 폴더 파일 자리를 그대로 (지우지 않음)
        KeepNavMeshAssetPath = true,
        ItemZones = ItemZones,
    };

    // ═════════════════════════════════════════════════════════════
    //  메뉴
    // ═════════════════════════════════════════════════════════════

    [MenuItem("SuHan/Apply Missions To 4~12")]
    public static void Apply()
    {
        if (!MissionMapInstaller.TryOpenScene(Spec, out Scene scene))
            return;

        // 실제 게임 풀은 읽기만 한다 (MP5) — 씬에 MissionManager 가 없을 때 새로 만들면서 넣는 용도
        MissionPool pool = AssetDatabase.LoadAssetAtPath<MissionPool>(MissionMapInstaller.GamePoolPath);

        if (pool == null)
        {
            Debug.LogError($"[Map412MissionInstaller] 실제 게임 미션 풀이 없습니다 ({MissionMapInstaller.GamePoolPath}). 미션 데이터가 지워졌는지 확인하세요.");
            return;
        }

        // 13a PL10: 없는 새 미션(TG012)만 풀 끝에 추가 — 풀 숫자 · 기존 정의는 그대로
        int poolAdded = GamePlayMissionInstaller.AddMissingDefinitions(pool);

        Transform root = MissionMapInstaller.FindOrCreateRoot(scene);
        MissionManager manager = MissionMapInstaller.EnsureMissionManager(root, pool, out bool managerCreated);
        MissionMapInstaller.WarnIfPoolDiffers(manager, pool, Spec.Label);
        bool gateCreated = MissionMapInstaller.EnsureActorGate(root);

        List<GameObject> placedNow = MissionMapInstaller.PlaceMissing(Spec, root, out int skipped);
        // 옛 고정 청소기 지우기 (12b IS18 — 이제 자리 관리자가 만든다. 남기면 청소기가 2개)
        bool oldVacuumRemoved = RemoveOldVacuum(root);
        // 선반 막기 (11a 명세 BC12) — NavMesh 를 굽기 전에: 굽기가 선반 자리를 비워 아이템이 선반 속에 생기지 않는다
        int shelvesBlocked = MissionBodyBuilder.AddShelfBodies(scene);
        bool navMeshBaked = MissionMapInstaller.BakeNavMesh(Spec, root);
        // 아이템 자리 (12b): 관리자 · 구역 상자 · 선반 칸 · 크기표 — 콜라이더가 없어 굽기 결과와 상관없다
        bool shelfRoomZoneRemoved = RemoveShelfRoomZone(root);
        string itemSpots = ItemSpotInstaller.Setup(scene, root, Spec);
        int overlaps = MissionMapInstaller.CheckOverlaps(Spec, placedNow, root);
        // 미션 목록: 왼쪽 위 글자 칸 하나 (10 명세 ML12 — 글자 칸이 없는 목록만)
        int listsSetUp = MissionMapInstaller.SetupMissionList(scene);
        // 살인마 암전 관리자 (16c KB48 — 없을 때만 만들고, 있으면 빈 팔 칸만 채움)
        KillerBlackoutInstaller.Ensure(root, out bool blackoutCreated, out _, out _);
        // 무중력 (17e ZG105 — 관리자 · 생성기 칸 · 천장 막. 있으면 숫자를 덮지 않고 천장 막은 다시 잼)
        string zeroG = ZeroGInstaller.Install(scene, root);
        // 가스 피폭 → 목소리 변조 관리자 (18 플레이 테스트 후 ③ GV41 — 있으면 숫자를 덮지 않음)
        string gasVoice = GasVoiceInstaller.InstallTo412Scene(root);

        // 저장할 때 Fusion 이 씬 오브젝트의 정렬 키를 굽는다 (호스트 · 손님이 같은 오브젝트로 짝을 맞추는 번호)
        MissionMapInstaller.SaveScene(scene);

        Debug.Log($"[Map412MissionInstaller] 완료 — 풀에 새 미션 {poolAdded}개 추가, 새 장치 {placedNow.Count}개 놓음 · {skipped}개 이미 있어 건너뜀, " +
                  $"MissionManager {(managerCreated ? "새로 만듦" : "있음")}, PlayerHealthActorGate {(gateCreated ? "새로 만듦" : "있음")}, " +
                  $"선반 {shelvesBlocked}개 막음, NavMesh {(navMeshBaked ? "구움" : "실패")}, 겹침 경고 {overlaps}개, 미션 목록 {listsSetUp}개 설정, 옛 고정 청소기 {(oldVacuumRemoved ? "지움" : "없음")}, 선반 방 바닥 구역 {(shelfRoomZoneRemoved ? "지움" : "없음")}, 아이템 자리: {itemSpots}, 암전 관리자 {(blackoutCreated ? "새로 만듦" : "있음")}, {zeroG}, {gasVoice}. 멀티 테스트 전에는 SuHan/Build Full Game (Windows) 로 다시 빌드하세요.");
    }

    /// <summary>선반 방 바닥 구역 상자를 지운다 (12b IS22 — 선반 방은 선반 칸에만). 지웠으면 true.</summary>
    private static bool RemoveShelfRoomZone(Transform root)
    {
        Transform director = root.Find(ItemSpotInstaller.DirectorName);
        Transform zone = director != null ? director.Find(OldShelfRoomZoneName) : null;

        if (zone == null)
            return false;

        Object.DestroyImmediate(zone.gameObject);
        Debug.Log("[Map412MissionInstaller] 선반 방 바닥 구역을 지웠습니다 — 선반 방에서는 선반 칸에만 생깁니다 (12b IS22).");
        return true;
    }

    /// <summary>9a 배치표의 고정 청소기를 지운다 (12b IS18). 지웠으면 true.</summary>
    private static bool RemoveOldVacuum(Transform root)
    {
        Transform oldVacuum = root.Find(OldVacuumName);

        if (oldVacuum == null)
            return false;

        Object.DestroyImmediate(oldVacuum.gameObject);
        Debug.Log("[Map412MissionInstaller] 옛 고정 청소기(필터 옆)를 지웠습니다 — 이제 자리 관리자가 필터 미션이 뽑힌 판에만 만듭니다 (12b IS18).");
        return true;
    }

    /// <summary>테스트 동안만 4~12 씬에 디버그 패널(호스트 F8 = 방화문 빼고 단체 미션 즉시 완료 등)을 넣는다 (MP9). 커밋 전에 끄기.</summary>
    [MenuItem("SuHan/4~12 테스트 표시 켜기")]
    public static void AddTestOverlay()
    {
        MissionMapInstaller.AddTestOverlay(Spec);
    }

    [MenuItem("SuHan/4~12 테스트 표시 끄기")]
    public static void RemoveTestOverlay()
    {
        MissionMapInstaller.RemoveTestOverlay(Spec);
    }

    /// <summary>
    /// 16c KB47: 4~12 씬에 살인마 암전 관리자만 놓고 저장한다 — 미션 장치 · NavMesh · 선반 · 아이템 자리는 건드리지 않는다 (팀원 값을 덮지 않게).
    /// 다시 실행해도 안전 (이미 있으면 없는 컴포넌트 · 빈 팔 칸만). 저장할 때 Fusion 이 새 씬 오브젝트의 정렬 키를 굽는다.
    /// </summary>
    [MenuItem("SuHan/Install Killer Blackout To 4~12")]
    public static void InstallKillerBlackout()
    {
        if (!MissionMapInstaller.TryOpenScene(Spec, out Scene scene))
            return;

        Transform root = MissionMapInstaller.FindOrCreateRoot(scene);
        KillerBlackoutInstaller.Ensure(root, out bool created, out bool armsFilled, out bool visionFilled);
        MissionMapInstaller.SaveScene(scene);

        Debug.Log($"[Map412MissionInstaller] 암전 관리자 {(created ? "새로 만듦" : "있음")} · 팔 칸 {(armsFilled ? "채움" : "그대로")} · 시야 재질 칸 {(visionFilled ? "채움" : "그대로")} — 멀티 테스트 전에 SuHan/Build Full Game (Windows) 로 다시 빌드하세요.");
    }

    /// <summary>
    /// (18 플레이 테스트 후 ③ — GV40) 4~12 씬에 가스 피폭 관리자(판정 + 화면)만 놓고 저장한다 — 누수를 맞아도 목소리가 바뀌지 않던 원인
    /// (4~12 에 관리자가 없어 피폭 판정이 없었음). 미션 장치 · NavMesh · 선반 · 아이템 자리는 건드리지 않는다.
    /// 다시 실행해도 안전 (이미 있으면 없는 컴포넌트만 · 숫자 칸 그대로). 저장할 때 Fusion 이 새 씬 오브젝트의 정렬 키를 굽는다.
    /// </summary>
    [MenuItem("SuHan/Install Gas Voice To 4~12")]
    public static void InstallGasVoice()
    {
        if (!MissionMapInstaller.TryOpenScene(Spec, out Scene scene))
            return;

        Transform root = MissionMapInstaller.FindOrCreateRoot(scene);
        string result = GasVoiceInstaller.InstallTo412Scene(root);
        MissionMapInstaller.SaveScene(scene);

        Debug.Log($"[Map412MissionInstaller] {result} — 멀티 테스트 전에 SuHan/Build Full Game (Windows) 로 다시 빌드하세요.");
    }

    /// <summary>
    /// 17e ZG105: 4~12 씬에 무중력만 설치하고 저장한다 — 관리자 · 플레이어 생성기 칸(→ Player_ZeroG) · 보이지 않는 천장 막.
    /// 미션 장치 · NavMesh · 선반 · 아이템 자리는 건드리지 않는다. 다시 실행해도 안전 (관리자 숫자 그대로 · 천장 막은 다시 재서 맞춤).
    /// </summary>
    [MenuItem("SuHan/Install Zero-G To 4~12")]
    public static void InstallZeroG()
    {
        if (!MissionMapInstaller.TryOpenScene(Spec, out Scene scene))
            return;

        Transform root = MissionMapInstaller.FindOrCreateRoot(scene);
        string result = ZeroGInstaller.Install(scene, root);
        MissionMapInstaller.SaveScene(scene);

        Debug.Log($"[Map412MissionInstaller] {result} — 멀티 테스트 전에 SuHan/Build Full Game (Windows) 로 다시 빌드하세요.");
    }

    /// <summary>
    /// 19a ML6: 4~12 에 분위기 조명(B 봉쇄된 시설)을 넣고 저장한다 — 천장 등 21개를 아래로 비추는 스포트 · 그림자로 바꾸고, 환경광 · 안개 ·
    /// 내 후처리 볼륨을 놓는다. 미션 · 무중력 · 암전 · 다른 라이트는 건드리지 않는다. 다시 실행해도 안전 (설정 파일 값을 다시 넣음).
    /// URP 공유 설정은 읽기만 해서 경고 (19a 명세 1-3 — 사용자가 넣음).
    /// </summary>
    [MenuItem("SuHan/Apply Mood Lighting To 4~12")]
    public static void ApplyMoodLighting()
    {
        if (!MissionMapInstaller.TryOpenScene(Spec, out Scene scene))
            return;

        Transform root = MissionMapInstaller.FindOrCreateRoot(scene);
        string result = MoodLightingInstaller.Apply(scene, root);
        MissionMapInstaller.SaveScene(scene);

        Debug.Log($"[Map412MissionInstaller] {result}");
    }

    /// <summary>
    /// 19b SB9: 4~12 의 ithappy 바닥 · 벽 · 천장 "Color" 칸을 내 표면 재질 (설정 파일의 지금 느낌 — 기본 P 깨끗한 칠) 로 바꾸고,
    /// 바닥 위 격자 칸마다 반사 프로브를 놓고 저장한다. 다른 모델 · 라이트 · 미션은 건드리지 않는다. 다시 실행해도 안전 (프로브는 다시 놓음).
    /// 설정 파일 surfaceOn 을 끄고 돌리면 원래 재질로 되돌린다. SSAO 는 공유 렌더러라 읽기만 해서 경고 (19b 명세 SB13 — 사용자가 넣음).
    /// </summary>
    [MenuItem("SuHan/Apply Surface Look To 4~12")]
    public static void ApplySurfaceLook()
    {
        if (!MissionMapInstaller.TryOpenScene(Spec, out Scene scene))
            return;

        Transform root = MissionMapInstaller.FindOrCreateRoot(scene);
        string result = SurfaceLookInstaller.Apply(scene, root);
        MissionMapInstaller.SaveScene(scene);

        Debug.Log($"[Map412MissionInstaller] {result}");
    }

    // 19b SB12: 느낌만 바꾸기 — 재질 3개 숫자만 다시 쓴다 (씬을 열거나 저장하지 않음 · Play 중에도 바로 바뀜)
    [MenuItem("SuHan/Surface Look/P 깨끗한 칠")]
    public static void SurfaceLookPaint() => Debug.Log("[Map412MissionInstaller] " + SurfaceLookInstaller.SetLook(SurfaceLook.Paint));

    [MenuItem("SuHan/Surface Look/B 조금 쓴 시설")]
    public static void SurfaceLookUsed() => Debug.Log("[Map412MissionInstaller] " + SurfaceLookInstaller.SetLook(SurfaceLook.Used));

    [MenuItem("SuHan/Surface Look/C 오래 쓴 시설")]
    public static void SurfaceLookWorn() => Debug.Log("[Map412MissionInstaller] " + SurfaceLookInstaller.SetLook(SurfaceLook.Worn));
}
