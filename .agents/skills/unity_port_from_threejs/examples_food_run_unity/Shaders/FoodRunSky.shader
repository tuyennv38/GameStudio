// Full-screen vertical gradient background (three.js scene.background gradient: skyTop -> skyBottom at 55% -> fog colour).
// Drawn first with no depth, independent of the camera.
Shader "FoodRun/SkyGradient"
{
    Properties
    {
        _Top ("Top", Color) = (0.12, 0.39, 0.84, 1)
        _Mid ("Mid", Color) = (0.29, 0.60, 0.94, 1)
        _Bottom ("Bottom", Color) = (0.84, 0.93, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Background" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Sky"
            Tags { "LightMode"="UniversalForward" }
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Top; half4 _Mid; half4 _Bottom;
            CBUFFER_END

            struct Attributes { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.pos = float4(v.uv.x * 2 - 1, (v.uv.y * 2 - 1) * _ProjectionParams.x, UNITY_RAW_FAR_CLIP_VALUE, 1);
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = 1.0 - i.uv.y; // 0 at the top of the screen, 1 at the bottom
                half3 c = t < 0.55 ? lerp(_Top.rgb, _Mid.rgb, t / 0.55) : lerp(_Mid.rgb, _Bottom.rgb, (t - 0.55) / 0.45);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
