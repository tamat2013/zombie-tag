// The mark of a sound on the other side of a wall: rings spreading over the wall from where the sound is behind it,
// in step with the shells of the noise.
Shader "ZombieTag/SoundMark"
{
    Properties
    {
        _BaseColor ("Color", Color) = (0.3, 0.65, 1, 1)
        _Phase ("Phase", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+100" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            ZTest LEqual
            ZWrite Off
            Cull Off
            Offset -1, -1
            Blend SrcAlpha One

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _Phase;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = input.uv * 2 - 1;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                // A little uneven, like something felt through plaster rather than a drawn target.
                float angle = atan2(i.uv.y, i.uv.x);
                float r = length(i.uv) * (1 + 0.05 * sin(angle * 5 + 1.7) + 0.03 * sin(angle * 11));
                float light = 0.3 * saturate(1 - r * 3);
                for (int k = 0; k < 3; k++)
                {
                    float phase = frac(_Phase + k / 3.0);
                    float ring = saturate(1 - abs(r - phase * 0.9) / 0.07);
                    light += ring * pow(1 - phase, 1.2) * min(1, phase * 7);
                }
                half4 c = _BaseColor;
                c.a *= saturate(light) * saturate((1 - r) * 6);
                return c;
            }
            ENDHLSL
        }
    }
}
