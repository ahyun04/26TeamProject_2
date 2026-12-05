using UnityEngine;

namespace TrustNoOne.Gimmicks
{
    /// <summary>(17 테스트 후) 무중력 시체 상태 — 없음 = 평소 시체 (팀원 이동 부품이 멈춰 둠) · 떠 있음 · 떨어지는 중 (ZG132)</summary>
    public enum ZeroGCorpseState : byte
    {
        None = 0,
        Floating = 1,
        Settling = 2,
    }

    /// <summary>
    /// 무중력 시체 규칙 (엔진 밖 순수 클래스 — dotnet 테스트 T90).
    /// [역할] 시체 상태 넘기기 · 떠다니기 시작 속도 · 막혔을 때 튕김.
    /// [이유] 플레이 테스트 피드백 "무중력 상태에서 죽으면 둥둥 떠다니는거랑 무중력 끝나면 땅으로 떨어지게" —
    ///  예전에는 죽으면 그 자리에서 이동 부품을 꺼 공중에 얼어붙었고, 무중력이 끝나도 꺼진 채라 공중에 남았다 (17a ZG14 · 17c ZG76).
    ///  무중력 이동 부품(ZeroGMovement)이 시체를 맡는 동안의 판정만 여기 모아 엔진 밖에서 검사한다.
    /// [근거] 17f 명세 9장 ZG132 ~ ZG138 (사용자 결정 B "바닥에 있던 시체도 같이 떠오름" · 짧은 설계 "이대로 진행해줘"). 기획서에는 죽음 문장 없음
    /// </summary>
    public static class ZeroGCorpse
    {
        /// <summary>떠다니는 시체의 가장 빠른 속력 (m/s) — 달리다 죽어도 시체가 날아가지 않게 (Claude 제안 — ZG134)</summary>
        public const float MaxSpeed = 1.5f;

        /// <summary>떠다니는 시체의 가장 느린 속력 (m/s) — 이보다 느리면 사람마다 정해진 방향으로 이 속력 (늘 천천히 흘러감 — Claude 제안, ZG134)</summary>
        public const float MinSpeed = 0.3f;

        /// <summary>막힌 방향 성분을 반대로 돌릴 때 남는 비율 — 절반 (Claude 제안 — ZG135)</summary>
        public const float Bounce = 0.5f;

        /// <summary>떨어지는 중 최대 시간 (초) — 바닥으로 못 보는 면(책상 모서리 · 비탈)에 걸려도 이만큼 지나면 평소 시체로 (Claude 제안 — ZG136)</summary>
        public const float SettleLimit = 3f;

        /// <summary>
        /// 움직이는 동안 시체 캡슐 층 = 2 (Unity 기본 Ignore Raycast). 플레이어 캡슐(층 0)이 부딪히는 층은 Default 뿐이라 산 사람이 시체를 지나가고,
        /// 살인마 공격(DefaultRaycastLayers — 층 2 뺌) · CCTV 눈(층 0 만)이 시체에 막히지 않는다 (Claude 제안 — ZG137)
        /// </summary>
        public const int MovingLayer = 2;

        /// <summary>
        /// 이번 틱 시체 상태 (ZG132 · ZG133).
        /// 살아 있으면 없음. 무중력 이동 단계(되돌기 빼고)면 떠 있음 — 무중력 중에 죽은 몸도, 바닥에 있던 시체도 (사용자 결정 B).
        /// 떠 있다가 되돌기(59 ~ 60초)나 무중력 끝이 되면 떨어지는 중 → 바닥에 닿거나 SettleLimit 초가 지나면 없음.
        /// 없음인 시체가 되돌기 중이고 공중이면 (되돌기에 막 죽음) 떨어지는 중. 평소 단계의 없음은 그대로 (팀원 코드 몫)
        /// </summary>
        public static ZeroGCorpseState Next(ZeroGCorpseState state, bool dead, bool zeroG, bool falls, bool grounded, float settleSeconds)
        {
            if (!dead)
                return ZeroGCorpseState.None;

            if (zeroG && !falls)
                return ZeroGCorpseState.Floating;

            if (state == ZeroGCorpseState.Floating)
                return ZeroGCorpseState.Settling;

            if (state == ZeroGCorpseState.Settling)
                return grounded || !(settleSeconds < SettleLimit) ? ZeroGCorpseState.None : ZeroGCorpseState.Settling;   // NaN 도 끝

            return zeroG && !grounded ? ZeroGCorpseState.Settling : ZeroGCorpseState.None;
        }

        /// <summary>
        /// 떠다니기 시작 속도 (ZG134): 살아 있던 관성 → 최대 MaxSpeed 로 자름. MinSpeed 보다 느리면 (바닥 시체는 0)
        /// 사람마다 정해진 수평 방향 × MinSpeed — 방향 = 17d 흔들림 시작점 규칙(ZeroGFloat.PhaseFor) × 360° (모든 PC 가 같은 값). NaN · 무한이면 0 으로 봄
        /// </summary>
        public static Vector3 StartVelocity(Vector3 inherited, uint id)
        {
            if (!IsFinite(inherited))
                inherited = Vector3.zero;

            float speed = inherited.magnitude;

            if (speed > MaxSpeed)
                return inherited * (MaxSpeed / speed);

            if (speed >= MinSpeed)
                return inherited;

            float angle = ZeroGFloat.PhaseFor(id) * 2f * Mathf.PI;
            return new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * MinSpeed;
        }

        /// <summary>
        /// 막혔을 때 튕김 (ZG135): blocked = 지난 틱에 넣은 이동 − 실제 이동 (ZeroGMotion.Blocked). 그 방향으로 가던 성분을
        /// 반대로 Bounce 만큼 남긴다 (벽 · 천장 · 바닥 · 산 사람). 막힘이 없거나 그 방향으로 가지 않던 속도는 그대로. 그 밖에는 감속 없음. NaN · 무한이면 0
        /// </summary>
        public static Vector3 Rebound(Vector3 velocity, Vector3 blocked)
        {
            if (!IsFinite(velocity))
                return Vector3.zero;

            if (!IsFinite(blocked) || blocked.sqrMagnitude < 1e-8f)
                return velocity;

            Vector3 normal = blocked.normalized;
            float into = Vector3.Dot(velocity, normal);

            if (into <= 0f)
                return velocity;

            return velocity - normal * (into * (1f + Bounce));
        }

        /// <summary>테스트 · 로그 글자 (ZG138): 없음 · 떠 있음 · 떨어지는 중</summary>
        public static string Describe(ZeroGCorpseState state)
        {
            switch (state)
            {
                case ZeroGCorpseState.Floating: return "떠 있음";
                case ZeroGCorpseState.Settling: return "떨어지는 중";
                default: return "없음";
            }
        }

        private static bool IsFinite(Vector3 v)
        {
            return !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) || float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z));
        }
    }
}
