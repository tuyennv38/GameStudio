// StoneGrass/Basic: unlit or Lambert (three.js lights), colour x texture x vertex colour. Blend/ZWrite/ZTest/Cull set from C# (Mats.cs).
Shader "StoneGrass/Basic"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        [Gamma] _Color ("Colour (sRGB)", Color) = (1,1,1,1)
        _Lit ("Lit (Lambert)", Float) = 0
        _VCMode ("Vertex colour mode", Float) = 0
        _UseTex ("Use texture", Float) = 0
        _UseCols ("unused", Float) = 0
        _Base ("unused", Float) = 0
        [HideInInspector] _SrcBlend ("SrcBlend", Float) = 1
        [HideInInspector] _DstBlend ("DstBlend", Float) = 0
        [HideInInspector] _ZWrite ("ZWrite", Float) = 1
        [HideInInspector] _ZTest ("ZTest", Float) = 4
        [HideInInspector] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            ZTest [_ZTest]
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "StoneGrass.hlsl"

            struct Attributes { float3 pos : POSITION; float3 nrm : NORMAL; float2 uv : TEXCOORD0; float4 col : COLOR; };
            struct Varyings { float4 posCS : SV_POSITION; float2 uv : TEXCOORD0; float3 nrm : TEXCOORD1; float4 col : COLOR; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.posCS = TransformObjectToHClip(v.pos);
                o.uv = v.uv; o.nrm = TransformObjectToWorldNormal(v.nrm); o.col = v.col;
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return SG_Frag(i.col, i.uv, i.nrm); }
            ENDHLSL
        }
    }
}
