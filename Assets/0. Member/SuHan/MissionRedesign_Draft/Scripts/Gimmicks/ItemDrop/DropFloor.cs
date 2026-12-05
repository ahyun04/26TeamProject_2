using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace TrustNoOne.Gimmicks
{
    /// <summary>
    /// 아이템 떨굼 자리 검사 (엔진 연결 — 팀원 PlayerItemController 가 부른다).
    /// [역할] 플레이어가 지금 떨구면 아이템이 내려앉을 자리를 팀원 ItemBase 와 같은 광선으로 찾고, 그 자리가 1층 NavMesh 바닥인지 본다 (DropFloorRules).
    ///  죽을 때 떨굼은 가장 가까운 1층 점까지의 차이를 돌려준다. 막았을 때 내 화면 안내 2초 (DropRefusedNotice).
    /// [이유] 사용자 "드랍만 안되게 하면 될거같아 위로 올라갈수있는 윗면 다" — 떨굼은 전부 팀원 코드(G → RPC → DropCurrentItem → ItemBase.Unequip)라
    ///  판정만 내 폴더에 두고, 팀원 파일에는 이 함수를 부르는 몇 줄만 넣는다 (팀 규칙 — 바꿀 내용은 17f 명세 9장 ZG144).
    ///  NavMesh 는 굽힌 데이터라 모든 PC 가 같은 답 → 본인 PC 에서 미리 막고, 호스트도 다시 확인한다.
    ///  무중력으로 바닥 위에 떠 있으면 광선이 바닥에 맞아 떨굼 가능, 선반 위(서 있든 떠 있든)는 꼭대기에 맞아 막힘
    ///  굽기 범위 위쪽 끝에서 잘려 생긴 면(4~12 Shelf 꼭대기)은 씬의 NavMeshSurface 범위를 읽어 바닥에서 뺀다 (ZG147 — 테스트 후 추가)
    /// [근거] 17f 명세 9장 ZG140 ~ ZG144 · ZG147, 6b 명세 NS3 (1층 NavMesh), 팀원 Scripts/Item/ItemBase.cs getDropPosition (같은 광선)
    /// </summary>
    public static class DropFloor
    {
        /// <summary>팀원 ItemBase 의 떨굼 지면 층 기본값 (dropGroundLayers = 1 — Default)</summary>
        private const int GroundLayers = 1;

        /// <summary>씬에 NavMesh 가 있는지 볼 때 찾는 거리 (m) — 4~12 건물 전체보다 넉넉히</summary>
        private const float AnyNavMeshRadius = 500f;

        private static RaycastHit[] hits = new RaycastHit[16];

        /// <summary>holder 가 지금 떨구면 1층 바닥에 놓이나 — 아니면 떨굼을 막는다 (ZG140 · ZG141). holder 가 없으면 참 (막지 않음)</summary>
        public static bool CanDrop(PhysicsScene physics, Transform holder)
        {
            if (holder == null)
                return true;

            return IsFloorAt(LandingPoint(physics, holder));
        }

        /// <summary>
        /// 죽음 · 탈출 떨굼 (ZG143): 바닥이면 0, 아니면 가장 가까운 1층 점(RescueRadius 안)까지 발에서의 차이 — 팀원 ItemBase.Unequip(차이 + 원래 간격) 에 더한다.
        /// 못 찾으면 0 (예전처럼 그 자리). holder 가 없으면 0
        /// </summary>
        public static Vector3 OffsetToFloor(PhysicsScene physics, Transform holder)
        {
            if (holder == null)
                return Vector3.zero;

            Vector3 landing = LandingPoint(physics, holder);
            bool isFloor = IsFloorAt(landing);
            bool found = false;
            Vector3 floorPoint = landing;

            if (!isFloor)
                found = FindRescuePoint(landing, out floorPoint);

            Vector3 offset = DropFloorRules.OffsetToFloor(isFloor, found, holder.position, floorPoint);

            if (!isFloor)
                Debug.Log($"[DropFloor] {holder.name}: 1층 바닥이 아닌 곳({DescribeHeight(landing)})이라 떨굼을 " +
                          (found ? $"가장 가까운 1층 점({DescribeHeight(floorPoint)})으로 옮김 (ZG143)" : "그 자리에 둠 — 6 m 안에 1층 없음 (ZG143)"));

            return offset;
        }

        /// <summary>떨굼을 막았을 때 내 화면에 2초 안내 (본인 PC 만 — ZG142)</summary>
        public static void ShowRefused()
        {
            DropRefusedNotice.Show();
        }

        /// <summary>
        /// 팀원 ItemBase.getDropPosition 과 같은 방식으로 내려앉을 자리: 발 위 1 m 에서 아래로 11 m, 들고 있는 사람 몸 · 아이템 · 플레이어 · 아래 향한 면은 빼고 가장 가까운 면.
        /// 없으면 발 위치 그대로 (팀원 코드도 그 높이에 둔다)
        /// </summary>
        private static Vector3 LandingPoint(PhysicsScene physics, Transform holder)
        {
            Vector3 position = holder.position;
            Vector3 origin = position + Vector3.up * DropFloorRules.RayStartHeight;
            float distance = DropFloorRules.RayStartHeight + DropFloorRules.RayDistance;
            int count;

            while (true)
            {
                count = physics.Raycast(origin, Vector3.down, hits, distance, GroundLayers, QueryTriggerInteraction.Ignore);

                if (count < hits.Length)
                    break;

                System.Array.Resize(ref hits, hits.Length * 2);
            }

            float nearest = float.PositiveInfinity;

            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hits[i];

                if (hit.collider == null || hit.distance >= nearest || hit.normal.y <= 0f ||
                    hit.collider.transform.IsChildOf(holder) ||
                    hit.collider.GetComponentInParent<ItemBase>() != null ||
                    hit.collider.GetComponentInParent<PlayerMovement>() != null)
                    continue;

                nearest = hit.distance;
                position.y = hit.point.y;
            }

            return position;
        }

        private static bool IsFloorAt(Vector3 point)
        {
            bool hasNavMesh = NavMesh.SamplePosition(point, out _, AnyNavMeshRadius, NavMesh.AllAreas);
            bool sampled = NavMesh.SamplePosition(point, out NavMeshHit hit, DropFloorRules.FloorSnapRadius + DropFloorRules.FloorHeightTolerance, NavMesh.AllAreas);
            float bakeTop = BakeRange(out _, out float top) ? top : float.PositiveInfinity;
            return DropFloorRules.IsFloor(hasNavMesh, sampled, point, sampled ? hit.position : point, bakeTop);
        }

        /// <summary>
        /// 죽을 때 옮길 1층 점 (ZG143 · ZG147). 굽기 범위를 알면 가까운 순 자리마다 범위 가운데 높이에서 찾아, 잘린 면이 아닌 첫 점.
        /// 범위를 모르면 예전처럼 내려앉을 자리에서 RescueRadius 안 가장 가까운 점
        /// </summary>
        private static bool FindRescuePoint(Vector3 landing, out Vector3 floorPoint)
        {
            floorPoint = landing;

            if (!BakeRange(out float bottom, out float top))
            {
                if (!NavMesh.SamplePosition(landing, out NavMeshHit near, DropFloorRules.RescueRadius, NavMesh.AllAreas))
                    return false;

                floorPoint = near.position;
                return true;
            }

            float height = DropFloorRules.SampleHeight(bottom, top);
            float radius = DropFloorRules.FloorSnapRadius + DropFloorRules.FloorHeightTolerance;

            foreach (Vector3 offset in DropFloorRules.RescueOffsets())
            {
                Vector3 candidate = new Vector3(landing.x + offset.x, height, landing.z + offset.z);

                if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, radius, NavMesh.AllAreas) && DropFloorRules.IsBelowBakeTop(hit.position.y, top))
                {
                    floorPoint = hit.position;
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// 씬의 NavMesh 굽기 범위 높이 (월드) — 켜진 NavMeshSurface 중 구운 데이터가 있고 범위 상자(Volume)로 모은 것들의 가장 낮은 · 높은 모서리 (ZG147).
        /// 없으면 거짓 (테스트 씬 · 대기실 — 예전 판정)
        /// </summary>
        private static bool BakeRange(out float bottom, out float top)
        {
            bottom = float.PositiveInfinity;
            top = float.NegativeInfinity;

            foreach (NavMeshSurface surface in NavMeshSurface.activeSurfaces)
            {
                if (surface == null || surface.navMeshData == null || surface.collectObjects != CollectObjects.Volume)
                    continue;

                Vector3 half = surface.size * 0.5f;

                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 local = surface.center + new Vector3((corner & 1) != 0 ? half.x : -half.x, (corner & 2) != 0 ? half.y : -half.y, (corner & 4) != 0 ? half.z : -half.z);
                    float y = surface.transform.TransformPoint(local).y;
                    bottom = Mathf.Min(bottom, y);
                    top = Mathf.Max(top, y);
                }
            }

            return top >= bottom;
        }

        private static string DescribeHeight(Vector3 point)
        {
            return $"({point.x:0.0}, {point.y:0.00}, {point.z:0.0})";
        }
    }
}
