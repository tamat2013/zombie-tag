// Black toward the edges of the view, clear in the middle (about 25 degrees from straight ahead).
Shader "ZombieTag/Vignette"
{
    Properties
    {
        _Amount ("Darkness", Range(0, 1)) = 0
        _Tangent ("Quad size / distance", Float) = 8
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+500" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float _Amount, _Tangent;

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 around : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.around = input.positionOS.xy * _Tangent;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                // length(around) is the tangent of the angle away from straight ahead.
                return half4(0, 0, 0, _Amount * smoothstep(0.47, 1.0, length(i.around)));
            }
            ENDHLSL
        }
    }
}
