using UnityEngine;

namespace TrustNoOne.Gimmicks
{
    /// <summary>
    /// [역할] 무중력 버튼 자리 하나 (씬 오브젝트 — 네트워크 아님). 자식 버튼 그림을 켜고 끈다. 자리 위치 = 이 오브젝트 위치 (바닥 높이).
    ///  관리자(ZeroGEventManager)가 [Networked] 자리 번호를 보고 모든 PC 에서 SetShown 을 부른다.
    /// [이유] 접근법 A — 버튼마다 네트워크 오브젝트를 두지 않고, 밟음은 호스트가 위치로 판정한다 (17f 명세 ZG119).
    ///  그림은 프리팹 자식이라 나중에 모델로 바꿔 끼워도 이 부품은 그대로 (ZG124).
    /// [근거] 기획서 0장 "하단 사진 빨간 위치 바닥에 버튼 생성" — 17f 명세 ZG119 · ZG124 · ZG125 (메뉴 SuHan/Install Zero-G To 4~12 · Build Zero-G Test Scene 이 놓는다)
    /// </summary>
    public class ZeroGButtonSpot : MonoBehaviour
    {
        [Tooltip("버튼 그림 (자식 프리팹 ZeroGButton). 비어 있으면 첫 자식")]
        [SerializeField] private GameObject visual;

        private bool shown;
        private bool initialized;

        /// <summary>바닥 위 버튼 가운데 (밟음 판정 기준)</summary>
        public Vector3 Position => transform.position;

        /// <summary>그림 켜기 · 끄기 (바뀔 때만 — 매 프레임 불러도 됨)</summary>
        public void SetShown(bool value)
        {
            if (initialized && shown == value)
                return;

            GameObject target = Visual;

            if (target != null)
                target.SetActive(value);

            shown = value;
            initialized = true;
        }

        private GameObject Visual
        {
            get
            {
                if (visual == null && transform.childCount > 0)
                    visual = transform.GetChild(0).gameObject;

                return visual;
            }
        }
    }
}
