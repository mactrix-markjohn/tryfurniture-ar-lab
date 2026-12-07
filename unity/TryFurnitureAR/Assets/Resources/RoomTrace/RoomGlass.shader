Shader "TryFurniture/Room Glass"
{
    // Transparent surfaces in the 3D room viewer: window glass (with a fresnel edge) and the soft ground shadow.
    Properties
    {
        _Color ("Colour", Color) = (0.74, 0.86, 0.93, 0.3)
        _MainTex ("Texture", 2D) = "white" {}
        _Fresnel ("Fresnel", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }
        Pass
        {
            Name "Room Glass"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            float _Fresnel;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv0 : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float2 uv0 : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv0 = input.uv0;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 colour = _Color * SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv0);
                float3 view = normalize(GetCameraPositionWS() - input.positionWS);
                float edge = pow(1.0 - saturate(abs(dot(normalize(input.normalWS), view))), 3.0) * _Fresnel;
                return half4(colour.rgb + edge * 0.35, saturate(colour.a + edge * 0.45));
            }
            ENDHLSL
        }
    }
}
