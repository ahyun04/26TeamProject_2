using System;
using UnityEngine;

namespace TrustNoOne.Gimmicks
{
    /// <summary>
    /// 아이템 떨굼 자리 규칙 (엔진 밖 순수 클래스 — dotnet 테스트 T92).
    /// [역할] 떨굴 자리가 "1층 바닥"인가 · 아니면 가장 가까운 1층 점까지 얼마나 옮길까 · 안내 문구.
    /// [이유] 플레이 테스트 피드백 — 무중력이 끝나 선반 · 컨테이너 꼭대기(약 2.3 m)에 내려앉은 뒤 기믹 아이템을 떨구면 바닥에서 주울 수 없음.
    ///  사용자 "그 선반 위에 올라가는건 상관없는데 드랍만 안되게 하면 될거같아 위로 올라갈수있는 윗면 다" → 올라가는 건 두고 떨굼만 막는다.
    ///  "1층 바닥" = 6b 에서 구운 1층 NavMesh (지면 −0.5 ~ +2.0 m — 2.3 m 꼭대기는 빠짐, 0.8 · 1.5 m 단상은 들어감) 위.
    ///  단, 범위 위쪽 끝보다 높은 물체(4~12 Shelf 2.195 m)는 굽기 때 끝에서 잘려 그 윗면이 걷는 면(2.25 m)으로 구워짐 → 범위 끝 근처 NavMesh 는 바닥이 아님 (ZG147 — 테스트 후 추가)
    /// [근거] 17f 명세 9장 ZG140 ~ ZG144 (사용자 "A로 하자" · 짧은 설계 "이대로 진행해줘"), 6b 명세 NS3. 기획서에는 관련 문장 없음
    /// </summary>
    public static class DropFloorRules
    {
        /// <summary>내려앉을 자리에서 이 거리(m) 안에 1층 NavMesh 점이 있어야 바닥 — NavMesh 가 벽에서 0.5 m(사람 반지름) 떨어져 구워져서 여유 (Claude 제안 — ZG141)</summary>
        public const float FloorSnapRadius = 0.6f;

        /// <summary>내려앉을 자리와 그 NavMesh 점의 높이 차(m) 한도 — 2.3 m 꼭대기는 넘고 바닥 굴곡은 들어오게 (Claude 제안 — ZG141)</summary>
        public const float FloorHeightTolerance = 0.5f;

        /// <summary>죽을 때 떨굼: 가장 가까운 1층 점을 찾는 거리(m) (Claude 제안 — ZG143)</summary>
        public const float RescueRadius = 6f;

        /// <summary>팀원 ItemBase 떨굼 광선과 같은 값 — 발 위 1 m 에서 아래로 (dropRayHeight 기본 1 · 프리팹 10개 모두 1)</summary>
        public const float RayStartHeight = 1f;

        /// <summary>팀원 ItemBase 떨굼 광선과 같은 값 — 발 아래 10 m 까지 (dropGroundDistance 기본 10 · 프리팹 10개 모두 10)</summary>
        public const float RayDistance = 10f;

        /// <summary>안내 문구가 떠 있는 시간(초) (Claude 제안 — ZG142)</summary>
        public const float RefusedSeconds = 2f;

        /// <summary>떨굼을 막았을 때 내 화면 안내 (Claude 제안 — ZG142)</summary>
        public const string RefusedText = "여기서는 내려놓을 수 없습니다";

        /// <summary>
        /// NavMesh 굽기 범위 위쪽 끝에서 이 거리(m) 아래보다 높은 NavMesh 점은 "잘려서 생긴 면" — 바닥 아님 (ZG147, Claude 제안).
        /// 구운 파일에서 잰 값: 4~12 범위 끝 2.0 m, Shelf 꼭대기 잘린 면 2.25 m · 다른 큰 물체 2.42 m, 진짜 바닥 0.08 m
        /// </summary>
        public const float ClippedTopMargin = 0.1f;

        /// <summary>죽을 때 떨굼: 옮길 자리를 찾는 고리 간격(m) (ZG147, Claude 제안 — 찾기 반경 1.1 m 보다 촘촘하게)</summary>
        public const float RescueStep = 0.5f;

        /// <summary>죽을 때 떨굼: 고리마다 찾는 방향 수 (ZG147, Claude 제안)</summary>
        public const int RescueDirections = 8;

