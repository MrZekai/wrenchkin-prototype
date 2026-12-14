using UnityEngine;
namespace Wrenchkin
{
    public sealed partial class Relay
    {
        static readonly string[] Pairs={"KÖPRÜ  +  MIKNATIS","KÖPRÜ  +  KALKAN","MIKNATIS  +  KALKAN"};
        static readonly int[] Kits={3,5,6};
        void LabGui(){
            int id=lab.id;
            string name=(id+1).ToString("00")+"    /    "+Friends[id];
            if(lab.state==Stage.Fit){
                Panel(Area(.02f,.03f,.46f,.94f),Navy);
                Text(.05f,.06f,.40f,.06f,"KURTARMA   /   "+name+"     "+LabBest(id)+" / 3");
                string route="";
                foreach(char ch in lab.Path)route+=(route.Length==0?"":"  >  ")+Hazards[ch-'0'];
                Text(.05f,.127f,.40f,.123f,route);
                Text(.05f,.25f,.40f,.077f,lab.message!=""?lab.message:"Rotaya uygun ikiliyi tak.");
                for(int i=0;i<3;i++)
                    if(Tap(.05f,.34f+i*.124f,.397f,.107f,Pairs[i],lab.kit==Kits[i]))SelectKit(Kits[i]);
                if(Tap(.05f,.727f,.397f,.12f,"BAŞLAT",true)){StartLab();return;}
                if(Tap(.05f,.861f,.397f,.084f,"ANA MENÜ")){ExitLab();return;}
                Panel(Area(.505f,.04f,.47f,.17f),Navy);
                Text(.526f,.06f,.43f,.125f,Friends[id]+" yardım bekliyor. MOTE kendi gider. İşaret gelince ekrana dokun.");
                for(int i=0;i<10;i++){
                    GUI.enabled=i<=SavedCount;
                    if(Tap(.505f+i%5*.096f,.734f+(i/5)*.117f,.084f,.102f,GUI.enabled?(i+1).ToString():"-",i==id)){
                        GUI.enabled=true;OpenLab(i);return;
                    }
                }
                GUI.enabled=true;
                return;
            }
            if(paused){
                Panel(Area(.24f,.13f,.52f,.74f),Navy);
                Text(.29f,.19f,.42f,.09f,name);
                if(Tap(.29f,.31f,.42f,.12f,"DEVAM",true))LabPause(false);
                if(Tap(.29f,.45f,.42f,.12f,"EKİPMANI DEĞİŞTİR"))LabPreview();
                if(qa!=null && Tap(.29f,.59f,.42f,.105f,"RAPOR"))qaPanel=true;
                if(Tap(.29f,.713f,.42f,.105f,"ANA MENÜ"))ExitLab();
                return;
            }
            if(lab.state==Stage.Won || lab.state==Stage.Lost){
                Panel(Area(.02f,.025f,.96f,.153f),Navy);
                FitLabel(Area(.04f,.04f,.92f,.12f),LabWon?Friends[id]+" KURTULDU!    "+lab.stars+" / 3 YILDIZ    +"+lab.payout+" CR":lab.message,center);
                Panel(Area(.02f,.678f,.96f,.3f),Navy);
                Text(.05f,.686f,.9f,.082f,"Tam isabet  "+lab.perfect+" / "+lab.Path.Length+"     •     "+lab.clock.ToString("0.0")+" sn     •     Yuvada  "+SavedCount+" / 10");
                if(Tap(.045f,.79f,.25f,.15f,"EKİPMAN")){LabPreview();return;}
                if(Tap(.315f,.79f,.25f,.15f,"ANA MENÜ")){ExitLab();return;}
                if(Tap(.585f,.79f,.37f,.15f,LabWon?(id<9?"SONRAKİ KURTARMA":"YUVAYA DÖN"):"TEKRAR DENE",true)){
                    if(!LabWon)StartLab();else if(id<9)OpenLab(id+1);else ExitLab();
                }
                return;
            }
            if(lab.state==Stage.Reunion)return;
            Panel(Area(.02f,.03f,.72f,.125f),Navy);
            Text(.045f,.042f,.65f,.067f,name+"     /     "+lab.step+" / "+lab.Path.Length+"    •    "+Mathf.Max(0,lab.End-bot.position.z).ToString("0")+" m");
            Bar(Area(.045f,.111f,.66f,.018f),bot.position.z/(lab.End-2.1f),Aqua);
            if(Tap(.765f,.03f,.21f,.125f,"DURAKLAT")){LabPause(true);return;}
            int k=lab.Tool;
            bool ready=k>=0 && DistanceToTool<=6.5f && !lab.moving;
            Panel(Area(.08f,.755f,.84f,.21f),Navy);
            string hint=lab.glow>0?lab.message:k<0?Friends[id]+" sinyali alındı!":
                !ready?Hazards[k]+" yaklaşıyor  /  "+ToolNames[k]+" hazır":
                k==2?"KALKAN   /   Işık ortadayken dokun":ToolNames[k]+"   /   "+(k==0?"ŞİMDİ DOKUN":Actions[k]);
            FitLabel(Area(.1f,.77f,.8f,.087f),hint,center);
            if(ready){
                float p=k==2?.5f+PulsePhase*.48f:Mathf.Clamp01((6.5f-DistanceToTool)/3.15f);
                Panel(Area(.13f,.88f,.74f,.042f),SteelTint);
                float from=k==2?.174f:.413f;
                Panel(Area(.13f+.74f*from,.88f,.74f*(k==2?.652f:.52f),.042f),Aqua);
                Panel(Area(.12f+.74f*p,.864f,.02f,.074f),Amber);
                if(k==1)Bar(Area(.13f,.934f,.74f,.014f),lab.charge,Amber);
                if(lab.wait>0)Bar(Area(.13f,.764f,.74f,.009f),1-lab.wait/(id<3?12:5),Amber);
            }else Text(.14f,.856f,.72f,.073f,k<0?"Kurtarma bağlantısı kuruluyor":"Turkuaz bölgede tetikle, bonus yıldız kazan.");
        }
    }
}
