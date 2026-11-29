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
/// </summary>
public static class GasVoiceInstaller
{
    /// <summary>새로 만들 때의 오브젝트 이름</summary>
    public const string ManagerName = "GasVoiceManager";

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

        Ensure(parent, out bool created);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        Debug.Log($"[GasVoiceInstaller] 혼자 테스트 씬: 가스 피폭 관리자 {(created ? "새로 만듦" : "있음 (없는 컴포넌트만)")} · 부모 {(parent != null ? parent.name : "씬 맨 위")}");
    }

    private static T GetOrAdd<T>(GameObject target) where T : Component
    {
        T component = target.GetComponent<T>();
        return component != null ? component : target.AddComponent<T>();
    }
}
