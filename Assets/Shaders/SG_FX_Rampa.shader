Shader "Four Pillars/SG_FX_Rampa"
{
 Properties
 {
  [MainTexture] _MainTex("Gris o color",2D)="white"{}
  _Ramp("Rampa",2D)="white"{}
  [HDR] [MainColor] _Color("Tinte",Color)=(1,1,1,1)
  [Toggle] _Raw("Usar color del archivo",Float)=0
  [Enum(Normal,10,Suma,1)] _Dst("Mezcla",Float)=10
  _Noise("Erosion",2D)="white"{}
  _Erode("Cantidad de erosion",Range(0,1))=0
  _Feather("Suavidad",Range(0.001,0.5))=0.065
  _Scroll("Desplazamiento del ruido XY",Vector)=(0,0,0,0)
  _Soft("Fundido con escena (metros)",Range(0,3))=0
  [Toggle] _Flip("Mezclar cuadros (UV2 + AnimBlend)",Float)=0
  _WarpMap("Normal para refraccion",2D)="bump"{}
  _Warp("Refraccion",Range(0,.08))=0
  _Progress("Tiempo de area",Range(0,1))=1
  _Clock("Mascara de progreso",2D)="black"{}
 }
 SubShader
 {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
  Pass
  {
   Tags {"LightMode"="SRPDefaultUnlit"}
   Blend SrcAlpha [_Dst], One OneMinusSrcAlpha
   ZWrite Off
   Cull Off
   HLSLPROGRAM
   #pragma target 3.0
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
   TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
   TEXTURE2D(_Ramp); SAMPLER(sampler_Ramp);
   TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
   TEXTURE2D(_Clock); SAMPLER(sampler_Clock);
   TEXTURE2D(_WarpMap); SAMPLER(sampler_WarpMap);
   CBUFFER_START(UnityPerMaterial)
    float4 _MainTex_ST,_Noise_ST,_WarpMap_ST,_Scroll;
    half4 _Color;
    float _Raw,_Erode,_Feather,_Soft,_Flip,_Warp,_Progress,_Dst;
   CBUFFER_END
   struct Attributes {
    float4 vertex:POSITION;
    half4 color:COLOR;
    float4 uv:TEXCOORD0;
    float blend:TEXCOORD1;
   };
   struct Output {
    float4 pos:SV_POSITION;
    half4 color:COLOR;
    float4 uv:TEXCOORD0;
    float2 info:TEXCOORD1;
   };
   Output vert(Attributes i){
    Output o;
    o.pos=TransformObjectToHClip(i.vertex.xyz);
    o.color=i.color*_Color;
    o.uv=i.uv*_MainTex_ST.xyxy+_MainTex_ST.zwzw;
    o.info=float2(i.blend,-TransformWorldToView(TransformObjectToWorld(i.vertex.xyz)).z);
    return o;
   }
   half4 frag(Output i):SV_Target{
    float2 uv=i.uv.xy;
    half4 tex=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv);
    if (_Flip>.5) tex=lerp(tex,SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv.zw),saturate(i.info.x));
    half3 col=tex.rgb;
    if (_Raw<.5) col=SAMPLE_TEXTURE2D(_Ramp,sampler_Ramp,float2((tex.r*255.0+.5)/256.0,.5)).rgb;
    half alpha=tex.a*i.color.a;
    if (_Erode>0){
     float n=SAMPLE_TEXTURE2D(_Noise,sampler_Noise,TRANSFORM_TEX(uv,_Noise)+_Scroll.xy*_Time.y).r;
     float edge=lerp(-_Feather,1+_Feather,_Erode);
     alpha*=smoothstep(edge-_Feather,edge+_Feather,n);
    }
    if (_Progress<1) alpha*=step(SAMPLE_TEXTURE2D(_Clock,sampler_Clock,uv).r,_Progress)*step(.00001,_Progress);
    float2 screen=GetNormalizedScreenSpaceUV(i.pos);
    if (_Soft>.0001){
     float depth=SampleSceneDepth(screen);
     float eye=LinearEyeDepth(depth,_ZBufferParams);
     if(unity_OrthoParams.w>.5) eye=LinearDepthToEyeDepth(depth);
     alpha*=saturate((eye-i.info.y)/_Soft);
    }
    col*=i.color.rgb;
    if(_Warp>0){
     half2 shift=UnpackNormal(SAMPLE_TEXTURE2D(_WarpMap,sampler_WarpMap,TRANSFORM_TEX(uv,_WarpMap))).xy;
     col=lerp(col,SampleSceneColor(saturate(screen+shift*_Warp)),.68);
    }
    return half4(col,alpha);
   }
   ENDHLSL
  }
 }
}
