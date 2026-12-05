using Fusion;
using TrustNoOne.Gimmicks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// [역할 · 에디터 전용] 가스 피폭 관리자(NetworkObject + GasVoiceManager + GasVoiceView)를 열린 씬에 놓는 공통 단계와
///  혼자 테스트 씬 메뉴 `SuHan/Install Gas Voice To Solo Test`. 18c 의 4~12 설치도 같은 Ensure 를 부른다.
/// [이유] `SuHan/Setup Solo Mission Test` 는 팀원 미니맵 마커를 지우는 문제가 있어 돌리지 않는다 (verification.md 4장 43) —
///  관리자 하나만 놓는 작은 메뉴를 따로 둔다. 프리팹 없는 일반 씬 오브젝트 — 씬을 저장할 때 Fusion 이 씬 오브젝트로 굽는다 (16a 와 같음).
/// [다시 실행해도 안전] 씬 전체에서 이미 있는 관리자를 찾아(꺼진 것 포함) 없는 컴포넌트만 붙인다. 숫자 칸(반경 · 시간)은 건드리지 않는다.
///  새로 만들 때는 암전 관리자와 같은 부모 아래 (없으면 씬 맨 위).
/// [근거] 18a 명세 GV11 · GV18 (접근법 A — 사용자 결정), 16c KB45 "이름으로 찾아 이미 있으면 건드리지 않는다"
/// [18b] 같은 메뉴가 ① 관리자 오브젝트에 혼자 들어 보기(GasVoiceMonitor + AudioSource — 혼자 씬만, Ensure 에는 넣지 않음)
///  ② 내 변형 Player_ZeroG 뿌리(팀원 Recorder 가 있는 곳)에 보내는 부품 GasVoicePitchSender 를 없을 때만 붙인다 (EnsureSender — 18c 도 부른다).
///  [근거] 18b 명세 GV28 · GV32 (접근법 A — 사용자 결정)
/// [플레이 테스트 후 ③] 4~12 설치 InstallTo412Scene — Ensure(관리자 + 화면) + EnsureSender. 들어 보기는 넣지 않는다 (GV32).
///  메뉴 `SuHan/Install Gas Voice To 4~12` 와 `SuHan/Apply Missions To 4~12` 가 부른다 (Map412MissionInstaller).
///  [근거] 18b 명세 GV40 · GV41 — 사용자 피드백 "누수 맞으면 목소리 변조가 안되" (4~12 에 관리자가 없어 피폭 판정이 없었음)
/// </summary>
public static class GasVoiceInstaller
{
    /// <summary>새로 만들 때의 오브젝트 이름</summary>
    public const string ManagerName = "GasVoiceManager";

    /// <summary>18b: 보내는 부품을 붙일 내 변형 (ZeroGInstaller.PlayerVariantPath 와 같은 파일)</summary>
    public const string PlayerVariantPath = ZeroGInstaller.PlayerVariantPath;

    /// <summary>혼자 테스트 씬 (SoloMissionTestSetup.ScenePath 와 같은 파일)</summary>
    public const string SoloScenePath = "Assets/0. Member/SuHan/SuhanTest.unity";

    /// <summary>열린 씬에 관리자가 없으면 parent 아래에 만들고, 있으면 없는 컴포넌트만 붙인다. created = 이번에 새로 만들었나</summary>
    public static GasVoiceManager Ensure(Transform parent, out bool created)
    {
        GasVoiceManager existing = Object.FindFirstObjectByType<GasVoiceManager>(FindObjectsInactive.Include);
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
        GasVoiceManager manager = GetOrAdd<GasVoiceManager>(go);
        GetOrAdd<GasVoiceView>(go);
        return manager;
    }

    /// <summary>GV18: 혼자 테스트 씬에 관리자만 놓고 저장 — 다른 오브젝트는 건드리지 않는다</summary>
    [MenuItem("SuHan/Install Gas Voice To Solo Test")]
    public static void InstallToSoloTest()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        Scene scene = EditorSceneManager.OpenScene(SoloScenePath, OpenSceneMode.Single);

