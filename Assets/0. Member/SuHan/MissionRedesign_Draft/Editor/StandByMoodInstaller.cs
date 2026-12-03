using TrustNoOne.Gimmicks;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// [역할 · 에디터 전용, 1클릭 도구] 대기실 씬 StandBy (Assets/Scenes/StandBy.unity) 에 4~12 와 같은 분위기를 넣고 저장한다 (19d).
///  1) 내 루트 "분위기 (대기실 — 19d)" 를 찾거나 만든다 (대기실에는 미션이 없어 미션 루트 이름을 쓰지 않음 — SM5)
///  2) 19a 설치 코드 (MoodLightingInstaller) 를 천장 등 이름 머리 "Point Light" 로 부른다 → 점광원 4개 = 아래로 비추는 실시간 스포트 · 그림자 ·
///     환경광 · 안개 · 내 후처리 볼륨 · 천장 조명판 · 떠다니는 먼지 (설정 파일 MoodLighting_Facility — 4~12 와 같은 파일)
///  3) 19b 설치 코드 (SurfaceLookInstaller) 를 그대로 부른다 → 바닥 · 벽 · 천장 Color 칸 = 내 재질 · 반사 프로브 (설정 파일 SurfaceLook_Facility)
///  다시 실행해도 안전 (19a · 19b 와 같은 규칙). 이미 꺼진 해 빛 · 팀원 Global Volume 은 그대로.
/// [이유] 접근법 — 같은 설치 코드를 그대로 불러 두 씬 모습이 어긋나지 않게 하고, 고르는 이름 머리만 넘긴다 (4~12 메뉴 동작은 그대로).
///  StandBy 는 팀원 씬 — 이 메뉴로만 바꾸고, 실행 뒤 git diff 로 확인한다.
/// [근거] 19d 명세 SM1 (사용자 "그 대기실도 이제 메인 맵에 넣은것처럼") · SM2 (설정 파일 공유 — 사용자 결정 A) · SM3 ~ SM7
/// </summary>
public static class StandByMoodInstaller
{
    /// <summary>내 루트 이름 (씬 맨 위 — 다시 돌리면 이 이름으로 찾음)</summary>
    public const string RootName = "분위기 (대기실 — 19d)";

    private static readonly MissionMapSpec Spec = new MissionMapSpec
    {
        Label = "StandBy",
        ScenePath = "Assets/Scenes/StandBy.unity",
    };

    [MenuItem("SuHan/Apply Mood Lighting To StandBy")]
    public static void Apply()
    {
        if (!MissionMapInstaller.TryOpenScene(Spec, out Scene scene))
            return;

        Transform root = FindOrCreateRoot(scene);
        string mood = MoodLightingInstaller.Apply(scene, root, MoodLightingRules.StandByLightPrefix);
        string surface = SurfaceLookInstaller.Apply(scene, root);
        MissionMapInstaller.SaveScene(scene);

        Debug.Log($"[StandByMoodInstaller] {mood}");
        Debug.Log($"[StandByMoodInstaller] {surface}");
    }

    /// <summary>내 루트를 찾고, 없으면 씬 맨 위에 만든다</summary>
    public static Transform FindOrCreateRoot(Scene scene)
    {
        GameObject root = MissionMapInstaller.FindRoot(scene, RootName);
        if (root == null)
        {
            root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            Debug.Log($"[StandByMoodInstaller] 내 루트 새로 만듦: {RootName}");
        }
        return root.transform;
    }
}
