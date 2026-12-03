using System.Collections;
using UnityEngine;

namespace TrustNoOne.Gimmicks
{
    /// <summary>
    /// [역할] 19b 반사 프로브 묶음에 붙어, 판 시작 뒤 묶음 안 반사 프로브를 두 번 다시 찍는다 (2 프레임 뒤 · 1초 뒤).
    /// [이유] 프로브를 판 시작 순간(OnAwake)에 찍으면 바닥이 파랗게 · 구역마다 어색하게 비쳤다. 측정판으로 껐다 켜서
    ///  다시 찍으면 사라져, 프로브를 코드로 찍기(ViaScripting)로 바꾸고 이 부품이 씬이 다 켜진 뒤에 찍는다.
    ///  두 번째 촬영은 첫 촬영으로 생긴 반사를 서로 비추게 한다 (반사 속 바닥이 하늘 대신 방을 비춤).
    ///  각 컴퓨터 화면에서 따로 돈다 (꾸미기 — 동기화 없음). 시간 멈춤(timeScale)과 상관없이 실제 시간으로 기다린다.
    /// [근거] 19b 명세 SB22 · 19d 명세 SM9 (사용자 "2번을 껏다 키니까 증상이 사라졌네" → "A로 하자" — 시작 뒤 다시 찍기). 시점은 SurfaceLookRules
    /// </summary>
    public class MoodProbeRefresh : MonoBehaviour
    {
        private IEnumerator Start()
        {
            for (int i = 0; i < SurfaceLookRules.ProbeRefreshFirstFrames; i++)
                yield return null;
            Refresh(1);

            yield return new WaitForSecondsRealtime(SurfaceLookRules.ProbeRefreshSecondSeconds);
            Refresh(2);
        }

        // 켜진 프로브만 찍는다 (측정판 2 로 꺼 둔 프로브는 건너뜀)
        private void Refresh(int pass)
        {
            int count = 0;
            foreach (ReflectionProbe probe in GetComponentsInChildren<ReflectionProbe>(false))
            {
                if (!probe.isActiveAndEnabled)
                    continue;
                probe.RenderProbe();
                count++;
            }
            Debug.Log("[MoodProbeRefresh] " + SurfaceLookRules.DescribeRefresh(count, pass, SurfaceLookRules.ProbeRefreshPasses));
        }
    }
}
