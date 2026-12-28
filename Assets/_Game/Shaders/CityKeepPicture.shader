// Copies the picture (pass 0) and the distance of everything (pass 1) for the reflections of the next frame. See CityReflections.cs.
Shader "Hidden/CityGame/KeepPicture"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            Name "Picture"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            half4 Frag(Varyings input) : SV_Target
            {
                half3 c = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, input.texcoord, 0).rgb;
                // A broken pixel would stay in the mirror for ever.
                c = any(isnan(c)) || any(isinf(c)) ? half3(0, 0, 0) : c;
                return half4(clamp(c, 0.0h, 24.0h), 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Distance"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float4 Frag(Varyings input) : SV_Target
            {
                float z = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, input.texcoord, 0).r;
                return float4(LinearEyeDepth(z, _ZBufferParams), 0, 0, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
