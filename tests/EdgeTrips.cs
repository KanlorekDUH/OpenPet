using System;
using System.Drawing;

namespace OpenPet
{
    internal static class EdgeTrips
    {
        static readonly Rectangle screen=new Rectangle(-1920,-100,1920,1040);

        static void Place(Motion m,Point at,ref double now){
            m.Grab(at,now);
            m.Release(at,now+=.3,true,true);
        }

        // Measure the release position before the fall adds horizontal travel.
        static double Cross(Motion m,ref double now,double dt){
            double x=m.X,span=(m.Left?m.Min:m.Max)-x;
            for(int i=0;m.Mode=="ceiling"&&i<2000;i++)m.Tick(now+=dt,dt,"",false);
            if(!m.Airborne||m.Y!=m.TopLimit)throw new Exception("Ceiling trip did not finish in a drop");
            return (m.X-x)/span;
        }

        static double Trip(int seed,bool left,bool direct,double dt){
            var m=new Motion(184,screen,left?0:1,0,seed);
            double t=0;
            if(direct)Place(m,new Point(screen.Left+(left?520:1400),screen.Top),ref t);
            else{
                m.StartTrip(t);
                for(int i=0;m.Mode=="climbing"&&i<1000;i++)m.Tick(t+=dt,dt,"",false);
            }
            if(m.Mode!="ceiling"||m.Left==left)throw new Exception("Expected a swing away from the starting side");
            double start=t,ratio=Cross(m,ref t,dt);
            if(t-start<1.85||!(ratio>0&&ratio<=1))throw new Exception("Invalid swing length");
            for(int i=0;m.Airborne&&i<200;i++)m.Tick(t+=dt,dt,"",false);
            if(!m.Recovering||m.LandedAt!=t||m.Y!=screen.Bottom)throw new Exception("Missing landing after swing");
            return ratio;
        }

        internal static void Check(Action<bool,string> ok){
            const int count=250;
            int totalEarly=0,wallJumps=0;
            foreach(bool left in new[]{true,false}){
                foreach(bool direct in new[]{true,false}){
                    int early=0,shorter=0,middle=0,longer=0;
                    for(int seed=1;seed<=count;seed++){
                        double a=Trip(seed,left,direct,.016),b=Trip(seed,left,direct,.067);
                        ok(Math.Abs(a-b)<.000001,"release distance independent of refresh rate");
                        if(a>.999)continue;
                        early++;
                        if(a<.4)shorter++;else if(a>.6)longer++;else middle++;
                    }
                    ok(early>count*.65&&early<count*.95,"sometimes reach the other corner");
                    ok(shorter>0&&middle>shorter&&middle>longer&&longer>0,"varied routes favour the middle");
                    totalEarly+=early;
                }
                int jumps=0,roamJump=0,roamTurn=0;
                for(int seed=1;seed<=count;seed++){
                    var m=new Motion(184,screen,left?0:1,0,seed);
                    double t=0;
                    Place(m,new Point(left?screen.Left:screen.Right-1,screen.Bottom-50),ref t);
                    double start=m.X;
                    for(int i=0;m.Mode=="climbing"&&i<250;i++)m.Tick(t+=.05,.05,"",false);
                    if(m.Airborne){
                        jumps++;
                        double y=m.Y;
                        m.Tick(t+=.05,.05,"",false);
                        ok(y>m.TopLimit&&m.Y<y&&(left?m.X>start:m.X<start),"spring away from either wall");
                        for(int i=0;m.Airborne&&i<100;i++)m.Tick(t+=.05,.05,"",false);
                        ok(m.Recovering&&m.LandedAt==t,"wall jump lands with dust");
                    }else ok(m.Mode=="ceiling","other climbs turn the corner");

                    var walker=new Motion(184,screen,left?0:1,0,seed);
                    walker.Mode="walking";walker.Left=left;
                    for(int i=1;i<=250;i++){
                        walker.Tick(i*.05,.05,"",true);
                        if(walker.Mode=="climbing")continue;
                        if(walker.Airborne)roamJump++;
                        if(walker.Mode=="ceiling")roamTurn++;
                        break;
                    }
                }
                ok(roamJump>0&&roamTurn>0,"autonomous climbs can also jump off or turn");
                ok(jumps>count*.15&&jumps<count*.45,"mixture of wall jumps and full climbs");
                wallJumps+=jumps;
            }

            var pet=new Motion(184,screen,0,0,25);
            double now=0;
            bool lastFull=false;
            for(int i=0;i<60;i++){
                Place(pet,new Point(screen.Left,screen.Top),ref now);
                pet.Tick(now,0,"",false);
                ok(pet.Mode=="ceiling","zero time does not release the grip");
                bool full=Cross(pet,ref now,.05)>.999;
                ok(!full||!lastFull,"no consecutive full-length crossings");
                lastFull=full;
            }
            Place(pet,new Point(screen.Right-1,screen.Top),ref now);
            pet.StartTrip(now);
            ok(pet.Airborne,"manual drop overrides the plan");
            Place(pet,new Point(screen.Left,screen.Top),ref now);
            pet.Tick(now+=.03,.03,"done",true);
            ok(pet.Airborne,"completion overrides the plan");
            pet.Zone=new Rectangle(-480,50,300,440);
            Place(pet,new Point(pet.Zone.Left,pet.Zone.Top),ref now);
            ok(Cross(pet,ref now,.05)>.999,"short screen keeps a complete swing");
            int compactJumps=0;
            for(int seed=1;seed<=40;seed++){
                var large=new Motion(320,new Rectangle(0,0,1280,720),0,0,seed);
                double t=0;
                Place(large,new Point(0,680),ref t);
                for(int i=0;large.Mode=="climbing"&&i<80;i++)large.Tick(t+=.05,.05,"",true);
                if(large.Airborne)compactJumps++;
            }
            ok(compactJumps>0&&compactJumps<40,"large pets on laptop displays can still jump off");
            Console.WriteLine("Early ceiling releases: {0}/{1}; mid-wall jumps: {2}/{3}",totalEarly,4*count,wallJumps,2*count);
        }
    }
}