        /// <summary>
        /// 내려앉을 자리 point 가 1층 바닥인가 (ZG141). 씬에 NavMesh 가 아예 없으면 늘 참 (테스트 씬 · 대기실 — 막지 않음).
        /// 있으면: point 가까이(FloorSnapRadius)에서 찾은 점 nearest 가 수평 FloorSnapRadius · 높이 FloorHeightTolerance 안일 때만. NaN · 무한이면 거짓
        /// </summary>
        public static bool IsFloor(bool hasNavMesh, bool sampled, Vector3 point, Vector3 nearest)
        {
            if (!hasNavMesh)
                return true;

            if (!sampled || !IsFinite(point) || !IsFinite(nearest))
                return false;

            float dx = nearest.x - point.x;
            float dz = nearest.z - point.z;
            float horizontal = Mathf.Sqrt(dx * dx + dz * dz);
            return horizontal <= FloorSnapRadius && Mathf.Abs(nearest.y - point.y) <= FloorHeightTolerance;
        }

        /// <summary>
        /// IsFloor 에 굽기 범위 위쪽 끝 bakeTop (월드 높이) 을 더한 판정 (ZG147): 찾은 NavMesh 점이 잘려서 생긴 면이면 바닥 아님.
        /// bakeTop 이 무한 · NaN 이면 (범위를 모름) 예전 판정 그대로. NavMesh 가 없는 씬은 늘 참
        /// </summary>
        public static bool IsFloor(bool hasNavMesh, bool sampled, Vector3 point, Vector3 nearest, float bakeTop)
        {
            if (!hasNavMesh)
                return true;

            return IsFloor(true, sampled, point, nearest) && IsBelowBakeTop(nearest.y, bakeTop);
        }

        /// <summary>NavMesh 점 높이 y 가 굽기 범위 위쪽 끝 bakeTop 에서 ClippedTopMargin 아래 이하인가 (ZG147). bakeTop 이 무한 · NaN 이면 참, y 가 NaN · 무한이면 거짓</summary>
        public static bool IsBelowBakeTop(float y, float bakeTop)
        {
            if (float.IsNaN(y) || float.IsInfinity(y))
                return false;

            if (float.IsNaN(bakeTop) || float.IsInfinity(bakeTop))
                return true;

            return y <= bakeTop - ClippedTopMargin;
        }

        /// <summary>
        /// 죽을 때 옮길 자리를 찾는 높이 = 굽기 범위 가운데 (ZG147). 4~12 는 0.75 m — 바닥 0.08 · 단상 0.8 · 1.5 m 는 찾기 반경(1.1 m) 안,
        /// 잘린 면 2.25 m 는 밖이라 선반 바로 위에서 찾아도 잘린 면을 고르지 않는다
        /// </summary>
        public static float SampleHeight(float bakeBottom, float bakeTop)
        {
            return (bakeBottom + bakeTop) * 0.5f;
        }

        /// <summary>
        /// 죽을 때 옮길 자리를 찾을 수평 차이들, 가까운 순 (ZG147): 제자리 다음 RescueStep 간격 고리(RescueRadius 까지)마다 RescueDirections 방향.
        /// 6 m · 0.5 m · 8 방향 = 1 + 12 × 8 = 97 개
        /// </summary>
        public static Vector3[] RescueOffsets()
        {
            int rings = (int)Math.Round(RescueRadius / RescueStep);
            Vector3[] offsets = new Vector3[1 + rings * RescueDirections];
            int n = 1;

            for (int ring = 1; ring <= rings; ring++)
            {
                for (int d = 0; d < RescueDirections; d++)
                {
                    float angle = d * 2f * Mathf.PI / RescueDirections;
                    offsets[n++] = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (ring * RescueStep);
                }
            }

            return offsets;
        }

        /// <summary>
        /// 죽을 때 떨굼 (ZG143): 바닥이면 0 (그대로). 아니고 가까운 1층 점 floorPoint 를 찾았으면 발 위치 feet 에서 그 점까지 차이 —
        /// 팀원 ItemBase.Unequip(더할 차이) 에 넣으면 그 점 위 1 m 에서 아래로 광선을 쏴 바닥에 놓인다. 못 찾았거나 NaN 이면 0
        /// </summary>
        public static Vector3 OffsetToFloor(bool isFloor, bool found, Vector3 feet, Vector3 floorPoint)
        {
            if (isFloor || !found || !IsFinite(feet) || !IsFinite(floorPoint))
                return Vector3.zero;

            return floorPoint - feet;
        }

        private static bool IsFinite(Vector3 v)
        {
            return !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) || float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z));
        }
    }
}
