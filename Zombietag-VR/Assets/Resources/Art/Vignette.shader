// A color toward the edges of the view (about 25 degrees from straight ahead), and an optional thin wash over all of it.
Shader "ZombieTag/Vignette"
{
    Properties
    {
        _Amount ("Darkness", Range(0, 1)) = 0
        _Tangent ("Quad size / distance", Float) = 8
        _Color ("Edge color", Color) = (0, 0, 0, 1)
        _Wash ("Color over the whole view", Color) = (0, 0, 0, 0)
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
            float4 _Color, _Wash;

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
                float edge = _Amount * smoothstep(0.47, 1.0, length(i.around));
                float wash = _Wash.a * (1 - edge);
                float alpha = edge + wash;
                return half4((_Color.rgb * edge + _Wash.rgb * wash) / max(alpha, 0.0001), alpha);
            }
            ENDHLSL
        }
    }
}
