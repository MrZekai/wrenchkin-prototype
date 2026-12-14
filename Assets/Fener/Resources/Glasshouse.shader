Shader "SonSinyal/Glasshouse"
{
    Properties {
        _MainTex("Greenhouse",2D)="white"{}
        _Ada("Echo",2D)="black"{}
        _Vine("Thorns",2D)="black"{}
        _Beyond("Raincoat",2D)="black"{}
    }
    SubShader {
        Tags { "Queue"="Background" "RenderType"="Opaque" }
        Pass {
            Cull Off ZWrite Off ZTest Always
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            struct Out {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;};
            Out vert(appdata_base v){
                Out o;o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.texcoord.xy;return o;
            }
            sampler2D _MainTex,_Vine,_Beyond,_Ada;
            float4 _Echo;
            float4 _Beam,_State,_Goal,_Foot;
            float hash(float2 p){float3 q=frac(p.xyx*.1031);q+=dot(q,q.yzx+33.33);return frac((q.x+q.y)*q.z);}
            float glow(float2 p,float r){return saturate(1-dot(p,p)/(r*r));}
            half4 frag(Out i):SV_Target {
                float2 uv=i.uv;
                float2 p=uv*float2(2,1);
                float2 door=p-float2(1.417,.79);
                float d=length(door);
                float t=_Time.y;
                float opening=_State.z;
                float2 delta=p-_Beam.xy;
                float along=dot(delta,_Beam.zw);
                float crossD=abs(delta.x*_Beam.w-delta.y*_Beam.z);
                float cone=(1-smoothstep(.35,1,crossD/(.012+.245*max(0,along))))*
                    smoothstep(.001,.043,along)*(1-smoothstep(.28,.91,along))*_State.x;
                float2 sampleUV=uv;
                if(d<.106){
                    float rot=opening*1.35;
                    sampleUV=float2(.7085,.79)+float2(.5,1)*mul(float2x2(cos(rot),-sin(rot),sin(rot),cos(rot)),door);
                }
                half3 col=tex2D(_MainTex,sampleUV).rgb;
                col*=.78+.22*smoothstep(.05,.4,uv.y);
                col+=half3(.03,.11,.14)*glow(p-float2(.647,.92),.39);
                float2 v=door/float2(.448,.384)+.5;
                v.x+=.003*sin(t*1.4+v.y*12);
                half4 leaves=tex2D(_Vine,saturate(v));
                float amount=leaves.a*step(max(abs(v.x-.5),abs(v.y-.5)),.499);
                float dissolve=saturate(_State.y*1.35+.24*cone-opening*.02);
                float fade=smoothstep(.0,.13,d*2.7+.26*leaves.b+.14-dissolve);
                col=lerp(col,leaves.rgb*(.55+.28*cone),amount*fade);
                col+=half3(.12,.67,.67)*amount*fade*(1-fade)*2;
                float pulse=.55+.45*sin(t*4);
                col+=half3(.13,.96,.93)*glow(door,.017)*(.28+pulse*.5+_State.y)*(1-opening);
                col+=half3(.16,.88,.86)*(1-smoothstep(.001,.004,abs(d-.031)))*_State.y*(1-opening);
                col+=half3(.95,.58,.21)*cone*(.26+col*.9)*(1-opening*.7);
                float2 grid=(p+float2(.01*sin(t+uv.y*13),t*.014))*36;
                float speck=hash(floor(grid));
                col+=half3(1,.79,.43)*glow(frac(grid)-.5,.075)*step(.73,speck)*cone;
                float2 radio=p-float2(.46,.742);
                col+=half3(.08,.78,.9)*glow(radio,.032)*pulse;
                col+=half3(.1,.59,.63)*(1-smoothstep(.001,.004,abs(length(radio)-.073*frac(t*.52))))*(1-frac(t*.52))*(1-_Echo.w);
                col+=half3(.1,.45,.5)*glow(radio,.11)*_State.w;
                float2 memory=(p-float2(.522,.513))/float2(.442,.462)+.5;
                memory.x+=.003*sin(memory.y*16+t*1.8);
                half4 engineer=tex2D(_Ada,saturate(memory));
                float a=engineer.a*step(max(abs(memory.x-.5),abs(memory.y-.5)),.498)*_Echo.x;
                col+=half3(.015,.16,.17)*glow(p-float2(.538,.546),.32)*_Echo.x;
                col=lerp(col,engineer.rgb*half3(.92,1,1.08)+half3(.025,.16,.19),a*(.79+.045*sin(t*3+memory.y*31)));
                col+=half3(.16,.66,.68)*a*_Echo.y;
                float2 signal=door-float2(0,.125);
                col+=half3(.25,1,.95)*glow(signal,.076)*(_Echo.z+.14*_Echo.w*pulse);
                col+=half3(.25,1,.95)*glow(door,.13)*_Echo.z;
                col+=half3(.95,.56,.11)*glow(delta,.24)*_Echo.y;
                float2 shadow=(p-_Foot.xy)/float2(.119,.067);
                col*=1-.76*saturate(1-dot(shadow,shadow));
                float2 target=p-_Goal.xy;
                target.y*=1.24;
                col+=half3(.12,.9,.82)*(1-smoothstep(.001,.004,abs(length(target)-.035)))*_Goal.z;
                float hole=1-smoothstep(.0,.003,d-.105*opening);
                half3 room=tex2D(_Beyond,saturate(door/.211+.5)).rgb;
                col=lerp(col,room,hole*step(.01,opening));
                col+=half3(.84,.5,.21)*glow(door,.14)*opening*.14;
                return half4(col,1);
            }
            ENDCG
        }
    }
}
