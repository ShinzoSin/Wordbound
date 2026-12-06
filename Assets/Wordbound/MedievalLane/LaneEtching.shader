Shader "Wordbound/Lane Etching"
{
    Properties
    {
        [HideInInspector] _BaseMap ("Base Map", 2D) = "white" {}
        _SurfacePattern ("Surface pattern", Float) = 0
        _BaseColor ("Ink wash", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _SurfacePattern;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half fog : TEXCOORD2;
                float4 screenPos : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs positions = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = positions.positionCS;
                output.positionWS = positions.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fog = ComputeFogFactor(output.positionCS.z);
                output.screenPos = ComputeScreenPos(output.positionCS);
                return output;
            }

            float Lattice(float3 p)
            {
                p = frac(p * .1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float Weathering(float3 p)
            {
                float3 cell = floor(p);
                float3 blend = frac(p);
                blend = blend * blend * (3 - 2 * blend);
                float a = lerp(Lattice(cell), Lattice(cell + float3(1, 0, 0)), blend.x);
                float b = lerp(Lattice(cell + float3(0, 1, 0)), Lattice(cell + float3(1, 1, 0)), blend.x);
                float c = lerp(Lattice(cell + float3(0, 0, 1)), Lattice(cell + float3(1, 0, 1)), blend.x);
                float d = lerp(Lattice(cell + float3(0, 1, 1)), Lattice(cell + 1), blend.x);
                return lerp(lerp(a, b, blend.y), lerp(c, d, blend.y), blend.z);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 normal = normalize(input.normalWS);
                float3 p = input.positionWS;
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    Light sun = GetMainLight(input.screenPos);
                #else
                    Light sun = GetMainLight(TransformWorldToShadowCoord(p));
                #endif
                float light = saturate(dot(normal, sun.direction)) * sun.shadowAttenuation;
                float3 paper = _BaseColor.rgb * lerp(float3(.77, .81, .89), float3(1.08, 1.04, .98), light);
                if (_SurfacePattern > .5)
                {
                    float broad = Weathering(p * 2.5);
                    float fine = Weathering(p * 23);
                    float detail = 1;
                    if (_SurfacePattern < 1.5)
                    {
                        float grain = Weathering(p * float3(38, 2.8, 41) + broad * .65);
                        float split = smoothstep(.55, .84, grain);
                        detail = .94 + broad * .18 + fine * .08 - split * .26;
                    }
                    else if (_SurfacePattern < 2.5)
                    {
                        float mottling = Weathering(p * 6.8);
                        float stains = smoothstep(.25, .77, Weathering(p * float3(3.4, .88, 4.6)));
                        detail = .91 + fine * .14 + mottling * .12 - stains * .18;
                        paper = lerp(paper, paper * float3(.82, .85, .86), stains * .32);
                    }
                    else if (_SurfacePattern < 3.5)
                    {
                        float pits = smoothstep(.48, .84, Weathering(p * 35));
                        detail = .88 + broad * .20 + fine * .15 - pits * .17;
                    }
                    else if (_SurfacePattern < 5.5)
                    {
                        float2 tileSize = _SurfacePattern < 4.5 ? float2(.38, .29) : float2(.62, .54);
                        float row = floor(p.z / tileSize.y);
                        float2 stone = float2(p.x / tileSize.x + frac(row * .5), p.z / tileSize.y);
                        float2 edge = abs(frac(stone) - .5) * 2;
                        float bevel = max(edge.x, edge.y) + min(edge.x, edge.y) * .17;
                        float seam = smoothstep(.92, 1.03, bevel);
                        float tone = frac(sin(dot(floor(stone), float2(12.9898, 78.233))) * 43758.5453);
                        detail = lerp(.88 + tone * .18 + fine * .13, .55, seam);
                    }
                    else
                    {
                        float earth = Weathering(p * .48);
                        float litter = Weathering(p * 7.6 + broad);
                        paper *= lerp(float3(.80, .73, .58), float3(1.12, 1.18, .89), earth);
                        detail = .81 + litter * .22 + fine * .12;
                    }
                    paper *= detail;
                }
                return half4(MixFog(paper, input.fog), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
