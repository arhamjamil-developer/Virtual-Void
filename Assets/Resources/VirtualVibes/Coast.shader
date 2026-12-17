Shader "VirtualVibes/CoastalWater" {
SubShader {
Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
Pass {
HLSLPROGRAM
#pragma vertex Vert
#pragma fragment Frag
#pragma multi_compile_fog
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
struct Vary {float4 pos:SV_POSITION; float3 world:TEXCOORD0; float fog:TEXCOORD1;};
Vary Vert(float4 p:POSITION){
 Vary o;o.world=TransformObjectToWorld(p.xyz);o.pos=TransformWorldToHClip(o.world);
 o.fog=ComputeFogFactor(o.pos.z);return o;
}
half4 Frag(Vary i):SV_Target{
 float2 p=i.world.xz;
 float t=_Time.y*.8;
 float ripple=sin(p.x*1.7+p.y*2+t)+.55*sin(p.y*5.5-t*1.7+sin(p.x*2+t))+.27*sin(p.x*5-p.y*7+t*2);
 float edge=length(max(abs(p-float2(50,15))-float2(50,85),0));
 float horizon=1-saturate(normalize(_WorldSpaceCameraPos-i.world).y);
 half3 c=lerp(half3(.024,.49,.46),half3(.013,.16,.32),smoothstep(.2,24,edge+.4*ripple));
 c=lerp(c,half3(.22,.61,.79),pow(horizon,4)*.73);
 c+=.035*ripple+.36*smoothstep(1.52,1.8,ripple);
 c+=half3(.37,.55,.51)*(1-smoothstep(.16,.66,abs(edge-1.1+.25*ripple)));
 return half4(MixFog(c,i.fog),1);
}
ENDHLSL
}
}
}
