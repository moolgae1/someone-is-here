Shader "HouseParty/Interaction"
{
    Properties
    {
        _MainTex ("Sprite", 2D) = "white" {}
        _Region ("Sprite UV", Vector) = (0,0,1,1)
        _Effect ("Width, height, mode, focus", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Pass
        {
            Tags { "LightMode"="Universal2D" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _Region, _Effect;
            CBUFFER_END

            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(float3 position : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.position = TransformObjectToHClip(position);
                o.uv = uv;
                return o;
            }

            half Mask(float2 p)
            {
                if (_Effect.z > .5)
                {
                    // The first floor staircase is painted into the background, including two finials.
                    float x = abs(p.x - .5);
                    float2 post = float2((x - .332) * .4, p.y - .264);
                    return (p.y > .03 && p.y < .90 && x < .40 && (x > .28 || p.y > .18))
                        || dot(post, post) < .0021 ? 1 : 0;
                }
                half a = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, _Region.xy + saturate(p) * _Region.zw).a;
                return all(p >= 0) && all(p <= 1) ? smoothstep(.22, .55, a) : 0;
            }

            half4 Wind(float2 uv)
            {
                // Quantise to world-size pixels so a longer path adds dashes instead of stretching them.
                float2 p = floor(float2(uv.x * _Effect.x, (uv.y - .5) * .9) * 32) / 32;
                float lane = floor(p.y / .135 + .5);
                float phase = p.x - _Effect.y * (.90 + .08 * lane);
                float y = lane * .135 + .03 * sin(phase * 5 + lane * 2);
                float dash = frac(phase / 1.12 + .33 * lane);
                half opacity = (abs(lane) <= 1 && abs(p.y - y) < .016 && dash < .36) ? .27 : 0;
                opacity *= smoothstep(0, .16, uv.x) * smoothstep(0, .28, 1 - uv.x);
                return half4(.84, .94, .99, opacity);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                if (_Effect.z > 1.5) return Wind(input.uv);
                float2 r = _Effect.xy;
                float2 p = input.uv * (1 + 2 * r) - r;
                float2 d = r * .707107;
                half a = max(max(Mask(p + float2(r.x, 0)), Mask(p - float2(r.x, 0))),
                    max(Mask(p + float2(0, r.y)), Mask(p - float2(0, r.y))));
                a = max(a, max(Mask(p + d), Mask(p - d)));
                a = max(a, max(Mask(p + float2(d.x, -d.y)), Mask(p - float2(d.x, -d.y))));
                return half4(1, .78 + .16 * _Effect.w, .015, a * (1 - Mask(p)));
            }
            ENDHLSL
        }
    }
}
