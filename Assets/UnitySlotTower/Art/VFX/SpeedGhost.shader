// 攻撃速度アップの目印（spec 040 FR-003）: 味方の体の形を1色で描き足す。縁は裏面だけ（_Cull = Front）、残像は表面だけの半透明。
// どちらも体に重なる所には描かない（先に体の形をステンシルへ書いておく）ので、体の色は変わらない。
Shader "UnitySlotTower/Speed Ghost"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (0.3, 0.75, 1, 1)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        [Enum(Off, 0, On, 1)] _ZWrite ("Z Write", Float) = 0
        [Enum(UnityEngine.Rendering.CompareFunction)] _StencilComp ("Stencil Compare", Float) = 6
        [Enum(UnityEngine.Rendering.StencilOp)] _StencilPass ("Stencil Pass", Float) = 0
        _ColorMask ("Color Mask", Float) = 15
        _DepthOffset ("Depth Offset", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite [_ZWrite]
        Cull [_Cull]
        ColorMask [_ColorMask]
        Offset [_DepthOffset], [_DepthOffset]
        Stencil
        {
            Ref 8
            ReadMask 8
            WriteMask 8
            Comp [_StencilComp]
            Pass [_StencilPass]
        }

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
            CBUFFER_END

            float4 Vert(float4 positionOS : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(positionOS.xyz);
            }

            half4 Frag() : SV_Target
            {
                return _Color;
            }
            ENDHLSL
        }
    }
}
