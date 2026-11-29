// The sky of the outdoor maps: stars and a moon above, fading into the match's fog color at the horizon.
Shader "ZombieTag/NightSky"
{
    Properties
    {
        _Horizon ("Fog color at the horizon", Color) = (0.008, 0.012, 0.014, 1)
        _Zenith ("Color straight up", Color) = (0.012, 0.022, 0.05, 1)
        _Moon ("Direction of the moon", Vector) = (0.35, 0.45, 0.82, 0)
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _Horizon, _Zenith, _Moon;

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.direction = input.positionOS.xyz;
                return o;
            }

            float hash(float3 p)
            {
                p = frac(p * 0.3183099 + float3(0.1, 0.2, 0.3));
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.direction);
                float up = smoothstep(0.02, 0.45, d.y);
                float3 color = lerp(_Horizon.rgb, _Zenith.rgb, up);

                // One star in some of the small cells of the sky, round and soft so it does not shimmer.
                float3 cell = d * 140.0;
                float3 id = floor(cell);
                float chance = hash(id);
                if (chance > 0.985)
                {
                    float star = saturate(1.0 - length(frac(cell) - 0.5) * 2.4);
                    color += star * (chance - 0.985) * 55.0 * up;
                }

                float3 moon = normalize(_Moon.xyz);
                float near = dot(d, moon);
                float disc = smoothstep(0.99935, 0.99950, near);
                float marks = 0.82 + 0.18 * hash(floor(d * 90.0));
                color = lerp(color, float3(0.78, 0.8, 0.74) * marks, disc);
                color += float3(0.07, 0.09, 0.11) * pow(saturate(near), 200.0) * (1.0 - disc);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
