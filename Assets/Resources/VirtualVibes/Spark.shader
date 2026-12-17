Shader "VirtualVibes/Signal" {
Properties { _Tint("Color",Color)=(1,1,1,1) _Ring("Ring",Float)=0 }
SubShader {
Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
Blend SrcAlpha OneMinusSrcAlpha
ZWrite Off Cull Off
Pass {
HLSLPROGRAM
#pragma vertex Vert
#pragma fragment Frag
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
CBUFFER_START(UnityPerMaterial)
half4 _Tint;float _Ring;
CBUFFER_END
struct Vary{float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR;};
Vary Vert(float4 p:POSITION,float2 uv:TEXCOORD0,half4 color:COLOR){
 Vary o;o.pos=TransformObjectToHClip(p.xyz);o.uv=uv*2-1;o.color=lerp(color,half4(1,1,1,1),_Ring)*_Tint;return o;
}
half4 Frag(Vary i):SV_Target{
 float d=length(i.uv);
 float phase=frac(_Time.y*.78);
 float band=1-smoothstep(.018,.048,abs(d-.83));
 float pulse=(1-smoothstep(.01,.085,abs(d-.25-phase*.7)))*(1-phase);
 float diamond=1-smoothstep(.62,.94,abs(i.uv.x)+abs(i.uv.y));
 float alpha=lerp(diamond,saturate(band+pulse+.11*(1-smoothstep(.4,.83,d))),_Ring);
 return half4(i.color.rgb*1.32,alpha*i.color.a);
}
ENDHLSL
}
}
}
