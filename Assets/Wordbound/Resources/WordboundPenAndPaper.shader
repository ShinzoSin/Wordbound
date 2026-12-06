Shader "Wordbound/Pen and Paper"
{
    Properties
    {
        _Overlay ("Preserve scene colour", Range(0, 1)) = 0
        _Paper ("Paper tint", Color) = (0.99, 0.95, 0.86, 1)
        _Ink ("Ink tint", Color) = (0.16, 0.12, 0.09, 1)
        _ColourWash ("Colour wash", Range(0, 1)) = 0.24
        _InkWeight ("Ink weight", Range(0, 1)) = 0.92
        _Hatching ("Hatching strength", Range(0, 1)) = 0.63
        _Grain ("Paper grain", Range(0, 0.15)) = 0.075
        _StrokeWidth ("Stroke width", Range(0.5, 3)) = 1.65
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Pen and Paper"
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Paper, _Ink;
                float _ColourWash, _InkWeight, _Hatching, _Grain, _StrokeWidth, _Overlay;
            CBUFFER_END

            float HashPaper(float2 cell)
            {
                float3 p = frac(float3(cell.xyx) * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float Tone(float3 colour)
            {
                return sqrt(max(0, dot(colour, float3(.2126, .7152, .0722))));
            }

            float Stroke(float coordinate, float spacing, float width)
            {
                float distanceToLine = abs(frac(coordinate / spacing + .5) - .5) * spacing;
                return 1 - smoothstep(width * .45, width * .45 + .75, distanceToLine);
            }

            float SurfaceStroke(float2 surface, float2 direction)
            {
                float along = dot(surface, float2(-direction.y, direction.x));
                float across = dot(surface, direction);
                float stroke = across + sin(along * .64 + across * .31) * .13
                    + sin(along * 1.83) * .055;
                float footprint = fwidth(stroke);
                float edge = abs(frac(stroke) - .5);
                float pressure = lerp(.046, .118, HashPaper(float2(floor(across), floor(along * .19))));
                return (1 - smoothstep(pressure, pressure + max(.02, footprint * .55), edge))
                    * (1 - smoothstep(.24, .76, footprint));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float2 screen = GetScaledScreenParams().xy;
                float2 screenUV = saturate(input.positionCS.xy / screen);
                float2 pixel = screenUV * screen;
                float paperFleck = HashPaper(floor(pixel));
                float fibre = HashPaper(floor(pixel / float2(2, 7)));
                float grain = (paperFleck - .5) * .72 + (fibre - .5) * .28;
                float2 stepUV = float2(_StrokeWidth * (.85 + .30 * fibre), 0) / screen;

                float3 scene = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb;
                float tone = Tone(scene);
                float horizontalTone = Tone(SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + stepUV).rgb);
                float verticalTone = Tone(SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + stepUV.yx).rgb);
                float colourEdge = abs(tone - horizontalTone) + abs(tone - verticalTone);

                float rawDepth = SampleSceneDepth(screenUV);
                float centreDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
                #if UNITY_REVERSED_Z
                    float surface = step(.00001, rawDepth);
                #else
                    float surface = 1 - step(.99999, rawDepth);
                #endif
                float acrossDepth = LinearEyeDepth(SampleSceneDepth(saturate(screenUV + stepUV)), _ZBufferParams);
                float downDepth = LinearEyeDepth(SampleSceneDepth(saturate(screenUV + stepUV.yx)), _ZBufferParams);
                float depthEdge = (abs(centreDepth - acrossDepth) + abs(centreDepth - downDepth)) /
                    max(.45, min(centreDepth, min(acrossDepth, downDepth)));

                float3 centreNormal = SampleSceneNormals(screenUV);
                float3 acrossNormal = SampleSceneNormals(saturate(screenUV + stepUV));
                float3 downNormal = SampleSceneNormals(saturate(screenUV + stepUV.yx));
                float3 n1 = centreNormal - acrossNormal;
                float3 n2 = centreNormal - downNormal;
                float normalEdge = max(dot(n1, n1), dot(n2, n2));

                float outline = max(smoothstep(.009, .033, depthEdge), smoothstep(.11, .37, normalEdge));
                outline = max(outline, smoothstep(.14, .38, colourEdge) * .8);
                float lighting = saturate(dot(centreNormal, normalize(float3(-.46, .74, -.49))) * .5 + .5);
                float darkness = surface * saturate((1 - saturate(tone * 1.28 + .14)) * .37 + (.79 - lighting) * .97);
                float wobble = sin(pixel.y * .031) * .75 + fibre * .68;
                float hatch = Stroke(pixel.x + pixel.y * .81 + wobble, 8.5, 1.4) * smoothstep(.16, .42, darkness);
                float crossHatch = Stroke(pixel.x - pixel.y * .95 - wobble, 10, 1.45) * smoothstep(.40, .70, darkness);

                if (_Overlay > 0)
                {
                    #if UNITY_REVERSED_Z
                        float deviceDepth = rawDepth;
                    #else
                        float deviceDepth = lerp(UNITY_NEAR_CLIP_VALUE, 1, rawDepth);
                    #endif
                    float3 positionWS = ComputeWorldSpacePosition(screenUV, deviceDepth, UNITY_MATRIX_I_VP);
                    float3 axis = abs(centreNormal);
                    float2 plane = axis.y > max(axis.x, axis.z) ? positionWS.xz :
                        (axis.x > axis.z ? positionWS.zy : positionWS.xy);
                    float primary = SurfaceStroke(plane, float2(12.5, 20.5));
                    float secondary = SurfaceStroke(plane, float2(-16, 17.5));
                    float shading = saturate((1 - tone) * .8 + (.65 - lighting) * .45);
                    float textureInk = surface * _Hatching * (primary * (.16 + shading * .42)
                        + secondary * smoothstep(.25, .78, shading) * .29);
                    float lineInk = outline * _InkWeight * lerp(.67, 1, fibre);
                    float paperGrain = surface * grain * _Grain;
                    float3 inked = scene * (1 + paperGrain) *
                        lerp(1, float3(.39, .32, .27), saturate(max(textureInk, lineInk)));
                    return half4(lerp(scene, inked, _Overlay), 1);
                }

                float3 chroma = sqrt(saturate(scene));
                chroma -= dot(chroma, float3(.2126, .7152, .0722));
                float3 paper = _Paper.rgb * (1 + grain * _Grain - darkness * .30) + chroma * _ColourWash;
                float coverage = saturate(max(outline * _InkWeight, (hatch + crossHatch * .76) * _Hatching));
                float3 drawing = lerp(paper, _Ink.rgb * (1 + grain * .4), coverage);
                float glow = smoothstep(.72, 1.23, tone) * saturate(length(chroma) * 2.5);
                return half4(lerp(drawing, max(drawing, saturate(scene)), glow * .55), 1);
            }
            ENDHLSL
        }
    }
}
