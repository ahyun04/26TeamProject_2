using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public class GestureWheelGraphicComponent : MaskableGraphic
{
    [SerializeField, Range(2, 12)] private int slotCount = 8; //기획 예시처럼 나눌 원형 구역 수
    [SerializeField, Range(0.1f, 0.8f)] private float innerRadiusRatio = 0.44f; //가운데 이름 영역의 비율
    [SerializeField] private Color selectedColor = new Color(0.1f, 0.6f, 0.92f, 0.95f); //선택 가능한 구역의 호버 색상
    [SerializeField] private Color emptyColor = new Color(0.04f, 0.07f, 0.1f, 0.8f); //미등록 구역의 배경

    private int selectedSlot = -1; //현재 강조하는 등록 구역

    internal void setSelectedSlot(int slot) //선택이 바뀔 때만 원형 UI 다시 그리기
    {
        if (selectedSlot == slot) return;
        selectedSlot = slot;
        SetVerticesDirty();
    }

    internal int getSlot(Vector2 point) //윗부분을 0번으로 시계 방향 구역 판정
    {
        Vector2 offset = point - rectTransform.rect.center;
        float radius = Mathf.Min(rectTransform.rect.width, rectTransform.rect.height) * 0.5f;
        if (offset.magnitude > radius || offset.magnitude < radius * innerRadiusRatio) return -1;
        float angle = Mathf.Repeat(Mathf.Atan2(offset.x, offset.y) * Mathf.Rad2Deg + 180f / slotCount, 360f);
        return Mathf.FloorToInt(angle / (360f / slotCount));
    }

    protected override void OnPopulateMesh(VertexHelper mesh) //텍스처 확대 없이 해상도에 맞춰 분할 원 그리기
    {
        mesh.Clear();
        float outer = Mathf.Min(rectTransform.rect.width, rectTransform.rect.height) * 0.5f;
        float inner = outer * innerRadiusRatio;
        Vector2 center = rectTransform.rect.center;
        float section = 360f / slotCount;
        const int steps = 16; //각 구역 곡선의 분할 수
        for (int slot = 0; slot < slotCount; slot++)
        {
            Color fill = slot == selectedSlot ? selectedColor : slot == 0 ? color : emptyColor;
            for (int step = 0; step < steps; step++)
            {
                float a = (slot * section - section * 0.5f + 0.7f + (section - 1.4f) * step / steps) * Mathf.Deg2Rad;
                float b = (slot * section - section * 0.5f + 0.7f + (section - 1.4f) * (step + 1) / steps) * Mathf.Deg2Rad;
                Vector2 directionA = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
                Vector2 directionB = new Vector2(Mathf.Sin(b), Mathf.Cos(b));
                int start = mesh.currentVertCount;
                mesh.AddVert(center + directionA * inner, fill, Vector2.zero);
                mesh.AddVert(center + directionA * outer, fill, Vector2.zero);
                mesh.AddVert(center + directionB * outer, fill, Vector2.zero);
                mesh.AddVert(center + directionB * inner, fill, Vector2.zero);
                mesh.AddTriangle(start, start + 1, start + 2);
                mesh.AddTriangle(start, start + 2, start + 3);
            }
        }
    }
}
