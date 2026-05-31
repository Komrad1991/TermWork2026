Shader "Custom/LightShader"
{
    Properties
    {
        _LightColor("Light Color", Color) = (1,1,1,1)
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend One One
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "UnityCG.cginc"

            float4 _LightColor;
            sampler2D _ShadowMask;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.screenPos = ComputeScreenPos(o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv * 2.0 - 1.0;
                float dist = length(uv);
                float attenuation = saturate(1.0 - dist);
                attenuation = smoothstep(0.0, 1.0, attenuation);

                float2 screenUV = i.screenPos.xy / i.screenPos.w;
                float shadowFactor = tex2D(_ShadowMask, screenUV).r;

                return _LightColor * attenuation * shadowFactor;
                // return float4(shadowFactor, shadowFactor, shadowFactor, 1);
            }

            ENDHLSL
        }
    }
}
