using UnityEngine;
using System.Collections.Generic;

namespace Wrenchkin
{
    // One shared unit mesh per shape. Each bevel has a separate flat normal.
    public static class Geometry
    {
        public static Mesh Chamfer()
        {
            var v = new List<Vector3>();
            var t = new List<int>();
            Vector2[] outline = {
                new Vector2(-.36f,-.5f),new Vector2(.36f,-.5f),new Vector2(.5f,-.36f),
                new Vector2(.5f,.36f),new Vector2(.36f,.5f),new Vector2(-.36f,.5f),
                new Vector2(-.5f,.36f),new Vector2(-.5f,-.36f)
            };
            for(int i=0;i<8;i++) {
                Vector2 a=outline[i], b=outline[(i+1)%8];
                float[] levels={-.5f,-.32f,.32f,.5f};
                float[] widths={.87f,1,1,.87f};
                for(int j=0;j<3;j++) {
                    int n=v.Count;
                    v.Add(Point(a,levels[j],widths[j]));
                    v.Add(Point(a,levels[j+1],widths[j+1]));
                    v.Add(Point(b,levels[j+1],widths[j+1]));
                    v.Add(Point(b,levels[j],widths[j]));
                    t.AddRange(new[]{n,n+1,n+2,n,n+2,n+3});
                }
                foreach(int sign in new[]{-1,1}) {
                    int n=v.Count;
                    v.Add(Vector3.up*(sign*.5f));
                    v.Add(Point(sign>0?b:a,sign*.5f,.87f));
                    v.Add(Point(sign>0?a:b,sign*.5f,.87f));
                    t.AddRange(new[]{n,n+1,n+2});
                }
            }
            var m = new Mesh { name="Octagonal shell" };
            m.SetVertices(v); m.SetTriangles(t,0); m.RecalculateNormals();
            return m;
        }
        static Vector3 Point(Vector2 a,float y,float s) => new Vector3(a.x*s,y,a.y*s);

        // Axial profile swept about X. The outer shoulder alternates tread height.
        public static Mesh Lathe(bool tread)
        {
            const int count=64;
            Vector2[] profile = tread ? new[]{
                new Vector2(-.5f,.59f),new Vector2(-.5f,.86f),new Vector2(-.36f,.97f),
                new Vector2(.36f,.97f),new Vector2(.5f,.86f),new Vector2(.5f,.59f)
            } : new[]{new Vector2(-.5f,.001f),new Vector2(-.5f,.88f),new Vector2(-.38f,1),
                new Vector2(.38f,1),new Vector2(.5f,.88f),new Vector2(.5f,.001f)};
            int k=profile.Length;
            Vector3[] v=new Vector3[count*k];
            var t=new List<int>();
            for(int i=0;i<count;i++) {
                float a=i*Mathf.PI*2/count;
                for(int j=0;j<k;j++) {
                    float r=profile[j].y;
                    if(tread && (j==2 || j==3)) r=i%4<2?1:.925f;
                    int n=i*k+j, next=((i+1)%count)*k;
                    v[n]=new Vector3(profile[j].x,r*Mathf.Cos(a),r*Mathf.Sin(a));
                    int b=next+j,c=next+(j+1)%k,d=i*k+(j+1)%k;
                    t.AddRange(new[]{n,b,c,n,c,d});
                }
            }
            var m=new Mesh {name=tread?"Ribbed rubber":"Turned hub",vertices=v,triangles=t.ToArray()};
            m.RecalculateNormals();
            return m;
        }
    }

    public sealed partial class Relay
    {
        const int Ink=0x172636, Steel=0x526B80, Ice=0xD6E6DB, Gold=0xFF992F, Mint=0x25F5D0, Tire=0x10171F;
        Mesh shell,rubber,hub;
        readonly Dictionary<int,Material> paints=new Dictionary<int,Material>();
        Material Paint(int rgb)
        {
            if(paints.TryGetValue(rgb,out var mat)) return mat;
            mat=new Material(lit);
            mat.color=new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
            mat.SetFloat("_Metallic",rgb==Steel ? .78f:.12f);
            mat.SetFloat("_Smoothness",rgb==Tire ? .15f:.48f);
            if(rgb==Mint) {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor",mat.color*.6f);
            }
            paints.Add(rgb,mat);
            return mat;
        }
        static Vector3 V(float x,float y,float z) => new Vector3(x,y,z);
        Transform Group(Transform parent,string label,Vector3 position)
        {
            var t=new GameObject(label).transform;
            t.SetParent(parent,false); t.localPosition=position;
            return t;
        }
        Transform Shape(Transform p,Vector3 at,Vector3 size,int color,Mesh mesh=null,bool solid=false)
        {
            var t=Group(p,"Panel",at);
            t.localScale=size;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh?mesh:shell;
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial=Paint(color);
            if(solid) t.gameObject.AddComponent<BoxCollider>();
            return t;
        }
        Transform Box(Transform p,Vector3 at,Vector3 size,int color,bool solid=false)
        {
            var obj=GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.transform.SetParent(p,false);
            obj.transform.localPosition=at; obj.transform.localScale=size;
            obj.GetComponent<Renderer>().sharedMaterial=Paint(color);
            if(!solid) {
                var col=obj.GetComponent<Collider>();
                col.enabled=false; Destroy(col);
            }
            return obj.transform;
        }
        void OnDestroy()
        {
            QaDispose();
            foreach(var loop in new[]{motorLoop,windLoop,score}) if(loop && loop.clip)Destroy(loop.clip);
            if(sounds!=null) foreach(var clip in sounds) if(clip) Destroy(clip);
            if(paused) Time.timeScale=1;
            foreach(var m in paints.Values) Destroy(m);
            Destroy(shell); Destroy(rubber); Destroy(hub);
        }
    }
}
