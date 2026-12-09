using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public class GestureWheelGraphicComponent : MaskableGraphic
{
    [SerializeField, Range(2, 12)] private int slotCount = 8; //기획 예시처럼 나눌 원형 구역 수
    [SerializeField, Range(0.1f, 0.8f)] private float innerRadiusRatio = 0.44f; //가운데 이름 영역의 비율
    [SerializeField] private Color selectedColor = new Color(0.1f, 0.6f, 0.92f, 0.95f); //선택 가능한 구역의 호버 색상
    [SerializeField] private Color emptyColor = new Color(0.04f, 0.07f, 0.1f, 0.8f); //미등록 구역의 배경

    internal int count => slotCount;

    internal void setSlotCount(int count)
    {
        slotCount = Mathf.Clamp(count, 2, 12);
        SetVerticesDirty();
    }

    internal Vector2 slotOffset(int slot, float radius)
    {
        return directionAt(slot * 2f * Mathf.PI / slotCount) * radius;
    }

    private int[] equipment;

    internal void setEquipment(int[] slots)
    {
        equipment = slots;
        SetVerticesDirty();
    }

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

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        float outer = Mathf.Min(rectTransform.rect.width, rectTransform.rect.height) * 0.5f;
        float inner = outer * innerRadiusRatio;
        float ringWidth = outer - inner;
        if (ringWidth <= 0.01f || slotCount < 2) return;

        Vector2 center = rectTransform.rect.center;
        float section = 2f * Mathf.PI / slotCount;
        const float gap = 0.7f * Mathf.Deg2Rad;
        const int steps = 16;
        for (int slot = 0; slot < slotCount; slot++)
        {
            bool selected = slot == selectedSlot;
            bool equipped = equipment != null && slot < equipment.Length && equipment[slot] != 0;
            Color32 fill = selected ? selectedColor : equipped ? color : emptyColor;
            Color32 edge = selected
                ? new Color32(129, 215, 255, 255)
                : new Color32(102, 129, 153, 220);
            float stroke = Mathf.Min(ringWidth * 0.18f, Mathf.Clamp(outer * 0.011f, 1.25f, 2.5f) * (selected ? 1.45f : 1f));
            float a = slot * section - section * 0.5f + gap;
            float b = a + section - 2f * gap;
            float innerInset = Mathf.Min((b - a) * 0.2f, Mathf.Asin(Mathf.Clamp01(stroke / (inner + stroke))));
            float outerInset = Mathf.Min((b - a) * 0.2f, Mathf.Asin(Mathf.Clamp01(stroke / (outer - stroke))));

            // The inset stays inside this slot, so adjacent edges never overlap or alter the hit area.
            int first = mesh.currentVertCount;
            for (int step = 0; step <= steps; step++)
            {
                float t = (float)step / steps;
                float angle = Mathf.Lerp(a, b, t);
                Vector2 direction = directionAt(angle);
                Vector2 innerPoint = center + directionAt(Mathf.Lerp(a + innerInset, b - innerInset, t)) * (inner + stroke);
                Vector2 outerPoint = center + directionAt(Mathf.Lerp(a + outerInset, b - outerInset, t)) * (outer - stroke);
                mesh.AddVert(center + direction * inner, edge, Vector2.zero);
                mesh.AddVert(innerPoint, edge, Vector2.zero);
                mesh.AddVert(outerPoint, edge, Vector2.zero);
                mesh.AddVert(center + direction * outer, edge, Vector2.zero);
                mesh.AddVert(innerPoint, fill, Vector2.zero);
                mesh.AddVert(outerPoint, fill, Vector2.zero);
                if (step == 0) continue;

                int prev = mesh.currentVertCount - 12;
                int next = prev + 6;
                addQuad(mesh, prev, prev + 1, next + 1, next); // Inner arc.
                addQuad(mesh, prev + 2, prev + 3, next + 3, next + 2); // Outer arc.
                addQuad(mesh, prev + 4, prev + 5, next + 5, next + 4); // Sector fill.
            }

            // Cap the two radial edges without putting a second translucent layer over the fill.
            addQuad(mesh, first, first + 3, first + 2, first + 1);
            int last = first + steps * 6;
            addQuad(mesh, last, last + 1, last + 2, last + 3);
        }
    }

    private static Vector2 directionAt(float angle) => new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));

    private static void addQuad(VertexHelper mesh, int a, int b, int c, int d)
    {
        mesh.AddTriangle(a, b, c);
        mesh.AddTriangle(a, c, d);
    }
}
