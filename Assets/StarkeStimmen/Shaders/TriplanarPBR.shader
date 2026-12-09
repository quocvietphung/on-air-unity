// World-space triplanar PBR for URP. Used two ways:
//  - ground: the Poly Haven texture set (albedo, OpenGL normal, ARM = AO/roughness/metal) tiled by world position;
//  - palette props (the castle kit): the mesh's own palette colour from _PaletteMap (UV0) keeps each part's colour, and the
//    texture set adds real stone detail; parts whose palette colour is brown use the second (wood) set instead.
Shader "ArcaneCourtyard/TriplanarPBR"
{
    Properties
    {
        [MainColor] _BaseColor("Tint", Color) = (1, 1, 1, 1)
        _MainTex("Albedo", 2D) = "white" {}
        [Normal] _BumpMap("Normal (OpenGL)", 2D) = "bump" {}
        _MaskMap("ARM (AO, Roughness, Metal)", 2D) = "white" {}
        _Scale("World metres per tile", Float) = 3
        _NormalStrength("Normal strength", Range(0, 2)) = 1

        _PaletteMap("Palette (UV0)", 2D) = "white" {}
        _PaletteStrength("Palette strength", Range(0, 1)) = 0
        _DetailGain("Detail gain on palette", Range(0, 3)) = 1.6

        _WoodTex("Wood albedo", 2D) = "white" {}
        [Normal] _WoodBump("Wood normal", 2D) = "bump" {}
        _WoodMask("Wood ARM", 2D) = "white" {}
        _WoodScale("Wood metres per tile", Float) = 1.5
        _UseWood("Use wood set on brown palette", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_BumpMap);
            TEXTURE2D(_MaskMap);
            TEXTURE2D(_PaletteMap); SAMPLER(sampler_PaletteMap);
            TEXTURE2D(_WoodTex);
            TEXTURE2D(_WoodBump);
            TEXTURE2D(_WoodMask);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float4 _MainTex_ST;
                float4 _PaletteMap_ST;
                float _Scale;
                half _NormalStrength;
                half _PaletteStrength;
                half _DetailGain;
                float _WoodScale;
                half _UseWood;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            struct TriSample { half3 albedo; half3 normalWS; half3 arm; };

            // Triplanar sample of one texture set; whiteout-blended normals (after Ben Golus).
            TriSample SampleSet(TEXTURE2D_PARAM(albedoTex, s), TEXTURE2D(normalTex), TEXTURE2D(armTex), float3 pos, half3 n, float scale)
            {
                half3 w = pow(abs(n), 4.0h);
                w /= max(w.x + w.y + w.z, 1e-4h);
                float2 uvX = pos.zy / scale;
                float2 uvY = pos.xz / scale;
                float2 uvZ = pos.xy / scale;

                TriSample t;
                t.albedo = SAMPLE_TEXTURE2D(albedoTex, s, uvX).rgb * w.x + SAMPLE_TEXTURE2D(albedoTex, s, uvY).rgb * w.y + SAMPLE_TEXTURE2D(albedoTex, s, uvZ).rgb * w.z;
                t.arm = SAMPLE_TEXTURE2D(armTex, s, uvX).rgb * w.x + SAMPLE_TEXTURE2D(armTex, s, uvY).rgb * w.y + SAMPLE_TEXTURE2D(armTex, s, uvZ).rgb * w.z;

                half3 tnx = UnpackNormalScale(SAMPLE_TEXTURE2D(normalTex, s, uvX), _NormalStrength);
                half3 tny = UnpackNormalScale(SAMPLE_TEXTURE2D(normalTex, s, uvY), _NormalStrength);
                half3 tnz = UnpackNormalScale(SAMPLE_TEXTURE2D(normalTex, s, uvZ), _NormalStrength);
                half3 axisSign = n < 0 ? -1.0h : 1.0h;
                tnx.z *= axisSign.x; tny.z *= axisSign.y; tnz.z *= axisSign.z;
                tnx = half3(tnx.xy + n.zy, abs(tnx.z) * n.x);
                tny = half3(tny.xy + n.xz, abs(tny.z) * n.y);
                tnz = half3(tnz.xy + n.xy, abs(tnz.z) * n.z);
                t.normalWS = normalize(tnx.zyx * w.x + tny.xzy * w.y + tnz.xyz * w.z);
                return t;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half3 n = normalize(i.normalWS);
                TriSample stone = SampleSet(TEXTURE2D_ARGS(_MainTex, sampler_MainTex), _BumpMap, _MaskMap, i.positionWS, n, _Scale);

                half3 palette = SAMPLE_TEXTURE2D(_PaletteMap, sampler_PaletteMap, i.uv).rgb;
                half wood = 0;
                TriSample t = stone;
                if (_UseWood > 0.5h)
                {
                    // wood: a brown palette colour that is also fairly dark (light tan walls stay stone)
                    half paletteLuma = dot(palette, half3(0.299h, 0.587h, 0.114h));
                    wood = smoothstep(0.08h, 0.2h, palette.r - palette.b) * (1.0h - smoothstep(0.34h, 0.48h, paletteLuma)) * _PaletteStrength;
                    TriSample w = SampleSet(TEXTURE2D_ARGS(_WoodTex, sampler_MainTex), _WoodBump, _WoodMask, i.positionWS, n, _WoodScale);
                    t.albedo = lerp(stone.albedo, w.albedo, wood);
                    t.arm = lerp(stone.arm, w.arm, wood);
                    t.normalWS = normalize(lerp(stone.normalWS, w.normalWS, wood));
                }

                half luma = dot(t.albedo, half3(0.299h, 0.587h, 0.114h));
                half3 onPalette = palette * saturate(luma * _DetailGain + (1.0h - _DetailGain * 0.45h));
                half3 albedo = lerp(t.albedo, onPalette, _PaletteStrength) * _BaseColor.rgb;

                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo;
                s.alpha = 1;
                s.metallic = t.arm.b;
                s.smoothness = 1.0h - t.arm.g;
                s.occlusion = lerp(1.0h, t.arm.r, 0.8h);
                s.normalTS = half3(0, 0, 1);

                InputData d = (InputData)0;
                d.positionWS = i.positionWS;
                d.positionCS = i.positionCS;
                d.normalWS = t.normalWS;
                d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                d.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                d.fogCoord = i.fogFactor;
                d.bakedGI = SampleSH(t.normalWS);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                d.shadowMask = half4(1, 1, 1, 1);

                // fog per pixel: large ground slabs have only a few far-apart vertices, so per-vertex fog washes them out
                half fog = ComputeFogFactor(TransformWorldToHClip(i.positionWS).z);
                d.fogCoord = fog;
                half4 c = UniversalFragmentPBR(d, s);
                c.rgb = MixFog(c.rgb, fog);
                return c;
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/SHADOWCASTER"
        UsePass "Universal Render Pipeline/Lit/DEPTHONLY"
        UsePass "Universal Render Pipeline/Lit/DEPTHNORMALS"
    }

    FallBack "Universal Render Pipeline/Lit"
}
