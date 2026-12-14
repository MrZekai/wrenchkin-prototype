Shader "Hurda/UnlitVertexColor" {
 Properties {
 _MainTex("Texture",2D)="white"{}
 _Color("Tint",Color)=(1,1,1,1)
 _UseTex("Use Texture",Float)=0
 [HideInInspector]_ZWrite("ZWrite",Float)=1
 }
 SubShader {
 Tags {"RenderType"="Transparent"}
 Pass {
 Tags {"LightMode"="SRPDefaultUnlit"}
 Cull Off
 ZWrite [_ZWrite]
 Blend SrcAlpha OneMinusSrcAlpha
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 struct A {float4 v:POSITION; float4 c:COLOR; float2 uv:TEXCOORD0;};
 struct V {float4 p:SV_POSITION; float4 c:COLOR; float2 uv:TEXCOORD0;};
 sampler2D _MainTex;
 float4 _MainTex_ST;
 float4 _Color;
 float _UseTex;
 V vert(A a){
    V o;
    o.p=UnityObjectToClipPos(a.v);
    float3 rgb=a.c.rgb;
#if !defined(UNITY_COLORSPACE_GAMMA)
    rgb=GammaToLinearSpace(rgb);
#endif
    o.c=float4(rgb,a.c.a)*_Color;
    o.uv=TRANSFORM_TEX(a.uv,_MainTex);
    return o;
 }
 float4 frag(V i):SV_Target {
    float4 t=lerp(float4(1,1,1,1),tex2D(_MainTex,i.uv),_UseTex);
    return i.c*t;
 }
 ENDCG
 }
 }
}
