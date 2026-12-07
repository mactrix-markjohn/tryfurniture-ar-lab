Shader "TryFurniture/Room Model"
{
    // Soft daylight look for the 3D room viewer, independent of scene lights:
    // sky/ground ambient, a warm key light with wrap, and baked or procedural corner shading.
    Properties
    {
        _Color ("Colour", Color) = (0.95, 0.94, 0.91, 1)
        _MainTex ("Albedo", 2D) = "white" {}
        _ShadeTex ("Floor shading (UV2)", 2D) = "white" {}
        _WallShade ("Inside wall shading", Float) = 0
        _Gloss ("Gloss", Float) = 0
        _Highlight ("Selected", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "RenderType" = "Opaque" }
        Pass
        {
            Name "Room Model"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_ShadeTex); SAMPLER(sampler_ShadeTex);

            CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            float4 _MainTex_ST;
            float _WallShade;
            float _Gloss;
            float _Highlight;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv0 : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float2 uv0 : TEXCOORD1;
                float2 uv1 : TEXCOORD2;
                float3 positionWS : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv0 = input.uv0;
                output.uv1 = input.uv1;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 n = normalize(input.normalWS);
                float3 albedo = _Color.rgb * SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, TRANSFORM_TEX(input.uv0, _MainTex)).rgb;

                float shade = SAMPLE_TEXTURE2D(_ShadeTex, sampler_ShadeTex, input.uv1).r;
                if (_WallShade > 0.5)
                {
                    // Darker near the floor and into corners, like soft light settling.
                    shade = lerp(0.8, 1.0, smoothstep(0.0, 0.5, input.uv1.y)) * lerp(0.84, 1.0, smoothstep(0.0, 0.4, input.uv1.x));
                }

                float3 ambient = float3(1.0, 0.98, 0.95) * lerp(0.78, 0.87, n.y * 0.5 + 0.5);
                // Key light from above and behind the viewer, so the walls you look at are lit.
                float3 towardCamera = UNITY_MATRIX_V[2].xyz;
                float3 cameraRight = UNITY_MATRIX_V[0].xyz;
                float3 keyDirection = normalize(towardCamera * 0.6 + float3(0, 0.85, 0) + cameraRight * 0.3);
                float key = saturate((dot(n, keyDirection) + 0.35) / 1.35);
                float3 lit = albedo * (ambient + float3(1.0, 0.97, 0.92) * key * 0.3) * shade;

                if (_Gloss > 0)
                {
                    float3 view = normalize(GetCameraPositionWS() - input.positionWS);
                    float3 halfway = normalize(view + keyDirection);
                    lit += pow(saturate(dot(n, halfway)), 60.0) * _Gloss * 0.35;
                    lit += pow(1.0 - saturate(dot(n, view)), 5.0) * _Gloss * 0.12;
                }
                // Selected surfaces glow softly in the app's accent colour.
                lit = lerp(lit, float3(0.94, 0.63, 0.15), 0.22 * _Highlight);
                return half4(lit, 1);
            }
            ENDHLSL
        }
    }
}
