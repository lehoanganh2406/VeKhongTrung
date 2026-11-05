// Shader 3D đơn giản cho sảnh / cúp / bộ sưu tập (không dùng hệ thống đèn của URP → chạy được với Renderer2D):
// màu = (màu đỉnh × _Color) × (ambient + khuếch tán Lambert theo hướng sáng cố định, chia 3 bậc kiểu hoạt hình)
//       + viền sáng (rim) nhẹ. Ghi depth, cull mặt sau. Đặt trong Resources để luôn có trong bản build.
Shader "AirDraw/Toon"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _LightDir ("Light Direction (world)", Vector) = (0.4, 0.8, -0.45, 0)
        _Ambient ("Ambient", Range(0,1)) = 0.45
        _Rim ("Rim", Range(0,1)) = 0.25
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 100
        Pass
        {
            ZWrite On
            ZTest LEqual
            Cull Back
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;
            float4 _LightDir;
            float _Ambient;
            float _Rim;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float3 n : TEXCOORD0; float3 v : TEXCOORD1; fixed4 color : COLOR; };

            v2f vert (appdata i)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(i.vertex);
                o.n = UnityObjectToWorldNormal(i.normal);
                o.v = normalize(WorldSpaceViewDir(i.vertex));
                o.color = i.color * _Color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 n = normalize(i.n);
                float d = saturate(dot(n, normalize(_LightDir.xyz)));
                d = floor(d * 3.0 + 0.5) / 3.0;                 // 3 bậc sáng kiểu hoạt hình
                float rim = pow(1.0 - saturate(dot(n, normalize(i.v))), 3.0) * _Rim;
                fixed3 c = i.color.rgb * (_Ambient + (1.0 - _Ambient) * d) + rim;
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
