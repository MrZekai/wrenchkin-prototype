using System;

namespace Wrenchkin
{
    public enum Socket { Wheels, Motor, Battery, Carrier }
    public enum Phase { Workshop, Outbound, Loaded, Delivered, Failed }

    [Serializable]
    public sealed class Profile
    {
        public int version = 1;
        public int wheels, motor, battery, carrier, credits, deliveries;
        public int completedMissions;
        public bool MissionUnlocked(int mission) => mission==0 || (mission==1 && (completedMissions&1)!=0);
        public bool MissionCompleted(int mission) => mission>=0 && mission<=1 && (completedMissions&(1<<mission))!=0;
        public bool Valid {
            get {
                return version == 1 && wheels >= 0 && wheels <= 2 &&
                    motor >= 0 && motor <= 2 && battery >= 0 && battery <= 2 &&
                    carrier >= 0 && carrier <= 2 && credits >= 0 && deliveries >= 0 && completedMissions>=0 && completedMissions<=3;
            }
        }
        public bool Ready { get { return Valid && wheels * motor * battery * carrier != 0; } }
        public float Radius { get { return wheels == 2 ? .46f : .32f; } }
        public float Track { get { return wheels == 2 ? .99f : .73f; } }
        public float Capacity { get { return battery == 2 ? 110 : 58; } }
        public float Torque { get { return motor == 2 ? 68 : 30; } }
        public float Mass { get { return 64 + 12*wheels + 7*motor + 16*battery + 6*carrier; } }
        public float PayloadHeight { get { return carrier == 2 ? .53f : .94f; } }
        public int Get(Socket slot)
        {
            switch(slot) {
                case Socket.Wheels: return wheels;
                case Socket.Motor: return motor;
                case Socket.Battery: return battery;
                case Socket.Carrier: return carrier;
                default: throw new ArgumentOutOfRangeException("slot");
            }
        }
        public void Remove(Socket slot) { Fit(slot,0); }
        // Measured outer bounds of the V1.2 modular mesh, including guards.
        public float Width { get { return wheels==2 ? 2.399f : 1.778f; } }
        public float LoadedHeight { get { return (-.09f*Mass+54*PayloadHeight)/(Mass+54); } }
        public float LoadedDepth { get { return -.45f*54/(Mass+54); } }
        public void Fit(Socket socket, int id)
        {
            if (id < 0 || id > 2) throw new ArgumentOutOfRangeException("id");
            switch (socket) {
                case Socket.Wheels: wheels = id; break;
                case Socket.Motor: motor = id; break;
                case Socket.Battery: battery = id; break;
                case Socket.Carrier: carrier = id; break;
                default: throw new ArgumentOutOfRangeException("socket");
            }
        }
    }

    public sealed class Contract
    {
        public Phase State { get; private set; }
        public float Energy { get; private set; }
        public string Hint { get; private set; }
        public int Reward { get; private set; }
        public bool Active { get { return State == Phase.Outbound || State == Phase.Loaded; } }
        readonly Profile build;
        readonly int mission;
        public Contract(Profile profile,int mission=0) { build = profile; this.mission=mission; }
        public bool Launch()
        {
            if (State != Phase.Workshop || !build.Ready || !build.MissionUnlocked(mission)) return false;
            State = Phase.Outbound;
            Energy = build.Capacity;
            return true;
        }
        public void Stalled(bool narrow)
        {
            if (!Active) return;
            Hint = narrow ? "Too wide. Fit Compact wheels or use the left ridge." :
                "No progress. Align with the lane or fit the Climb motor.";
            State = Phase.Failed;
        }
        public void Step(float seconds, float throttle, bool tipped, bool lost, bool atCore, bool atDock)
        {
            if (!Active) return;
            Energy = Math.Max(0f, Energy - seconds * (.36f + Math.Abs(throttle) *
                (build.motor == 2 ? 2.8f : 1.65f) * (State == Phase.Loaded ? 1.25f : 1f)));
            if (lost) Hint = "Off the platform. Line up before the split.";
            else if (tipped) Hint = "Rolled over. Try the low cradle or a wider track.";
            else if (Energy <= 0) Hint = "Cell empty. Fit a larger cell or take the shortcut.";
            else if (State == Phase.Outbound && atCore) State = Phase.Loaded;
            else if (State == Phase.Loaded && atDock) {
                State = Phase.Delivered;
                Reward = Energy >= build.Capacity * .4f ? 130 : 100;
                if(mission==1) Reward+=100;
                build.credits += Reward;
                build.deliveries++;
                build.completedMissions|=1<<mission;
            }
            if (Hint != null) State = Phase.Failed;
        }
    }
}