        if (!scene.IsValid())
        {
            Debug.LogError($"[GasVoiceInstaller] 혼자 테스트 씬을 열지 못했습니다: {SoloScenePath}");
            return;
        }

        // 암전 관리자와 같은 부모 — 16a 메뉴가 놓은 "NetworkObjects (씬 배치)" 아래 (없으면 씬 맨 위)
        KillerBlackoutManager blackout = Object.FindFirstObjectByType<KillerBlackoutManager>(FindObjectsInactive.Include);
        Transform parent = blackout != null ? blackout.transform.parent : null;

        GasVoiceManager manager = Ensure(parent, out bool created);
        bool monitorAdded = manager.GetComponent<GasVoiceMonitor>() == null;
        GetOrAdd<GasVoiceMonitor>(manager.gameObject);   // 18b GV32: 혼자 들어 보기 (F11) — AudioSource 는 RequireComponent 로 함께
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        Debug.Log($"[GasVoiceInstaller] 혼자 테스트 씬: 가스 피폭 관리자 {(created ? "새로 만듦" : "있음 (없는 컴포넌트만)")} · 부모 {(parent != null ? parent.name : "씬 맨 위")} · 들어 보기 {(monitorAdded ? "붙임" : "있음")}");

        string sender = EnsureSender();
        Debug.Log($"[GasVoiceInstaller] 변형 Player_ZeroG: 보내는 부품 {sender}");
    }

    /// <summary>
    /// (플레이 테스트 후 ③ — GV40) 실제 맵(열려 있는 4~12)에 관리자를 놓는다 — 부모는 미션 뿌리(root, 암전 · 무중력 관리자와 같은 곳).
    /// 혼자 들어 보기(GasVoiceMonitor)는 넣지 않는다 (GV32 — 실제 판에 테스트 마이크가 들어가지 않게). 저장은 부르는 쪽이 한다.
    /// 돌려주는 값 = 로그 글자
    /// </summary>
    public static string InstallTo412Scene(Transform root)
    {
        GasVoiceManager manager = Ensure(root, out bool created);
        string sender = EnsureSender();
        return $"가스 피폭 관리자 {(created ? "새로 만듦" : "있음 (없는 컴포넌트만)")} · 부모 {(manager.transform.parent != null ? manager.transform.parent.name : "씬 맨 위")} · 변형 Player_ZeroG 보내는 부품 {sender}";
    }

    /// <summary>
    /// 18b GV28: 내 변형 Player_ZeroG 뿌리(팀원 Recorder 와 같은 오브젝트 — 녹음 시작 메시지를 받는 곳)에 GasVoicePitchSender 를 없을 때만 붙이고 저장.
    /// 이미 있으면 파일을 다시 저장하지 않는다. 돌려주는 값 = 로그 글자
    /// </summary>
    public static string EnsureSender()
    {
        GameObject contents = PrefabUtility.LoadPrefabContents(PlayerVariantPath);

        if (contents == null)
        {
            Debug.LogError($"[GasVoiceInstaller] 변형을 열지 못했습니다: {PlayerVariantPath} (`SuHan/Build Zero-G Test Scene` 이 만든다)");
            return "못 붙임 (변형 없음)";
        }

        try
        {
            if (contents.GetComponent<Photon.Voice.Unity.Recorder>() == null)
            {
                Debug.LogError("[GasVoiceInstaller] 변형 뿌리에 팀원 Recorder 가 없어 보내는 부품을 붙이지 않았습니다 (녹음 시작 메시지는 Recorder 오브젝트로만 온다)");
                return "못 붙임 (Recorder 없음)";
            }

            if (contents.GetComponent<GasVoicePitchSender>() != null)
                return "있음 (그대로)";

            contents.AddComponent<GasVoicePitchSender>();
            PrefabUtility.SaveAsPrefabAsset(contents, PlayerVariantPath);
            return "붙임";
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    private static T GetOrAdd<T>(GameObject target) where T : Component
    {
        T component = target.GetComponent<T>();
        return component != null ? component : target.AddComponent<T>();
    }
}
