// The mark of a laid Rune of Warding on the floor (UWWardRuneMarks), for both render paths: a flat quad that adds light to the
// floor below. It glows by itself, so it is seen in the dark, and fades with the distance.
//
// ORDER: after the dungeon (Geometry) and before the sprites (AlphaTest), as the ground shadow: what stands on the mark covers it.
Shader "UW/WardMark"
{
    Properties
    {
        _MainTex ("Strength per texel (red)", 2D) = "black" {}
        _MarkColour ("Colour", Color) = (0.16, 0.29, 0.52, 1)
        _FadeStart ("Distance where it begins to fade", Float) = 256
        _FadeEnd ("Distance where it is gone", Float) = 512
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry+401"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "WardMark"
            Tags { "LightMode" = "UniversalForward" }

            Cull Off
            ZWrite Off
            Offset -1, -1
            Blend One One

            HLSLPROGRAM
            #pragma vertex UWVertex
            #pragma fragment UWFragment
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _MarkColour;
                float _FadeStart;
                float _FadeEnd;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
            };

            Varyings UWVertex(Attributes IN)
            {
                Varyings OUT = (Varyings)0;

                VertexPositionInputs positions = GetVertexPositionInputs(IN.positionOS.xyz);

                OUT.positionCS = positions.positionCS;
                OUT.positionWS = positions.positionWS;
                OUT.uv = IN.uv;

                return OUT;
            }

            half4 UWFragment(Varyings IN) : SV_Target
            {
                half strength = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv).r;
                half near = 1.0h - smoothstep(_FadeStart, _FadeEnd, distance(IN.positionWS, _WorldSpaceCameraPos));

                // A slow breath, a little over three seconds.
                half breath = 0.8h + (0.2h * sin(_Time.y * 1.8));

                return half4(_MarkColour.rgb * (strength * near * breath), 1.0h);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
