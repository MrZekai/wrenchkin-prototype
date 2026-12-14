Shader "SonSinyal/MoonRim" {
 Properties {
 _Color("Finish",Color)=(1,1,1,1)
 _EmissionColor("Glow",Color)=(0,0,0,1)
 _Metallic("Metal",Float)=0
 _Smoothness("Smooth",Float)=0
 }
 SubShader {
 Pass {
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 struct O {float4 pos:SV_POSITION; float3 n:TEXCOORD0; float3 v:TEXCOORD1;};
 half4 _Color,_EmissionColor;
 O vert(appdata_base input){
    O o;o.pos=UnityObjectToClipPos(input.vertex);
    o.n=UnityObjectToWorldNormal(input.normal);
    o.v=UnityWorldSpaceViewDir(mul(unity_ObjectToWorld,input.vertex).xyz);return o;
 }
 half4 frag(O i):SV_Target {
    float3 n=normalize(i.n),v=normalize(i.v);
    float3 light=normalize(float3(-.6,.9,.42));
    float diff=saturate(dot(n,light));
    float rim=pow(1-saturate(dot(n,v)),3);
    float spec=pow(saturate(dot(n,normalize(v+light))),24);
    half3 col=_Color.rgb*(half3(.56,.73,.92)+diff*.78)+_EmissionColor.rgb;
    col+=half3(.17,.55,.69)*rim+spec*half3(.44,.77,.94);
    return half4(col,1);
 }
 ENDCG
 }
 }
}