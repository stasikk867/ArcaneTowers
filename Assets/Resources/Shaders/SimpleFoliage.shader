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
        _Wind ("Wind Strength", Float) = 0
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
            float _Wind;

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
                float height : TEXCOORD3;   // висота над основою об'єкта (для градієнта)
                float tint : TEXCOORD4;     // випадковий відтінок для кожного об'єкта
            };

            v2f vert (appdata v)
            {
                v2f o;
                float3 origin = float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13, unity_ObjectToWorld._m23);
                float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                float h = max(0, wp.y - origin.y);

                // Легкий вітер: верхівки хитаються сильніше.
                float t = _Time.y;
                float sway = sin(t * 1.6 + origin.x * 0.7 + origin.z * 0.5) + sin(t * 2.7 + wp.x * 1.3) * 0.3;
                wp.x += sway * _Wind * h * h * 0.02;
                wp.z += cos(t * 1.3 + origin.z) * _Wind * h * h * 0.012;

                o.pos = mul(UNITY_MATRIX_VP, float4(wp, 1));
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.worldPos = wp;
                o.height = h;
                o.tint = frac(sin(dot(origin.xz, float2(12.9898, 78.233))) * 43758.5453);
                return o;
            }

            fixed4 frag (v2f i, fixed facing : VFACE) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.uv);
                if (_UseAlpha > 0.5)
                    clip(tex.a - _Cutoff);

                float3 n = normalize(i.normal) * (facing > 0 ? 1 : -1);
                float3 l = normalize(_ATLightDir.xyz + float3(0, 0.0001, 0));
                float ndl = saturate(dot(n, l)) * 0.7 + 0.35;

                // Градієнт по висоті: низ темніший (затінок), верх світліший.
                float grad = saturate(i.height * 0.45);
                float3 baseCol = _Color.rgb * lerp(0.65, 1.2, grad);

                // Невеликі відмінності відтінку між деревами.
                baseCol *= lerp(0.88, 1.12, i.tint);
                baseCol.r *= lerp(0.95, 1.08, i.tint);

                // М'яке підсвічування контуру (rim) від неба.
                float3 viewDir = normalize(_WorldSpaceCameraPos - i.worldPos);
                float rim = pow(1 - saturate(dot(viewDir, n)), 3) * 0.25;

                float3 col = baseCol * (ndl + _ATAmbient.rgb * 0.35) + rim * float3(0.8, 0.95, 1.0) * grad;

                float dist = distance(i.worldPos, _WorldSpaceCameraPos);
                float fog = saturate((dist - _ATFogStart) / max(0.01, _ATFogEnd - _ATFogStart));
                col = lerp(col, _ATFogColor.rgb, fog * (_ATFogEnd > 0 ? 1 : 0));

                return fixed4(col, 1);
            }
            ENDCG
        }
    }
}
