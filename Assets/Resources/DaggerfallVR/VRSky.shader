// Daggerfall's sky for VR, drawn on a ball around the viewer at the far plane, so it sits behind everything
// and never moves with the head. Nothing of the painted sky images is shown directly: at 512 pixels per half
// circle every painted tree is a blob the size of a hill in a headset. Everything is drawn live, per pixel,
// from the view direction, in the colours measured from the images (VRSkyImages):
//  - the open sky's colour in each direction and height (keeps the sunrise glow on its side of the sky);
//  - drifting clouds in the images' cloud colour and amount;
//  - haze at the horizon in Daggerfall's fog colour, so the end of the terrain melts into it;
//  - distant land on the horizon (mountain ridges, wooded hills, dunes) as sharp silhouettes fading into the haze;
//  - stars at night.
Shader "DaggerfallVR/Sky"
{
    Properties
    {
        _MainTex ("Open sky colour by direction (around) and height (up)", 2D) = "white" {}
        _Tint ("Tint (0.5 = neutral, not colour-converted)", Vector) = (0.5,0.5,0.5,1)
        _TopColor ("Sky straight overhead", Color) = (0.5,0.6,0.8,1)
        _GapColor ("Open sky between clouds", Color) = (0.5,0.6,0.8,1)
        _CloudColor ("Cloud colour", Color) = (0.6,0.6,0.65,1)
        _CloudCover ("Cloud cover", Range(0,1)) = 0.5
        _LandColor ("Distant land", Color) = (0.3,0.35,0.4,1)
        _HazeColor ("Haze at the horizon", Color) = (0.7,0.7,0.75,1)
        _Land ("Land: far height, near height, jagged (0-1), tree height", Vector) = (0.06,0.025,0,0.012)
        _TreeRound ("Round tree tops (1) or pointed (0)", Range(0,1)) = 0
        _Stars ("Stars (1 at night)", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "IgnoreProjector"="True" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off
        ZTest LEqual

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float4 _Tint;
            fixed4 _TopColor;
            fixed4 _GapColor;
            fixed4 _CloudColor;
            half _CloudCover;
            fixed4 _LandColor;
            fixed4 _HazeColor;
            float4 _Land;
            half _TreeRound;
            half _Stars;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            // Layered noise, 0..1: each layer twice as fine and half as strong as the one before
            float Coarse(float2 p)
            {
                float sum = Noise(p) * 0.5;
                p = p * 2.03 + float2(17.1, 9.3);
                sum += Noise(p) * 0.25;
                p = p * 2.03 + float2(17.1, 9.3);
                sum += Noise(p) * 0.125;
                return sum / 0.875;
            }

            float Fine(float2 p)
            {
                float sum = 0, amplitude = 0.5;
                for (int octave = 0; octave < 5; octave++)
                {
                    sum += Noise(p) * amplitude;
                    p = p * 2.03 + float2(17.1, 9.3);
                    amplitude *= 0.5;
                }
                return sum / 0.96875;
            }

            // Smooth (bicubic) read of the small colour texture from four filtered taps
            // Reason: 64 samples around the sky; plain filtering would show each as a diamond
            fixed3 Field(float2 texel)
            {
                float2 p = texel - 0.5;
                float2 i = floor(p);
                float2 f = p - i;
                float2 f2 = f * f, f3 = f2 * f;
                float2 w0 = (-f3 + 3.0 * f2 - 3.0 * f + 1.0) / 6.0;
                float2 w1 = (3.0 * f3 - 6.0 * f2 + 4.0) / 6.0;
                float2 w2 = (-3.0 * f3 + 3.0 * f2 + 3.0 * f + 1.0) / 6.0;
                float2 w3 = f3 / 6.0;
                float2 g0 = w0 + w1, g1 = w2 + w3;
                float2 h0 = (w1 / g0 - 0.5 + i) * _MainTex_TexelSize.xy;
                float2 h1 = (w3 / g1 + 1.5 + i) * _MainTex_TexelSize.xy;
                fixed3 a = tex2Dlod(_MainTex, float4(h0.x, h0.y, 0, 0)).rgb * g0.x + tex2Dlod(_MainTex, float4(h1.x, h0.y, 0, 0)).rgb * g1.x;
                fixed3 b = tex2Dlod(_MainTex, float4(h0.x, h1.y, 0, 0)).rgb * g0.x + tex2Dlod(_MainTex, float4(h1.x, h1.y, 0, 0)).rgb * g1.x;
                return a * g0.y + b * g1.y;
            }

            // Sharp-crested noise for mountain ridges, 0..1
            float Crests(float2 p)
            {
                float sum = 0, amplitude = 0.5;
                for (int octave = 0; octave < 4; octave++)
                {
                    sum += (1.0 - abs(2.0 * Noise(p) - 1.0)) * amplitude;
                    p = p * 2.07 + float2(5.3, 31.7);
                    amplitude *= 0.5;
                }
                return sum / 0.9375;
            }

            // Trees standing in a row on a ridge: how much of this pixel they cover. `cells` trees around the
            // full circle (a whole number, so the row joins up), each a random height and width; `above` is the
            // height over the ridge line, `tallest` the tallest tree, `pixel` the width of a screen pixel.
            // Pointed trees are firs with drooping tiers, round ones are broad crowns.
            float Wood(float across, float above, float cells, float tallest, float seed, float pixel)
            {
                float x = across * cells;
                float tree = floor(x);
                float y = above / (tallest * (0.45 + 0.55 * Hash(float2(tree, seed))));
                float width = 0.7 + 0.3 * Hash(float2(tree, seed + 5.0));
                float fir = (1.0 - y) * (0.7 + 0.3 * (1.0 - frac(y * 3.5)));
                float crown = sqrt(saturate(1.0 - y * y));
                float inside = 0.5 * width * lerp(fir, crown, _TreeRound) - abs(frac(x) - 0.5);
                return saturate(inside / max(pixel * cells, 0.0001) + 0.5) * step(0.0, y) * step(y, 1.0);
            }
            v2f vert (appdata_base v)
            {
                v2f o;
                // Reason: vertices are directions from the eye, placed just inside the far plane; nearer than
                // that the sky would be drawn over distant land
                float3 direction = normalize(mul((float3x3)unity_ObjectToWorld, v.vertex.xyz));
                float3 world = _WorldSpaceCameraPos.xyz + direction * (_ProjectionParams.z * 0.9);
                o.pos = UnityWorldToClipPos(world);
                o.direction = direction;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 d = normalize(i.direction);
                float level = max(length(d.xz), 0.0001);
                float slope = d.y / level;                      // Tangent of the height above the horizon
                float elevation = atan2(d.y, level);            // The same as an angle, radians
                float2 ring = d.xz / level;                     // Compass direction as a point on a circle
                float across = atan2(d.x, d.z) / 6.2831853;     // Compass direction 0..1, images' left half first
                across = across < 0.0 ? across + 1.0 : across;

                // Open sky: the images' colour for this direction, from the horizon (texture row 0) to about
                // 60 degrees up (top row), and one colour straight overhead where all directions meet
                float rise = saturate(elevation / 1.05);
                half3 open = Field(float2(across * _MainTex_TexelSize.z, rise * (_MainTex_TexelSize.w - 1.0) + 0.5));
                open = lerp(open, _TopColor.rgb, smoothstep(0.5, 1.3, elevation));

                // Clouds on a flat layer overhead, so they keep their size and drift like a real sky: large
                // above you, small and close together towards the horizon
                float2 layer = d.xz / max(d.y + 0.1, 0.05) * float2(1.0, 1.6) + _Time.y * float2(0.006, 0.004);
                float warp = Coarse(layer * 0.45 + 7.0);
                float mass = Fine(layer + (warp - 0.5) * 1.5);
                float edge = lerp(0.7, 0.3, _CloudCover);
                float density = smoothstep(edge - 0.07, edge + 0.13, mass);
                density *= 0.75 + 0.5 * Coarse(layer * 3.3 + 4.3);
                // Reason: towards the horizon the layer is seen edge on and its detail gets finer than a pixel;
                // there the clouds merge into an even veil
                density = lerp(_CloudCover * 0.7, saturate(density), smoothstep(0.02, 0.22, d.y)) * saturate(_CloudCover * 10.0);
                // Reason: a cloud is the open sky of its own direction, darkened and tinted the way the images'
                // clouds differ from their open sky; as a ratio it can never overshoot into black or pure colour
                half3 shade = clamp(_CloudColor.rgb / max(_GapColor.rgb, 0.02), 0.25, 1.6);
                half3 sky = lerp(open, open * shade, saturate(density));
                // Stars at night: small round points that twinkle, hidden by clouds
                float2 starField = d.xz / max(d.y + 0.2, 0.05) * 70.0;
                float2 cell = floor(starField);
                float2 inCell = frac(starField) - 0.5 - (float2(Hash(cell + 7.3), Hash(cell + 1.9)) - 0.5) * 0.6;
                float bright = Hash(cell);
                float star = step(0.985, bright) * smoothstep(0.02, 0.0, dot(inCell, inCell) / (0.4 + 40.0 * (bright - 0.985)));
                sky += star * _Stars * saturate(d.y * 5.0) * (1.0 - density) * (0.65 + 0.35 * sin(_Time.y * 2.0 + Hash(cell + 3.1) * 40.0));

                // Haze: the last degrees above the horizon take Daggerfall's fog colour, which the far terrain
                // also fades to, so there is no line where the terrain ends
                sky = lerp(_HazeColor.rgb, sky, smoothstep(0.0, 0.09, slope));

                // Distant land: two ridges on the horizon with trees standing on them, the far one paler.
                // Heights are tangents (0.1 is about six degrees). The noise is read around a circle so the
                // ridges join up all the way round.
                float soft = max(fwidth(slope), 0.0004);
                float pixel = max(length(fwidth(ring)), 0.0002) / 6.2831853;
                // Reason: layered noise stays near its middle value; stretched, the ridges really rise and fall
                float hills = smoothstep(0.28, 0.72, Coarse(ring * 2.6 + 3.7));
                float peaks = pow(Crests(ring * 2.2 + 9.1), 2.4) * 1.9 + 0.12 * (Fine(ring * 13.0 + 2.0) - 0.5);
                float farRidge = _Land.x * (0.12 + 0.88 * lerp(hills, peaks, _Land.z));
                // A far wood is too small to show its trees: it only roughens the line of the hill
                farRidge += _Land.w * 0.3 * (1.0 - _Land.z) * (Fine(ring * 55.0 + 7.0) - 0.5);
                float nearRidge = _Land.y * (0.2 + 0.8 * smoothstep(0.3, 0.7, Coarse(ring * 5.3 + 21.0)));
                // Woods come in stands with thinner stretches between them
                float stand = 0.45 + 0.55 * smoothstep(0.35, 0.65, Coarse(ring * 11.0 + 50.0));
                float farLand = 1.0 - smoothstep(farRidge - soft, farRidge + soft, slope);
                float nearLand = max(1.0 - smoothstep(nearRidge - soft, nearRidge + soft, slope),
                    max(Wood(across, slope - nearRidge, 463.0, _Land.w * stand, 1.0, pixel), Wood(across, slope - nearRidge, 307.0, _Land.w * 0.75 * stand, 2.0, pixel)));

                // Each ridge is its own colour at the crest and sinks into the haze at its foot
                half3 farColor = lerp(_LandColor.rgb, _HazeColor.rgb, 0.4);
                farColor = lerp(_HazeColor.rgb, farColor, 0.25 + 0.75 * saturate(slope / max(farRidge * 0.6, 0.001)));
                sky = lerp(sky, farColor, farLand);
                half3 nearColor = lerp(_LandColor.rgb, _HazeColor.rgb, 0.15);
                nearColor = lerp(_HazeColor.rgb, nearColor, 0.3 + 0.7 * saturate(slope / max(nearRidge * 0.6, 0.001)));
                sky = lerp(sky, nearColor, nearLand);
                // Reason: matches Graphics.DrawTexture, where a 0.5 tint leaves the picture unchanged. The tint is a
                // plain vector: as a colour property it was gamma-converted to 0.21, which drew every sky at 43%
                // of its brightness, a dull grey.
                return fixed4(sky * _Tint.rgb * 2.0, 1);
            }
            ENDCG
        }
    }
}
