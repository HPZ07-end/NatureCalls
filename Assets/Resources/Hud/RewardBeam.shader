// Gold light over a task reward: an upright beam with rising sparks, or (_Halo = 1) a soft disc on the floor.
Shader "Hidden/NatureCalls/RewardBeam"
{
    Properties { _Halo ("Halo", Float) = 0 _Fade ("Fade", Float) = 1 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            // Screen blend: bright on dark walls and still gold, not white, on pale ones.
            Blend One OneMinusSrcColor
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Halo, _Fade;
            CBUFFER_END
            struct V { float4 position : POSITION; float2 uv : TEXCOORD0; };
            struct F { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            F Vert(V v) { F o; o.position = TransformObjectToHClip(v.position.xyz); o.uv = v.uv; return o; }
            float Hash(float2 p) { return frac(sin(dot(p, float2(41.3, 289.1))) * 43758.5); }
            half4 Frag(F i) : SV_Target
            {
                float2 uv = i.uv;
                float x = abs(uv.x - .5) * 2, glow;
                if (_Halo > .5)
                {
                    float r = length(uv - .5) * 2;
                    float wave = frac(_Time.y * .6), off = (r - wave) * 9;
                    float centre = saturate(1 - r);
                    glow = (centre * centre * 1.1 + exp(-off * off) * (1 - wave) * .8) * step(r, 1);
                }
                else
                {
                    float up = pow(saturate(1 - uv.y), .7) * saturate(uv.y * 30);
                    float pulse = .85 + .15 * sin(_Time.y * 3);
                    glow = (exp(-x * x * 14) * .75 + exp(-x * x * 3) * .55) * saturate((1 - x) * 4) * up * pulse;
                    float2 cell = float2(uv.x * 7, uv.y * 20 - _Time.y * 1.6);
                    float2 id = floor(cell);
                    float2 at = frac(cell) - float2(.3 + .4 * Hash(id), .5);
                    glow += step(.8, Hash(id + 7)) * exp(-dot(at, at) * 60) * saturate((1 - x) * 2) * saturate(up * 2);
                }
                return half4(lerp(half3(1, .62, .12), half3(1, .93, .62), saturate(glow)) * saturate(glow) * _Fade, 1);
            }
            ENDHLSL
        }
    }
}
