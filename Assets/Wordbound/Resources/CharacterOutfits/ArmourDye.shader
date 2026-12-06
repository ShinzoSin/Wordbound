Shader "Hidden/Wordbound/ArmourDye"
{
    Properties
    {
        _MainTex ("Outfit", 2D) = "white" {}
        _MetalMask ("Metal mask", 2D) = "black" {}
        _ArmourColour ("Armour colour", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            sampler2D _MetalMask;
            float4 _ArmourColour;

            float4 frag(v2f_img input) : SV_Target
            {
                float4 baseColour = tex2D(_MainTex, input.uv);
                float metal = smoothstep(.25, .75, tex2D(_MetalMask, input.uv).b);
                float value = dot(baseColour.rgb, float3(.2126, .7152, .0722));
                float3 dye = _ArmourColour.rgb * (.38 + value * .72) + value * value * .18;
                return float4(lerp(baseColour.rgb, dye, metal), baseColour.a);
            }
            ENDHLSL
        }
    }
}
