// Contrast-adaptive sharpen, and a Catmull-Rom rebuild when the world was drawn smaller.
// Reason: this is the upscaler Unity 2019.4 on DirectX 11 can run. It is not NVIDIA DLSS.
Shader "Hidden/Daggerfall/GraphicsUpscale"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Sharpness ("Sharpness", Float) = 0.5
        _Scaled ("Scaled", Float) = 0
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _Sharpness;
            float _Scaled;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata_img v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                return o;
            }

            float3 Sample(float2 uv)
            {
                return tex2D(_MainTex, uv).rgb;
            }

            // 4x4 Catmull-Rom. Used only when the picture was rendered below the screen size.
            float3 Rebuild(float2 uv)
            {
                float2 size = _MainTex_TexelSize.zw;
                float2 pos = uv * size;
                float2 origin = floor(pos - 0.5) + 0.5;
                float2 f = pos - origin;
                float2 f2 = f * f;
                float2 f3 = f2 * f;
                float2 w0 = f2 - 0.5 * (f3 + f);
                float2 w1 = 1.5 * f3 - 2.5 * f2 + 1.0;
                float2 w3 = 0.5 * (f3 - f2);
                float2 w2 = 1.0 - w0 - w1 - w3;
                float2 w12 = w1 + w2;
                float2 s0 = (origin - 1.0) / size;
                float2 s3 = (origin + 2.0) / size;
                float2 s12 = (origin + w2 / max(w12, 0.0001)) / size;
                float3 row0 = Sample(float2(s0.x, s0.y)) * w0.x + Sample(float2(s12.x, s0.y)) * w12.x + Sample(float2(s3.x, s0.y)) * w3.x;
                float3 row1 = Sample(float2(s0.x, s12.y)) * w0.x + Sample(float2(s12.x, s12.y)) * w12.x + Sample(float2(s3.x, s12.y)) * w3.x;
                float3 row2 = Sample(float2(s0.x, s3.y)) * w0.x + Sample(float2(s12.x, s3.y)) * w12.x + Sample(float2(s3.x, s3.y)) * w3.x;
                return row0 * w0.y + row1 * w12.y + row2 * w3.y;
            }

            float3 Sharpen(float2 uv, float3 center)
            {
                float2 t = _MainTex_TexelSize.xy;
                float3 north = Sample(uv + float2(0, -t.y));
                float3 south = Sample(uv + float2(0, t.y));
                float3 west = Sample(uv + float2(-t.x, 0));
                float3 east = Sample(uv + float2(t.x, 0));
                float3 blur = (north + south + west + east) * 0.25;
                float3 mn = min(center, min(min(north, south), min(west, east)));
                float3 mx = max(center, max(max(north, south), max(west, east)));
                float3 amp = saturate(min(mn, 1.0 - mx) / max(mx, 0.001));
                return saturate(center + (center - blur) * _Sharpness * amp);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 color = _Scaled > 0.5 ? Rebuild(i.uv) : Sample(i.uv);
                color = Sharpen(i.uv, color);
                return fixed4(color, 1);
            }
            ENDCG
        }
    }
}
