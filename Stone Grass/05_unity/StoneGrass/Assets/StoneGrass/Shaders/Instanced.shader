// StoneGrass/Instanced: draws N copies of a mesh from a StructuredBuffer<float4x4> (Graphics.RenderMeshPrimitives, no per-frame
// object work). Used for the 18432 grass blades, the 360 tower blocks, the flying blocks and the sell blocks.
//  _Mats[_Base + instance] = object-to-world matrix. With _UseCols the last row holds the instance colour (r, g, b) in sRGB.
//  _Parent = extra matrix applied after _Mats (the tower blocks are stored in trolley space; identity for everything else).
Shader "StoneGrass/Instanced"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        [Gamma] _Color ("Colour (sRGB)", Color) = (1,1,1,1)
        _Lit ("Lit (Lambert)", Float) = 0
        _VCMode ("Vertex colour mode", Float) = 0
        _UseTex ("Use texture", Float) = 0
        _UseCols ("Colour in matrix last row", Float) = 0
        _Base ("First instance", Float) = 0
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
            #pragma target 4.5
            #include "StoneGrass.hlsl"

            StructuredBuffer<float4x4> _Mats;
            float4x4 _Parent;

            struct Attributes { float3 pos : POSITION; float3 nrm : NORMAL; float2 uv : TEXCOORD0; float4 col : COLOR; };
            struct Varyings { float4 posCS : SV_POSITION; float2 uv : TEXCOORD0; float3 nrm : TEXCOORD1; float4 col : COLOR; };

            Varyings vert(Attributes v, uint iid : SV_InstanceID)
            {
                float4x4 m = _Mats[iid + (uint)_Base];
                float4 icol = float4(1, 1, 1, 1);
                if (_UseCols > 0.5) { icol = float4(m[3].xyz, 1); m[3] = float4(0, 0, 0, 1); }
                float3 w = mul(_Parent, mul(m, float4(v.pos, 1))).xyz;
                Varyings o;
                o.posCS = TransformWorldToHClip(w);
                o.uv = v.uv;
                o.nrm = mul((float3x3)_Parent, mul((float3x3)m, v.nrm));
                o.col = v.col * icol;
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return SG_Frag(i.col, i.uv, i.nrm); }
            ENDHLSL
        }
    }
}
