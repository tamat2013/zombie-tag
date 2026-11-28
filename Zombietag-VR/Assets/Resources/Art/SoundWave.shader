// A hollow shell of sound: clear in the middle, bright at its edge with thin ripple lines. Things hide it, and the
// parts flattened against them (uv.x = 1) keep their ripple lines visible on the surface.
Shader "ZombieTag/SoundWave"
{
    Properties { _BaseColor ("Color", Color) = (1, 0.8, 0.25, 0.8) }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+100" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            ZTest LEqual
            ZWrite Off
            Cull Off
            Blend SrcAlpha One

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 direction : TEXCOORD2;
                float stuck : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.direction = input.normalOS;
                o.stuck = input.uv.x;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 view = normalize(GetCameraPositionWS() - i.positionWS);
                float rim = 1 - abs(dot(normalize(i.normalWS), view));
                // Ripples: rings running around the shell from top to bottom.
                float ripple = smoothstep(0.86, 1.0, sin(i.direction.y * 22));
                half4 c = _BaseColor;
                c.a *= saturate(pow(rim, 3) + ripple * (0.12 + 0.45 * rim + 0.3 * i.stuck));
                // Faint when close, so standing by a noise does not blind you.
                float away = distance(GetCameraPositionWS(), TransformObjectToWorld(float3(0, 0, 0)));
                c.a *= lerp(0.25, 1, saturate((away - 1.2) / 3));
                return c;
            }
            ENDHLSL
        }
    }
}
