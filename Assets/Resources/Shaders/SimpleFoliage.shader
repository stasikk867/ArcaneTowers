// Простий шейдер для рослинності й каміння з пакета Holotna,
// оригінальні шейдери якого працюють лише у Built-in Render Pipeline.
// Колір задається _Color, текстура використовується лише як альфа-маска
// (вирізання листя). Освітлення — м'яке Lambert + ambient, плюс туман.
Shader "ArcaneTowers/SimpleFoliage"
{
    Properties
    {
        _Color ("Color", Color) = (0.3, 0.6, 0.2, 1)
        _MainTex ("Alpha Mask", 2D) = "white" {}
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.5
        _UseAlpha ("Use Alpha", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            float _Cutoff;
            float _UseAlpha;

            float4 _ATLightDir;     // задається з ArenaDecorator
            float4 _ATAmbient;
            float4 _ATFogColor;
            float _ATFogStart;
            float _ATFogEnd;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 worldPos : TEXCOORD2;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            fixed4 frag (v2f i, fixed facing : VFACE) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.uv);
                if (_UseAlpha > 0.5)
                    clip(tex.a - _Cutoff);

                float3 n = normalize(i.normal) * (facing > 0 ? 1 : -1);
                float3 l = normalize(_ATLightDir.xyz + float3(0, 0.0001, 0));
                float ndl = saturate(dot(n, l)) * 0.75 + 0.35;
                float3 ambient = _ATAmbient.rgb;
                float3 col = _Color.rgb * (ndl + ambient * 0.4);

                float dist = distance(i.worldPos, _WorldSpaceCameraPos);
                float fog = saturate((dist - _ATFogStart) / max(0.01, _ATFogEnd - _ATFogStart));
                col = lerp(col, _ATFogColor.rgb, fog * (_ATFogEnd > 0 ? 1 : 0));

                return fixed4(col, 1);
            }
            ENDCG
        }
    }
}
