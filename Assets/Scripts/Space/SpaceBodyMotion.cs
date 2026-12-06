using UnityEngine;

/// <summary>
/// 행성 하나의 움직임. 정해진 방향으로 천천히 오가며 이동하고(반복), 동시에 자전한다.
/// 행성마다 이 스크립트를 붙이고 방향/거리/속도/자전 값을 다르게 주면
/// 서로 다른 방향과 속도로 움직이는 우주 배경이 된다. 먼 행성일수록 속도를 작게 하면 원근감이 생긴다.
/// </summary>
public class SpaceBodyMotion : MonoBehaviour
{
    [Header("이동")]
    [SerializeField, Tooltip("이동하는 방향 (예: 1, 0.2, 0)")]
    private Vector3 moveDirection = Vector3.right;
    [SerializeField, Min(0f), Tooltip("처음 위치에서 한쪽으로 움직이는 최대 거리")]
    private float driftDistance = 2f;
    [SerializeField, Min(1f), Tooltip("한 번 갔다 돌아오는 데 걸리는 시간(초). 클수록 느림")]
    private float driftPeriod = 40f;
    [SerializeField, Tooltip("켜면 행성마다 시작 위치가 달라 한꺼번에 같이 움직이지 않는다")]
    private bool randomizePhase = true;

    [Header("자전")]
    [SerializeField, Tooltip("자전축 (예: 0, 1, 0)")]
    private Vector3 spinAxis = Vector3.up;
    [SerializeField, Tooltip("1초에 자전하는 각도. 음수면 반대 방향")]
    private float spinDegreesPerSecond = 5f;

    private Vector3 origin; //처음 위치
    private float phase;   //이동 시작 위상

    private void Awake()
    {
        origin = transform.localPosition;
        phase = randomizePhase ? Random.value * Mathf.PI * 2f : 0f;
    }

    private void Update()
    {
        float angle = phase + Time.time * (Mathf.PI * 2f / Mathf.Max(1f, driftPeriod));
        transform.localPosition = origin + moveDirection.normalized * (Mathf.Sin(angle) * driftDistance);
        transform.Rotate(spinAxis, spinDegreesPerSecond * Time.deltaTime, Space.Self);
    }
}