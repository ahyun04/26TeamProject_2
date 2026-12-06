using UnityEngine;

/// <summary>
/// 메인 화면 우주 배경(Skybox)을 천천히 회전시킨다.
/// Skybox 재질의 _Rotation 값을 바꾸는 방식이며, 원본 재질 파일은 건드리지 않고 복사본을 쓴다.
/// (Skybox/Panoramic, Skybox/6 Sided, Skybox/Cubemap 셰이더 모두 _Rotation 을 가진다)
/// 이 오브젝트가 있는 씬을 벗어나면 함께 사라지므로 따로 멈출 필요가 없다.
/// </summary>
public class SkyboxRotator : MonoBehaviour
{
    [SerializeField, Tooltip("1초에 돌아가는 각도. 0.5 이면 12분에 한 바퀴")]
    private float degreesPerSecond = 0.5f;

    private static readonly int rotationId = Shader.PropertyToID("_Rotation");

    private Material instance; //원본을 바꾸지 않기 위한 복사본
    private float rotation;     //현재 회전 각도 (0~360)

    private void Awake()
    {
        Material source = RenderSettings.skybox;
        if (source == null || !source.HasProperty(rotationId))
        {
            Debug.LogWarning("[SkyboxRotator] Lighting > Environment 에 Skybox Material 이 없거나 회전을 지원하지 않는 재질입니다.");
            enabled = false;
            return;
        }

        instance = new Material(source);
        RenderSettings.skybox = instance;
        rotation = instance.GetFloat(rotationId);
    }

    private void Update()
    {
        rotation = Mathf.Repeat(rotation + degreesPerSecond * Time.deltaTime, 360f);
        instance.SetFloat(rotationId, rotation);
    }

    private void OnDestroy()
    {
        if (instance != null) Destroy(instance);
    }
}