// Стилізована анімована вода для річки Arcane Towers.
// Хвилі (зміщення вершин), течія (два шари шуму, що рухаються),
// градієнт глибини від берегів до центру, піна біля берегів,
// відблиски сонця. Працює в URP (простий unlit-прохід) з туманом сцени.
Shader "ArcaneTowers/StylizedWater"
{
    Properties
    {
        _ShallowColor ("Shallow", Color) = (0.35, 0.78, 0.85, 1)
        _DeepColor ("Deep", Color) = (0.08, 0.35, 0.55, 1)
        _FoamColor ("Foam", Color) = (0.95, 1, 1, 1)
        _NoiseTex ("Noise", 2D) = "gray" {}
        _FlowSpeed ("Flow Speed", Float) = 0.35
        _NoiseScale ("Noise Scale", Float) = 0.6
        _WaveHeight ("Wave Height", Float) = 0.03
        _FoamWidth ("Foam Width", Range(0, 0.5)) = 0.16
        _Length ("River Length (world)", Float) = 10
        _Width ("River Width (world)", Float) = 1.3
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _ShallowColor, _DeepColor, _FoamColor;
            sampler2D _NoiseTex;
            float _FlowSpeed, _NoiseScale, _WaveHeight, _FoamWidth, _Length, _Width;

            float4 _ATLightDir;
            float4 _ATFogColor;
            float _ATFogStart, _ATFogEnd;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
                float wave : TEXCOORD2;
            };

            v2f vert (appdata v)
            {
                v2f o;
                float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                float t = _Time.y;

                // Хвилі сильніші в центрі річки, біля берегів — нуль.
                float edge = sin(v.uv.y * 3.14159);
                float w = sin(wp.x * 2.3 - t * 2.0) * 0.6 + sin(wp.x * 4.1 + wp.z * 3.0 - t * 3.1) * 0.4;
                wp.y += w * _WaveHeight * edge;

                o.wave = w * edge;
                o.worldPos = wp;
                o.uv = v.uv;
                o.pos = mul(UNITY_MATRIX_VP, float4(wp, 1));
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float t = _Time.y;
                float2 world = float2(i.worldPos.x, i.worldPos.z) * _NoiseScale;

                // Течія вздовж річки (вісь X) двома шарами шуму.
                float n1 = tex2D(_NoiseTex, world + float2(t * _FlowSpeed, 0.0)).r;
                float n2 = tex2D(_NoiseTex, world * 1.7 + float2(t * _FlowSpeed * 1.6, t * 0.05)).r;
                float n = (n1 + n2) * 0.5;

                // Глибина: біля берегів світліше.
                float center = sin(i.uv.y * 3.14159);
                fixed3 col = lerp(_ShallowColor.rgb, _DeepColor.rgb, saturate(center * 1.2 - 0.1 + (n - 0.5) * 0.4));

                // Світлі "смужки" течії.
                float streak = smoothstep(0.62, 0.72, n2) * 0.35;
                col += streak * fixed3(0.7, 0.9, 1.0);

                // Піна біля берегів (рвана, рухається).
                float edgeDist = min(i.uv.y, 1.0 - i.uv.y);
                float foamMask = 1.0 - smoothstep(0.0, _FoamWidth, edgeDist + (n1 - 0.5) * 0.12);
                float foam = step(0.45, foamMask + (n2 - 0.5) * 0.5);
                col = lerp(col, _FoamColor.rgb, foam * 0.9);

                // Відблиски сонця.
                float sparkle = pow(saturate(n1 * n2 * 2.2), 10.0) * 2.5;
                col += sparkle * (1.0 - foam);

                // Гребені хвиль трохи світліші.
                col += saturate(i.wave) * 0.06;

                float dist = distance(i.worldPos, _WorldSpaceCameraPos);
                float fog = saturate((dist - _ATFogStart) / max(0.01, _ATFogEnd - _ATFogStart));
                col = lerp(col, _ATFogColor.rgb, fog * (_ATFogEnd > 0 ? 1 : 0));

                return fixed4(col, 1);
            }
            ENDCG
        }
    }
}
