// Lit shader for procedural VR weapon and hand models.
// Vertex colour x material colour gives leather wraps, wood grain and blade edge highlights.
// Metal highlights come from the sun and torches only. A sky reflection probe slid across the model when the head turned.
// Torches and other point lights light the models per-pixel (ForwardAdd) or per-vertex (VERTEXLIGHT_ON).
Shader "DaggerfallVR/Weapon"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _Metallic ("Metallic", Range(0,1)) = 0
        _Smoothness ("Smoothness", Range(0,1)) = 0.5
        _Pattern ("Pattern (0 none, 1 cloth, 2 leather, 3 chain, 4 plate)", Float) = 0
        _PatternScale ("Pattern cells per metre", Float) = 100
        _EmissionColor ("Glow colour (enchantments)", Color) = (0,0,0,0)
        _RimGlow ("Glow around the silhouette", Range(0,1)) = 0
        _GlowPulse ("Glow pulse strength", Range(0,1)) = 0
        _ItemTex ("Equipped item art", 2D) = "white" {}
        _UseItemTex ("Show item art", Float) = 0
        _ItemScale ("Item art size (m)", Float) = 0.4
        _PictureTex ("Weapon picture (mesh UVs, cut out by alpha)", 2D) = "white" {}
        _UsePicture ("Show weapon picture", Float) = 0
    }

    CGINCLUDE
    #include "UnityCG.cginc"
    #include "UnityLightingCommon.cginc"

    fixed4 _Color;
    half _Metallic;
    half _Smoothness;
    float _Pattern;
    float _PatternScale;
    fixed4 _EmissionColor;
    half _RimGlow;
    half _GlowPulse;
    sampler2D _ItemTex;
    float _UseItemTex;
    float _ItemScale;
    // Global (Shader.SetGlobalFloat), 0..1: chunky pixel grain and stepped lighting, like Daggerfall's
    // hand-painted sprites. Unset (0) keeps the smooth look.
    half _DFVR_Retro;

    #define RETRO_TEXELS_PER_METRE 170.0

    // Enchantment glow. Vertex alpha below 1 marks glowing faces (blade edges, runes, gems);
    // every other mesh keeps alpha 1, so they only pick up the faint silhouette rim.
    half3 Glow(fixed vertexAlpha, float3 n, float3 v)
    {
        half pulse = 1.0 + _GlowPulse * 0.3 * sin(_Time.y * 3.0);
        half rim = pow(1.0 - saturate(dot(n, v)), 3.0);
        return _EmissionColor.rgb * pulse * ((1.0 - vertexAlpha) * 1.6 + rim * _RimGlow);
    }

    struct appdata
    {
        float4 vertex : POSITION;
        float3 normal : NORMAL;
        fixed4 color : COLOR;
        float2 uv : TEXCOORD0;
    };

    float Hash(float2 p)
    {
        return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
    }

    float ValueNoise(float2 p)
    {
        float2 i = floor(p);
        float2 f = frac(p);
        f = f * f * (3.0 - 2.0 * f);
        return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
    }

    // Procedural surface detail for the body (the meshes have no UVs): projects object space onto the
    // plane facing the normal and returns an albedo multiplier.
    half PatternShade(float3 p, float3 n)
    {
        if (_Pattern < 0.5)
            return 1.0;
        float3 an = abs(n);
        float2 uv = (an.x > an.y && an.x > an.z) ? p.yz : ((an.y > an.z) ? p.xz : p.xy);
        uv *= _PatternScale;

        if (_Pattern < 1.5)
        {
            // Cloth: fine over-under weave
            return 0.9 + 0.1 * sin(uv.x * 6.2832) * sin(uv.y * 6.2832);
        }
        if (_Pattern < 2.5)
        {
            // Leather: soft mottled grain
            return 0.8 + 0.2 * (ValueNoise(uv) * 0.65 + ValueNoise(uv * 3.1) * 0.35);
        }
        if (_Pattern < 3.5)
        {
            // Chain mail: rows of interlocking rings, alternate rows offset by half a ring
            float2 cell = uv;
            cell.x += 0.5 * fmod(floor(cell.y), 2.0);
            float r = length(frac(cell) - 0.5);
            float ring = smoothstep(0.17, 0.24, r) * (1.0 - smoothstep(0.38, 0.47, r));
            return 0.35 + 0.8 * ring;
        }
        // Plate: faint brushed streaks
        return 0.93 + 0.07 * ValueNoise(float2(uv.x * 30.0, uv.y));
    }

    // Reason: the body meshes have no UVs. The armour swatch (a patch of the item's painted surface) is tiled
    // from three sides and blended by the normal, _ItemScale metres per tile, so no side shows a stretched smear.
    half4 ItemArt(float3 objPos, float3 objN)
    {
        float3 w = pow(abs(objN), 4.0);
        w /= max(w.x + w.y + w.z, 0.0001);
        float s = 1.0 / max(_ItemScale, 0.02);
        return tex2D(_ItemTex, objPos.yz * s) * w.x + tex2D(_ItemTex, objPos.xz * s) * w.y + tex2D(_ItemTex, objPos.xy * s) * w.z;
    }

    // Retro texel: object-space cells about 6 mm across, so the grain sticks to the surface instead of swimming
    float Hash3(float3 p)
    {
        return frac(sin(dot(p, float3(127.1, 311.7, 74.7))) * 43758.5453);
    }

    float3 RetroCell(float3 objPos)
    {
        return floor(objPos * RETRO_TEXELS_PER_METRE);
    }

    // Per-texel brightness jitter, like the noisy shading of hand-painted pixel art.
    // Reason: brightness only, never hue; snapping each colour channel separately turned dark metal into
    // random red, yellow and blue pixels and crushed dim blades to black
    half RetroGrain(float3 objPos)
    {
        return 1.0 + (Hash3(RetroCell(objPos)) - 0.5) * 0.16 * _DFVR_Retro;
    }

    half3 SurfaceAlbedo(float3 objPos, float3 objN, fixed4 vertColor)
    {
        half grain = RetroGrain(objPos);
        half3 procedural = _Color.rgb * vertColor.rgb * PatternShade(objPos, objN) * grain;
        if (_UseItemTex < 0.5)
            return procedural;
        half4 art = ItemArt(objPos, objN);
        // Reason: multiplying the picture by the metal tint made cuirass and blade the same grey
        return art.rgb * vertColor.rgb * grain;
    }

    sampler2D _PictureTex;
    float _UsePicture;

    // Reason: HD item pictures (DREAM) are too big for one block per pixel. The flat faces of a picture
    // weapon carry its picture through UVs and drop the see-through pixels, so the outline stays sharp.
    // Its edge walls have negative UVs and keep their vertex colour.
    half3 PictureAlbedo(float2 uv, float3 objPos, float3 objN, fixed4 vertColor)
    {
        if (_UsePicture > 0.5 && uv.x >= 0.0)
        {
            half4 art = tex2D(_PictureTex, uv);
            clip(art.a - 0.5);
            return art.rgb * vertColor.rgb * RetroGrain(objPos);
        }
        return SurfaceAlbedo(objPos, objN, vertColor);
    }

    // Light falls off in a few hard steps instead of a smooth gradient
    half RetroBand(half x, half steps)
    {
        return lerp(x, floor(x * steps + 0.5) / steps, _DFVR_Retro);
    }

    half SpecularPower()
    {
        return exp2(10.0 * _Smoothness + 1.0);
    }

    // Diffuse + highlight from one light; metals keep some diffuse so they stay readable in torchlight
    half3 LightContribution(half3 albedo, float3 n, float3 v, float3 l, half3 lightColor)
    {
        half ndl = RetroBand(saturate(dot(n, l)), 4.0);
        float3 h = normalize(l + v);
        half power = SpecularPower();
        half spec = pow(saturate(dot(n, h)), power) * (power + 8.0) / 25.0 * _Smoothness;
        spec = RetroBand(spec, 3.0);
        half3 specColor = lerp(half3(0.04, 0.04, 0.04), albedo, _Metallic);
        half3 diffuse = albedo * (1.0 - 0.7 * _Metallic);
        return lightColor * ndl * (diffuse + specColor * spec);
    }
    ENDCG

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }

        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 normal : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
                fixed4 color : TEXCOORD2;
                half3 vertexLight : TEXCOORD3;
                float3 objPos : TEXCOORD4;
                float3 objNormal : TEXCOORD5;
                float2 uv : TEXCOORD6;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.color = v.color;
                o.objPos = v.vertex.xyz;
                o.objNormal = v.normal;
                o.uv = v.uv;
                o.vertexLight = 0;
            #ifdef VERTEXLIGHT_ON
                o.vertexLight = Shade4PointLights(unity_4LightPosX0, unity_4LightPosY0, unity_4LightPosZ0,
                    unity_LightColor[0].rgb, unity_LightColor[1].rgb, unity_LightColor[2].rgb, unity_LightColor[3].rgb,
                    unity_4LightAtten0, o.worldPos, o.normal);
            #endif
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                half3 albedo = PictureAlbedo(i.uv, i.objPos, i.objNormal, i.color);
                float3 n = normalize(i.normal);
                float3 v = normalize(_WorldSpaceCameraPos - i.worldPos);

                // Reason: ShadeSH9 is the sky light probe. It slid a sky-coloured sheen over metal whenever the player turned.
                half3 ambient = half3(0.16, 0.15, 0.14);
                half3 diffuse = albedo * (1.0 - 0.7 * _Metallic);
                half3 color = diffuse * (ambient + i.vertexLight);
                float3 mainLight = _WorldSpaceLightPos0.xyz;
                if (dot(mainLight, mainLight) > 0.0001)
                    color += LightContribution(albedo, n, v, normalize(mainLight), _LightColor0.rgb);

                // Reason: the default reflection probe is a sky cubemap that does not match Daggerfall's world.
                // Sampling it made metal hands, weapons and armour flash a sliding reflection every time the head turned.
                // Highlights now come only from the sun and torches (LightContribution), which stay fixed in the world.
                color += Glow(i.color.a, n, v);

                return fixed4(color, 1);
            }
            ENDCG
        }

        Pass
        {
            Tags { "LightMode"="ForwardAdd" }
            Blend One One
            ZWrite Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdadd
            #include "AutoLight.cginc"

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 normal : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
                fixed4 color : TEXCOORD2;
                UNITY_LIGHTING_COORDS(3, 4)
                float3 objPos : TEXCOORD5;
                float3 objNormal : TEXCOORD6;
                float2 uv : TEXCOORD7;
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.color = v.color;
                o.objPos = v.vertex.xyz;
                o.objNormal = v.normal;
                o.uv = v.uv;
                UNITY_TRANSFER_LIGHTING(o, float2(0, 0));
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                half3 albedo = PictureAlbedo(i.uv, i.objPos, i.objNormal, i.color);
                float3 n = normalize(i.normal);
                float3 v = normalize(_WorldSpaceCameraPos - i.worldPos);
                float3 l = normalize(UnityWorldSpaceLightDir(i.worldPos));
                UNITY_LIGHT_ATTENUATION(atten, i, i.worldPos);
                return fixed4(LightContribution(albedo, n, v, l, _LightColor0.rgb * atten), 1);
            }
            ENDCG
        }
    }
    Fallback "Diffuse"
}
