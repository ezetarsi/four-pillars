// Sky with three colors: below, at the horizon and above.
Shader "Four Pillars/Gradient Sky"
{
    Properties
    {
        _Top ("Top", Color) = (0.5, 0.52, 0.75, 1)
        _Horizon ("Horizon", Color) = (0.95, 0.72, 0.6, 1)
        _Bottom ("Bottom", Color) = (0.75, 0.62, 0.72, 1)
        _Spread ("Spread", Range(0.2, 3)) = 0.7
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Top, _Horizon, _Bottom;
                half _Spread;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 direction : TEXCOORD0; };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.direction = input.positionOS.xyz;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half height = normalize(input.direction).y;
                return lerp(_Horizon, height > 0 ? _Top : _Bottom, pow(abs(height), _Spread));
            }
            ENDHLSL
        }
    }
}
