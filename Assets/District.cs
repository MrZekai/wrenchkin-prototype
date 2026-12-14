using UnityEngine;
using System.Collections.Generic;
namespace Wrenchkin
{
    public sealed partial class Relay
    {
        Transform door,aimMark, pulse;
        float pulseTime;
        bool checkpoint;
        readonly List<Transform> turbines=new List<Transform>();
        readonly Renderer[] bayPower=new Renderer[3];
        AudioSource speaker;
        AudioClip[] sounds;
        AudioSource motorLoop, windLoop, score;
        AudioSource Loop(string label,int length,System.Func<int,float> sample){
            float[] data=new float[length];
            for(int i=0;i<length;i++)data[i]=sample(i);
            var clip=AudioClip.Create(label,length,1,16000,false);
            clip.SetData(data,0);
            var src=gameObject.AddComponent<AudioSource>();
            src.clip=clip;src.loop=true;src.volume=0;src.Play();
            return src;
        }
        void Mix(){
            if(!score)return;
            float rpm=body && (run.Active||LabMoving)?Mathf.Clamp01(body.linearVelocity.magnitude/5f):0;
            motorLoop.pitch=.68f+rpm*1.6f;
            motorLoop.volume=build.muted||paused||!(run.Active||LabMoving)?0:.045f+.14f*rpm;
            windLoop.volume=build.muted||paused?0:.1f+.09f*rpm;
            score.volume=build.musicOff||paused?0:(run.Active||LabMoving)?.065f:.12f;
        }
        void InitSound()
        {
            if(Application.isBatchMode)return;
            if(!eye.GetComponent<AudioListener>() && !Object.FindFirstObjectByType<AudioListener>())
                eye.gameObject.AddComponent<AudioListener>();
            speaker=gameObject.AddComponent<AudioSource>(); speaker.playOnAwake=false;
            motorLoop=Loop("Rotor",16000,i=>.52f*Mathf.Sin(2*Mathf.PI*88*i/16000)+.17f*Mathf.Sin(2*Mathf.PI*264*i/16000));
            var random=new System.Random(71);
            float air=0;
            windLoop=Loop("Ducts",64000,i=>air=.974f*air+.06f*((float)random.NextDouble()-.5f));
            int[] scale={0,7,12,14,15,12,7,3, -5,2,7,10,14,10,7,2, -9,-2,3,7,10,7,3,-2, -2,5,10,14,17,14,10,5};
            score=Loop("Power lines",32*6400,i=>{
                float t=i%6400/16000f;
                float phase=2*Mathf.PI*220*Mathf.Pow(2,scale[i/6400]/12f)*t;
                return Mathf.Sin(t*2.5f*Mathf.PI)*Mathf.Exp(-4*t)*(Mathf.Sin(phase)+.28f*Mathf.Sin(phase*2));
            });
            sounds=new AudioClip[4];
            float[][] notes={new float[]{660,990},new float[]{392,523,784},new float[]{392,494,587,784,988},new float[]{294,220,147}};
            for(int i=0;i<notes.Length;i++) {
                int step=i==0?1600:3200;
                var wave=new float[step*notes[i].Length];
                for(int j=0;j<wave.Length;j++) {
                    float t=(j%step)/(float)step;
                    float a=2*Mathf.PI*notes[i][j/step]*(j%step)/24000f;
                    wave[j]=.24f*Mathf.Sin(Mathf.PI*t)*(1-t)*(Mathf.Sin(a)+.21f*Mathf.Sin(a*2));
                }
                var clip=AudioClip.Create("Bay tone "+i,wave.Length,1,24000,false);
                clip.SetData(wave,0); sounds[i]=clip;
            }
        }
        void Tone(int i)
        {
            if(i==1||i==2) pulseTime=.8f;
            if(!build.muted && speaker && !Application.isBatchMode)speaker.PlayOneShot(sounds[i]);
#if UNITY_ANDROID && !UNITY_EDITOR
            if(!build.noHaptics && i>0) Handheld.Vibrate();
#endif
        }
        void RefreshBay()
        {
            for(int i=0;i<3;i++) {
                if(!bayPower[i])bayPower[i]=Shape(garage,V((i-1)*1.34f,1.66f,-3.18f),V(1.17f,.44f,.15f),Ink).GetComponent<Renderer>();
                bayPower[i].sharedMaterial=Paint(build.MissionCompleted(i)?Mint:Ink);
            }
        }
        void Beam(Vector3 a,Vector3 b,float width,int color)
        {
            var t=Box(track,(a+b)*.5f,V(width,width,(b-a).magnitude),color);
            t.rotation=Quaternion.LookRotation(b-a,Vector3.up);
        }
        void District()
        {
            turbines.Clear(); door=null;
            pulse=Group(track,"Power pulse",Vector3.zero);
            for(int i=0;i<16;i++) {
                float a=i*Mathf.PI/8;
                Box(pulse,V(Mathf.Sin(a),0,Mathf.Cos(a)),V(.31f,.02f,.045f),Mint).localRotation=Quaternion.Euler(0,i*22.5f,0);
            }
            pulse.gameObject.SetActive(false);
            aimMark=Group(track,"Steering target",Vector3.zero);
            for(int s=-1;s<=1;s+=2) {
                Box(aimMark,V(s*.17f,0,0),V(.11f,.018f,.58f),Mint).localRotation=Quaternion.Euler(0,-s*36,0);
                Box(track,V(s*5.7f,-.5f,pickup.z*.5f),V(.4f,.55f,pickup.z+11),Ink);
                for(float z=1;z<pickup.z+6;z+=7) {
                    var x=s*7.2f;
                    if(Mission==0) {
                        // Cargo cages and reinforced corner rails.
                        float y=z<10?2.45f:.12f;
                        Shape(track,V(x,y,z),V(2.6f,1.9f,4.6f),s<0?Gold:Steel);
                        for(int k=-2;k<=2;k++)
                            Box(track,V(x,y+.95f,z+k*.82f),V(2.57f,.09f,.14f),Ink);
                    } else if(Mission==1) {
                        Shape(track,V(x,0,z),V(1.84f,4,1.84f),Ink);
                        var rotor=Group(track,"Vent rotor",V(x,2.1f,z));
                        turbines.Add(rotor);
                        for(int k=0;k<3;k++) {
                            var blade=Shape(rotor,Vector3.zero,V(.32f,.11f,2),Steel);
                            blade.localRotation=Quaternion.Euler(0,60*k,0);
                        }
                        Shape(rotor,Vector3.zero,V(.48f,.32f,.48f),Gold);
                    } else {
                        // Substation towers carry paired overhead conductors outside the drive lane.
                        for(int k=0;k<3;k++) {
                            float y=-.6f+k*1.35f;
                            Box(track,V(x,y,z),V(1.95f,.14f,1),Steel);
                            Beam(V(x-.8f,y,z),V(x+.8f,y+1.35f,z),.14f,Steel);
                            Beam(V(x+.8f,y,z),V(x-.8f,y+1.35f,z),.14f,Steel);
                        }
                        Shape(track,V(x,3.47f,z),V(2,.18f,.64f),Gold);
                        for(int j=-1;j<=1;j+=2) {
                            Shape(track,V(x+j*.72f,3.72f,z),V(.17f,.45f,.17f),Ice);
                            if(z+7<pickup.z+6)Box(track,V(x+j*.72f,3.94f,z+3.5f),V(.047f,.05f,7),Ink);
                        }
                    }
                }
            }
            if(Mission==0) {
                door=Group(track,"Yard scanner",V(0,0,6));
                Box(door,V(0,.52f,0),V(4.6f,1.06f,.2f),Gold,true);
                for(int i=-3;i<=3;i++)
                    Box(door,V(i*.61f,.52f,-.11f),V(.22f,.9f,.04f),Ink).localRotation=Quaternion.Euler(0,0,-29);
                Shape(track,V(-4.3f,1.85f,13),V(.74f,4,.86f),Gold);
                Shape(track,V(-3,3.66f,13),V(3.5f,.39f,.66f),Gold);
                Beam(V(-4.3f,2,13),V(-1.6f,3.66f,13),.18f,Steel);
            }
        }
        void AnimateStation()
        {
            Mix();
            if(run.State==Phase.Workshop)return;
            if(pulseTime>0) {
                pulseTime-=Time.deltaTime;
                pulse.position=V(bot.position.x,.14f,bot.position.z);
                float r=.9f+(.8f-pulseTime)*3.3f;
                pulse.localScale=V(r,1,r);
                pulse.gameObject.SetActive(pulseTime>0);
            }
            foreach(var rotor in turbines)rotor.Rotate(0,115*Time.deltaTime,0);
            float z=bot.position.z+(run.State==Phase.Loaded?-2:2);
            float y=Mission==1 && laneAim<-.7f?Mathf.Clamp01(Mathf.Min(z-12,22-z)/4)*.42f:0;
            aimMark.position=V(laneAim,.083f+y,z);
            aimMark.rotation=Quaternion.Euler(0,run.State==Phase.Loaded?180:0,0);
        }
    }
}
