using UnityEngine;

namespace TrustNoOne.Gimmicks
{
    /// <summary>
    /// [역할] 뒤집힌 동안 공격 판정이 시작되는 눈 자리를 계산하는 순수 규칙 (엔진 밖에서 테스트 — T58).
    ///  팀원 카메라 코드는 처음 생길 때 잰 눈 자리(조준 기준, 발 위 1.3 m)에서 공격 · CCTV 눈 검사 광선을 쏜다.
    ///  뒤집히면 화면의 눈은 몸 가운데(0.7 m)를 중심으로 돌아 발 위 0.1 m 로 오는데(17c ZG73) 광선은 1.3 m 에서 나가
    ///  가까운 상대를 조준해도 캡슐 위로 빗나간다 → 그 틱의 뒤집힌 각도로 돌린 자리를 돌려준다 (17c ZG73 과 같은 회전 — ZeroGFlip.RollAround)
    /// [이유] 사용자 결정 질문 2 A (17e) — 팀원 파일을 고치지 않고 실행 중에만 조준 기준을 맞춘다. 무중력이 끝나면 처음 값.
    /// [근거] 17e 명세 ZG106 · 17c 명세 6장 위험 1 · 시안 Verification~/Plan17/mock17e_aim.png
    /// </summary>
    public static class ZeroGAim
    {
        /// <summary>이 각도(도) 아래는 돌리지 않는다 — 처음 값을 그대로 되돌려 계산 오차가 쌓이지 않게</summary>
        public const float MinRollDegrees = 0.01f;

        /// <summary>다시 쓸 만큼 달라졌다고 보는 거리(m) — 1 mm (매 틱 팀원 칸을 다시 쓰지 않게)</summary>
        public const float ChangeEpsilon = 0.001f;

        /// <summary>
        /// 처음 조준 기준(루트 기준 — 루트는 좌우로만 돈다)을 몸 가운데 높이를 중심으로 앞뒤 축 회전한 자리.
        /// 각도가 0.01° 아래 · NaN · 무한이거나 가운데 높이가 NaN · 음수면 처음 값 그대로.
        /// </summary>
        public static Vector3 Offset(Vector3 baseOffset, float centerHeight, float rollDegrees)
        {
            if (float.IsNaN(rollDegrees) || float.IsInfinity(rollDegrees) || Mathf.Abs(rollDegrees) < MinRollDegrees)
                return baseOffset;

            if (float.IsNaN(centerHeight) || float.IsInfinity(centerHeight) || centerHeight < 0f)
                return baseOffset;

            return ZeroGFlip.RollAround(baseOffset, new Vector3(0f, centerHeight, 0f), rollDegrees);
        }

        /// <summary>지금 값(current)과 쓸 값(next)이 1 mm 넘게 다르거나 next 에 NaN 이 있으면 true</summary>
        public static bool Changed(Vector3 current, Vector3 next)
        {
            if (float.IsNaN(next.x) || float.IsNaN(next.y) || float.IsNaN(next.z))
                return true;

            return (next - current).sqrMagnitude > ChangeEpsilon * ChangeEpsilon;
        }
    }
}
