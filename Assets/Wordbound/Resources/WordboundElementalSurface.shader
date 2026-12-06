Shader "Wordbound/Elemental Surface"
{
    Properties
    {
        _Mask ("Silhouette", 2D) = "white" {}
        _Masked ("Use silhouette", Float) = 0
        _PatternScale ("Pattern scale", Float) = 1
        _ElementColour ("Element colour", Color) = (1,1,1,1)
        _Mode ("Surface mode", Float) = 0
        _DstBlend ("Destination blend", Float) = 0
        _SrcBlend ("Source blend", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Name "Elemental surface"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Mask);
            SAMPLER(sampler_Mask);
            CBUFFER_START(UnityPerMaterial)
                float4 _ElementColour;
                float _Mode;
                float _Masked;
                float _PatternScale;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 patternPosition : TEXCOORD2;
                float2 uv : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                // Strip the importer scale while keeping the pattern attached to the moving model.
                float3 axisScale = float3(
                    length(TransformObjectToWorldDir(float3(1,0,0), false)),
                    length(TransformObjectToWorldDir(float3(0,1,0), false)),
                    length(TransformObjectToWorldDir(float3(0,0,1), false)));
                output.patternPosition = input.positionOS * axisScale * _PatternScale;
                output.uv = input.uv;
                return output;
            }

            float Noise(float3 p)
            {
                float3 cell = floor(p);
                float3 f = frac(p);
                f = f * f * (3 - 2 * f);
                float4 a = dot(cell, float3(127.1, 311.7, 74.7)) + float4(0,127.1,311.7,438.8);
                float4 lo = frac(sin(a) * 43758.5453);
                float4 hi = frac(sin(a + 74.7) * 43758.5453);
                float4 v = lerp(lo, hi, f.z);
                return lerp(lerp(v.x, v.y, f.x), lerp(v.z, v.w, f.x), f.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                if (_Masked > .5)
                    clip(SAMPLE_TEXTURE2D(_Mask, sampler_Mask, input.uv).a - .3);
                float3 p = input.patternPosition;
                float3 v = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float3 n = normalize(input.normalWS + float3(0, 0, .0001));
                float rim = pow(1 - saturate(abs(dot(n,v))), 3);
                float light = .42 + .58 * saturate(dot(n, normalize(float3(.36,.82,.45))));
                float t = _Time.y;
                float3 hue = _ElementColour.rgb;

                if (_Mode < 1.5) // Water: drifting patterns at different virtual depths.
                {
                    float3 q = p * float3(8,13,8) + float3(0,t*.65,-t*2);
                    float3 depth = TransformWorldToObjectDir(v, true) * 1.7;
                    float front = Noise(q);
                    float back = Noise(q - depth + float3(t*.7,-t*.4,1.5));
                    float caustic = pow(saturate(1 - abs(front - back) * 3.4), 7);
                    float foam = smoothstep(.65,.91,Noise(q*1.7 + float3(0,0,t)));
                    float3 water = hue * (.28 + back*.54) * light + caustic * hue * .85;
                    water += (rim*.92 + foam*.35) * float3(.68,.89,1);
                    return half4(water, saturate(.64 + rim*.28 + foam*.18));
                }
                if (_Mode < 2.5) // Fire and lava.
                {
                    float3 q = p * float3(14,6,14) - float3(0,t*4.4,0);
                    float embers = Noise(q + Noise(q*.52)*2) * .7 + Noise(q*2.7)*.3;
                    float flare = smoothstep(.25,.85,embers + rim*.21);
                    float3 fire = lerp(hue*.16, hue*1.6, flare);
                    return half4(lerp(fire, float3(2,1.42,.49), pow(flare,3)), 1);
                }
                if (_Mode < 3.5) // Electrical channels.
                {
                    float3 q = p*12 + float3(floor(t*19)*.37,t*.9,0);
                    float branch = 1 - smoothstep(.021,.105,abs(Noise(q+Noise(q*.58)*2)-.49));
                    float pulse = .65+.35*sin(t*31+Noise(p*9)*11);
                    return half4(hue*(.22*light + rim*.9 + branch*1.65*pulse)
                        + branch*.64*float3(.9,.96,1), 1);
                }
                if (_Mode < 4.5) // Air, steam, smoke and granular clouds.
                {
                    float cloud = Noise(p*7 + float3(t*.8,-t*1.1,t*.3));
                    float detail = Noise(p*21 - float3(t*.25,t,0));
                    return half4(hue*(.35 + cloud*.7 + detail*.19) + rim*.28,
                        saturate(.33 + cloud*.46 + rim*.2));
                }
                if (_Mode < 5.5) // Glass, ice and crystal facets.
                {
                    float3 facet = normalize(round(n*4) + .0001);
                    float glint = pow(saturate(dot(reflect(-v,facet), normalize(float3(.3,.8,.35)))), 12);
                    float crack = 1-smoothstep(.018,.085,abs(Noise(p*17)-.52));
                    return half4(hue*(light*.56 + rim*.74 + crack*.22) + glint*1.35, .76+rim*.24);
                }
                if (_Mode < 6.5) // Metals.
                {
                    float3 reflected = reflect(-v,n);
                    float reflection = smoothstep(-.35,.75,reflected.y);
                    float shine = pow(saturate(dot(reflected,normalize(float3(.35,.84,.4)))), 24);
                    return half4(hue*(.20 + reflection*.87 + rim*.25) + shine*1.28, 1);
                }
                // Mineral, clay and sediment surfaces.
                float grain = Noise(p*42)*.32 + Noise(p*9)*.68;
                float strata = abs(sin(p.y*30+Noise(p*6)*4));
                return half4(hue*light*(.48 + grain*.95 + strata*.22), 1);
            }
            ENDHLSL
        }
    }
}
