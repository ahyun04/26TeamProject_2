// 19b 재질 표면 (명세 SB5 · SB6) — URP Lit 앞 패스에 세계 좌표 삼면 투영 무늬(얼룩 · 거칠기 차이 · 긁힘 · 틈 그늘 · 미세 요철)를 더한다.
// 모델 UV 는 팔레트 칸 한 점이라 무늬를 UV 로 붙일 수 없음 (조사: 바닥 · 천장 면 UV 크기 0) → 세계 좌표로 투영
// 재질 숫자는 Lit 의 UnityPerMaterial 칸을 다시 씀 (SRP Batcher 호환 유지):
//  _DetailAlbedoMap_ST.x = 1 m 당 반복 수 · _ClearCoatSmoothness = 큰 얼룩 배율 · _DetailAlbedoMapScale = 얼룩 세기
//  _Parallax = 긁힘 세기 · _ClearCoatMask = 거칠기 차이 · _OcclusionStrength = 틈 그늘 · _DetailNormalMapScale = 요철 세기
#ifndef SUHAN_SURFACE_DETAIL_INCLUDED
#define SUHAN_SURFACE_DETAIL_INCLUDED

half3 SdWeights(half3 n)
{
    half3 w = pow(abs(n), 4.0h);
    return w / max(w.x + w.y + w.z, 1e-4h);
}

half4 SdMask(float3 p, half3 w)
{
    return SAMPLE_TEXTURE2D(_DetailAlbedoMap, sampler_DetailAlbedoMap, p.zy) * w.x
         + SAMPLE_TEXTURE2D(_DetailAlbedoMap, sampler_DetailAlbedoMap, p.xz) * w.y
         + SAMPLE_TEXTURE2D(_DetailAlbedoMap, sampler_DetailAlbedoMap, p.xy) * w.z;
}

// 화이트아웃 섞기 (세 방향 노멀을 면 노멀 위에 얹음)
half3 SdNormal(float3 p, half3 n, half3 w, half scale)
{
    half3 tx = UnpackNormalScale(SAMPLE_TEXTURE2D(_DetailNormalMap, sampler_DetailNormalMap, p.zy), scale);
    half3 ty = UnpackNormalScale(SAMPLE_TEXTURE2D(_DetailNormalMap, sampler_DetailNormalMap, p.xz), scale);
    half3 tz = UnpackNormalScale(SAMPLE_TEXTURE2D(_DetailNormalMap, sampler_DetailNormalMap, p.xy), scale);
    tx = half3(tx.xy + n.zy, abs(tx.z) * n.x);
    ty = half3(ty.xy + n.xz, abs(ty.z) * n.y);
    tz = half3(tz.xy + n.xy, abs(tz.z) * n.z);
    return normalize(tx.zyx * w.x + ty.xzy * w.y + tz.xyz * w.z);
}

void SurfaceDetailFragment(
    Varyings input
    , out half4 outColor : SV_Target0
#ifdef _WRITE_RENDERING_LAYERS
    , out uint outRenderingLayers : SV_Target1
#endif
)
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    SurfaceData surfaceData;
    InitializeStandardLitSurfaceData(input.uv, surfaceData);

#ifdef LOD_FADE_CROSSFADE
    LODFadeCrossFade(input.positionCS);
#endif

    InputData inputData;
    InitializeInputData(input, surfaceData.normalTS, inputData);

    // ── 무늬 ──
    half3 nGeo = normalize(input.normalWS);
    half3 w = SdWeights(nGeo);
    float3 p = input.positionWS * _DetailAlbedoMap_ST.x;
    half4 m = SdMask(p, w);
    half macro = SdMask(p * _ClearCoatSmoothness + 0.37, w).r;
    half grime = saturate(m.r * 0.5 + macro * 0.9 - 0.25) * _DetailAlbedoMapScale;
    half scratch = m.b * _Parallax;
    surfaceData.albedo *= lerp(1.0h, half3(0.55h, 0.53h, 0.5h), saturate(grime));
    surfaceData.albedo = lerp(surfaceData.albedo, saturate(surfaceData.albedo * 1.2h + 0.06h), saturate(scratch));
    surfaceData.smoothness = saturate(surfaceData.smoothness + (m.g - 0.5h) * _ClearCoatMask - grime * 0.35h + scratch * 0.2h);
    surfaceData.occlusion = lerp(1.0h, m.a, _OcclusionStrength);
    inputData.normalWS = SdNormal(p, nGeo, w, _DetailNormalMapScale);

    SETUP_DEBUG_TEXTURE_DATA(inputData, UNDO_TRANSFORM_TEX(input.uv, _BaseMap));
#if defined(_DBUFFER)
    ApplyDecalToSurfaceData(input.positionCS, surfaceData, inputData);
#endif
    InitializeBakedGIData(input, inputData);

    half4 color = UniversalFragmentPBR(inputData, surfaceData);
    color.rgb = MixFog(color.rgb, inputData.fogCoord);
    color.a = OutputAlpha(color.a, IsSurfaceTypeTransparent(_Surface));
    outColor = color;
#ifdef _WRITE_RENDERING_LAYERS
    outRenderingLayers = EncodeMeshRenderingLayer();
#endif
}
#endif
