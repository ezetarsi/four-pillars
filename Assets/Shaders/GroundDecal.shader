// A drawing that lies on the floor and follows its steps. The mesh is a cube: whatever it wraps gets painted from above.
// The texture is a mask: red stands still, green turns one way and blue the other.
Shader "Four Pillars/GroundDecal"
{
    Properties
    {
        [NoScaleOffset] _MainTex("Mask", 2D) = "black" {}
        [HDR] [MainColor] _Color("Color", Color) = (1, 0.2, 0.1, 1)
        [HDR] _Accent("Color of what turns", Color) = (1, 0.7, 0.3, 1)
        _Turns("Turns per second (green, blue)", Vector) = (0.03, -0.05, 0, 0)
        _Pulse("Pulse", Range(0, 1)) = 0.15
        _Alpha("Alpha", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-50" "RenderType" = "Transparent" "IgnoreProjector" = "True" "DisableBatching" = "True" }
        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend One OneMinusSrcAlpha
            // The back faces, so it stays with the camera inside.
            Cull Front
            ZTest Always
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _Color, _Accent;
                float4 _Turns;
                half _Pulse, _Alpha;
            CBUFFER_END

            float4 Vert(float3 position : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(position);
            }

            half3 Mask(float2 p, float turns, float blur = 0)
            {
                float s, c;
                sincos(frac(_Time.y * turns) * TWO_PI, s, c);
                float2 uv = float2(c * p.x - s * p.y, s * p.x + c * p.y) * 0.5 + 0.5;
                return SAMPLE_TEXTURE2D_BIAS(_MainTex, sampler_MainTex, uv, blur).rgb;
            }

            half4 Frag(float4 position : SV_POSITION) : SV_Target
            {
                float2 screen = GetNormalizedScreenSpaceUV(position);
                float depth = SampleSceneDepth(screen);
                #if !UNITY_REVERSED_Z
                    depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, depth);
                #endif
                float3 world = ComputeWorldSpacePosition(screen, depth, UNITY_MATRIX_I_VP);
                float3 local = TransformWorldToObject(world);
                float3 up = normalize(cross(ddy(world), ddx(world)));
                float2 p = local.xz * 2;

                half still = Mask(p, 0).r, one = Mask(p, _Turns.x).g, other = Mask(p, _Turns.y).b;
                half turning = max(one, other);
                half strength = saturate(max(still, turning));
                half3 color = lerp(_Color.rgb, _Accent.rgb, saturate(turning * 1.5 - still));
                color *= lerp(0.5, 1, strength);
                color += smoothstep(0.85, 1, strength) * 0.12 * Max3(color.r, color.g, color.b);

                // A dark shade around the lines, so they also stand out on light stone.
                half shade = max(Mask(p, 0, 3).r, max(Mask(p, _Turns.x, 3).g, Mask(p, _Turns.y, 3).b));
                half lines = pow(strength, 0.7);
                strength = max(lines, saturate(shade * 1.3) * 0.75);
                color *= lines / max(strength, 0.001);

                // Only on floors, and never up the legs of somebody.
                half fade = smoothstep(0.55, 0.85, abs(up.y)) * smoothstep(0.5, 0.35, abs(local.y));
                fade *= all(abs(local) < 0.5) ? 1 : 0;
                fade *= 1 - _Pulse * (0.5 + 0.5 * sin(_Time.y * 4));
                half alpha = strength * fade * _Alpha * _Color.a;
                return half4(color * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
