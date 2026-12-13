using System;
using System.IO;
using System.Xml.Serialization;
using Wrenchkin;

class ContractTests
{
    static int checks;
    static void Check(bool ok) { if (!ok) throw new Exception("Check " + (checks+1)); checks++; }
    static void Main()
    {
        var p = new Profile();
        Check(!new Contract(p).Launch());
        for (int mask=0; mask<16; mask++) {
            for (int i=0; i<4; i++) p.Fit((Socket)i, 1 + ((mask >> i)&1));
            var c = new Contract(p);
            Check(c.Launch() && !c.Launch());
            c.Step(1,1,false,false,false,true);
            Check(c.State == Phase.Outbound);
            c.Step(1,1,false,false,true,false);
            Check(c.State == Phase.Loaded);
            int before = p.credits;
            c.Step(1,-1,false,false,false,true);
            c.Step(1,-1,false,false,false,true);
            Check(c.State == Phase.Delivered && p.credits == before+130);
        }
        foreach (int reason in new int[]{0,1,2}) {
            var c = new Contract(p);
            Check(c.Launch());
            c.Step(reason==0 ? 500 : 1,1,reason==1,reason==2,true,false);
            Check(c.State == Phase.Failed && c.Hint != null && p.deliveries==16);
        }
        var xml = new XmlSerializer(typeof(Profile));
        var s = new StringWriter();
        xml.Serialize(s,p);
        var copy = (Profile)xml.Deserialize(new StringReader(s.ToString()));
        Check(copy.Ready && copy.credits==2080 && copy.deliveries==16);
        copy.motor = 3;
        Check(!copy.Valid);
        for(int i=0;i<4;i++) {
            var slot=(Socket)i;
            p.Remove(slot);
            Check(p.Get(slot)==0 && !new Contract(p).Launch());
            p.Fit(slot,1);
            Check(p.Ready && p.Get(slot)==1);
        }
        Check(p.Width<2.06f);
        p.wheels=2;
        Check(p.Width>2.06f);
        float high=p.LoadedHeight;
        p.carrier=2;
        Check(p.LoadedHeight<high);
        var blocked=new Contract(p);
        Check(blocked.Launch());
        blocked.Stalled(true);
        Check(blocked.State==Phase.Failed && blocked.Hint.Contains("Compact"));
        var retry=new Contract(p);
        Check(retry.Launch());
        retry.Step(20,1,false,false,true,false);
        retry.Step(1,-1,false,false,false,true);
        Check(retry.Reward==100 && p.credits==2180);
        bool rejected=false;
        try { p.Fit(Socket.Motor,3); } catch(ArgumentOutOfRangeException) { rejected=true; }
        Check(rejected && p.motor==1);
        Console.WriteLine(checks+" assertions passed");
    }
}
