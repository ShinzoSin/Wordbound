Shader "Wordbound/Flame Particle"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes
            {
                float3 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float y = input.uv.y;
                float taper = max(.04, .47 * (1-y*y));
                float bend = sin(y*7 + _Time.y*14) * y*.15;
                float tongue = 1-smoothstep(.14,1,abs(input.uv.x-.5+bend)/taper);
                float envelope = smoothstep(0,.19,y)*(1-smoothstep(.66,1,y));
                float3 flame = lerp(input.color.rgb*.74, float3(1.7,1.32,.48), (1-y)*tongue);
                return half4(flame, tongue*envelope*input.color.a);
            }
            ENDHLSL
        }
    }
}
