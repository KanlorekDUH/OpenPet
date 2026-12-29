using System;
using System.Drawing;

namespace OpenPet
{
    // All coordinates are screen pixels. X,Y denote a notional ground point,
    // except while carried, when they denote the exact grip point at the cursor.
    internal sealed class Motion
    {
        internal readonly int Side;
        internal Rectangle Zone;
        internal double X,Y,Angle;
        internal bool Left,Dragging;
        internal string Mode="idle";
        internal bool Attached {get{return Mode=="ceiling"||Mode=="climbing";}}
        internal bool Airborne {get{return Mode=="falling"||Mode=="jumping";}}
        internal bool Recovering {get{return Mode=="land_flop";}}
        internal double Min{get{return Zone.Left+Side*.31;}}
        internal double Max{get{return Zone.Right-Side*.31;}}
        internal double TopLimit{get{return Math.Min(Zone.Bottom,Zone.Top+Side*.94);}}
        internal double Home{get{return Clamp((X-Min)/Math.Max(1,Max-Min),0,1);}}
        internal double LandedAt=double.NegativeInfinity, LandedX;
        internal float Impact;
        double launchAt;
        readonly Random random;
        double until,vx,vy,spin,lastPull,startDrag,lastUpdate,roofTime;
        double olderAt,recentAt;
        Point hand,older,recent;
        bool explicitTrip;
        // Planned in pixels once per edge, not rolled on every display tick.
        // Infinity leaves the actual corner as the exit, even after a resize.
        double edgeRemaining;
        bool lastFullCrossing;
        const double GripCycle=3.0/SpriteSet.Rate;
        double ClimbSpeed{get{return Math.Max(Side*.67,Zone.Height/9.5);}}
        double TraverseSpeed{get{return Math.Max(Side*.417,Zone.Width/22.0);}}
        internal Motion(int side,Rectangle zone,double start,double now,int seed){
            Side=side;Zone=zone;random=new Random(seed);
            X=Min+(Max-Min)*start;Y=zone.Bottom;Left=start>.5;
            Begin("idle",now,3+random.NextDouble()*4);
        }
        internal static double Clamp(double x,double min,double max){return Math.Max(min,Math.Min(max,x));}
        void Begin(string state,double now,double span){
            Mode=state;until=now+span;
            if(Airborne)launchAt=now;
        }
        internal void Grab(Point p,double now){
            hand=p;X=p.X;Y=p.Y;Dragging=true;explicitTrip=false;
            LandedAt=double.NegativeInfinity;
            spin=Left?46:-46;Angle=0;vx=vy=0;
            older=recent=p;
            olderAt=recentAt=lastPull=startDrag=lastUpdate=now;
            Mode="dragged";
        }
        internal void Pull(Point p,double now){
            if(!Dragging)return;
            double dt=now-lastUpdate;
            if(dt<0)return;
            // Keep two samples one display frame apart. A stream of 1 ms moves
            // (including the final mouse-up) contributes its whole displacement.
            if(lastUpdate-recentAt>=.016){
                older=recent;olderAt=recentAt;
                recent=hand;recentAt=lastUpdate;
            }
            double dx=(double)p.X-hand.X,dy=(double)p.Y-hand.Y;
            if(dx!=0||dy!=0){
                bool useRecent=now-recentAt>=.016||recentAt-olderAt>.05;
                Point from=useRecent?recent:older;
                // Guard coalesced timestamps, not the speed. Units are physical
                // screen pixels per second and do not depend on the pet's size.
                double elapsed=Math.Max(.004,now-(useRecent?recentAt:olderAt));
                vx=((double)p.X-from.X)/elapsed;
                vy=((double)p.Y-from.Y)/elapsed;
                if(Math.Abs(dx)>1)Left=dx<0;
                // Give a horizontal impulse about the collar; legs trail the cursor.
                spin+=Clamp(dx/Side*320,-142,142);
                spin=Clamp(spin,-255,255);
                lastPull=now;
            }
            hand=p;X=p.X;Y=p.Y;
            // Small substeps prevent low-refresh monitors from destabilising the spring.
            for(double d=Math.Min(.12,dt);d>.000001;d-=.008){
                double step=Math.Min(.008,d);
                spin+=(-56*Angle-5.8*spin+59*Math.Sin(3.9*(now-startDrag)))*step;
                Angle+=spin*step;
                if(Math.Abs(Angle)>24){Angle=Math.Sign(Angle)*24;spin*=-.18;}
            }
            lastUpdate=now;
        }
        internal void Release(Point point,double now,bool move,bool intentional){
            if(!Dragging)return;
            Pull(point,now);
            Dragging=false;
            // A paused cursor deliberately sets her down; only automatic
            // movement is controlled by the roaming preference.
            double carry=intentional?Clamp((.08-(now-lastPull))/.06,0,1):0;
            vx*=carry;vy*=carry;
            double a=Angle*Math.PI/180;
            double extension=(305-SpriteSet.PinY)*Side/320;
            X=Clamp(point.X-Math.Sin(a)*extension,Min,Max);
            Y=Clamp(point.Y+Math.Cos(a)*extension,TopLimit,Zone.Bottom);
            Angle=0;spin=0;
            double snap=Clamp(Side*.17,24,64);
            // Slow placement catches an edge; fast releases remain throws.
            if(intentional && Zone.Height>Side*1.04 && vx*vx+vy*vy<1800.0*1800){
                if(point.Y<=Zone.Top+snap){
                    X=Clamp(point.X,Min,Max);
                    bool goLeft=Math.Abs(vx)>Side*.45?vx<0:X>Zone.Left+Zone.Width*.5;
                    if(X<Min+Side*.45)goLeft=false;
                    if(X>Max-Side*.45)goLeft=true;
                    Ceiling(goLeft,now,true);
                    return;
                }
                if(point.X<=Zone.Left+snap||point.X>=Zone.Right-snap){
                    Wall(point.X<=Zone.Left+snap,now,true);return;
                }
            }
            explicitTrip=false;Begin("falling",now,5);
        }
        // Bias loose grips toward the middle, but keep both short and long trips.
        double ReleaseFraction(){return .18+.32*(random.NextDouble()+random.NextDouble());}
        void Wall(bool atLeft,double now,bool manual,bool reachRoof=false){
            vx=vy=0;Left=atLeft;X=atLeft?Min:Max;
            edgeRemaining=double.PositiveInfinity;
            double climb=Y-TopLimit;
            // Leave time for at least three climbing poses, even with a large pet.
            if(!reachRoof&&climb>1.5*ClimbSpeed&&random.NextDouble()<.30)
                edgeRemaining=Clamp(climb*ReleaseFraction(),.75*ClimbSpeed,climb-.5*ClimbSpeed);
            explicitTrip=manual;Begin("climbing",now,0);
        }
        void Ceiling(bool toLeft,double now,bool manual){
            vx=vy=roofTime=0;Left=toLeft;Y=TopLimit;
            edgeRemaining=double.PositiveInfinity;
            double stride=TraverseSpeed*GripCycle;
            double cycles=(toLeft?X-Min:Max-X)/stride;
            if(cycles>=3.5){
                // Never force two long corner-to-corner trips in a row.
                lastFullCrossing=!lastFullCrossing&&random.NextDouble()<.20;
                if(!lastFullCrossing){
                    // The slow point of the hand transfer is half a cycle in.
                    // Allow at least 2.5 swings and leave one to the far edge.
                    double swings=Clamp(Math.Floor(cycles*ReleaseFraction()),2,Math.Floor(cycles-1.5));
                    edgeRemaining=(swings+.5)*stride;
                }
            }
            explicitTrip=manual;Begin("ceiling",now,0);
        }
        internal void StartTrip(double now){
            if(Dragging)return;
            bool nearLeft=X<Zone.Left+Zone.Width*.5;
            if(Attached||Airborne){Fall(now);return;}
            // "Climb and hang" must show both phases, even on a short screen.
            Wall(nearLeft,now,true,true);
        }
        internal void EndPickupPreview(double now,int lift){
            // Return from the panel's preview through the same fall as a real release.
            if(Dragging||Mode!="idle"||lift<=0)return;
            Y=Clamp(Zone.Bottom-lift,TopLimit,Zone.Bottom);
            vx=vy=0;
            explicitTrip=false;Begin("falling",now,5);
        }
        void Fall(double now,bool pushOff=false){
            if(Mode=="climbing")Left=!Left;
            vx=(Left?-1:1)*Side*(pushOff ? .85 : .37);
            vy=pushOff ? -Side*.8 : 0;
            explicitTrip=false;Begin("falling",now,4);
        }
        void Choose(double now){
            int choice=random.Next(100);
            if(Mode=="sleeping"||Mode=="sitting"){Begin("idle",now,2);return;}
            if(choice<48) {
                if(X<Min+Side*.25)Left=false;
                else if(X>Max-Side*.25)Left=true;
                else if(random.Next(2)==0)Left=!Left;
                Begin("walking",now,2.4+random.NextDouble()*5);
            } else if(choice<66)Begin("sitting",now,3+random.NextDouble()*5);
            else if(choice<78)Begin("sleeping",now,9+random.NextDouble()*14);
            else if(choice<87){vy=-Side*2.7;vx=(Left?-1:1)*Side*.37;Begin("jumping",now,2);}
            else Begin("idle",now,3.8+random.NextDouble()*4);
        }
        // Consume time up to each wall, not just the first one. A fast flick
        // can cross the entire work area several times within a single frame.
        void Across(double time){
            double lo=Min,hi=Max;
            if(hi<=lo){X=(lo+hi)*.5;vx=0;return;}
            X=Clamp(X,lo,hi);
            while(time>0&&vx!=0){
                double wall=vx>0?hi:lo;
                double hit=(wall-X)/vx;
                if(hit>time){X+=vx*time;break;}
                X=wall;time-=hit;
                vx*=-.53;Left=vx<0;
            }
        }
        void Fly(double now,double dt){
            // Mouse-up may occur between timer ticks. Never apply the part of
            // the interval spent in the user's hand to a newly launched throw.
            dt=Clamp(dt,0,Math.Max(0,now-launchAt));
            double gravity=Side*6.6;
            Y=Clamp(Y,TopLimit,Zone.Bottom);
            double before=0;
            if(vy<0){
                double d=Y-TopLimit;
                double square=vy*vy-2*gravity*d;
                if(square>=0){
                    double speed=Math.Sqrt(square);
                    double hit=2*d/(speed-vy);
                    if(hit<=dt){
                        Y=TopLimit;vy=.38*speed;
                        before=hit;dt-=hit;
                    }
                }
            }
            // Solve for first floor contact. Discard post-contact travel so a
            // diagonal throw cannot slide along the taskbar before the puff.
            double remaining=Zone.Bottom-Y;
            double speedAtFloor=Math.Sqrt(vy*vy+2*gravity*remaining);
            double hitFloor=vy>0?2*remaining/(vy+speedAtFloor):(speedAtFloor-vy)/gravity;
            Across(before+Math.Min(dt,hitFloor));
            if(hitFloor>dt){
                Y+=(vy+.5*gravity*dt)*dt;vy+=gravity*dt;
                return;
            }
            Y=Zone.Bottom;vx=vy=0;
            double impact=speedAtFloor/Side;
            if(Mode=="falling"&&impact>.9){
                // The first seated drawing and its dust share a single clock.
                LandedAt=now;LandedX=X;
                Impact=(float)Clamp(impact/4.5,.2,1);
                Begin("land_flop",now,SpriteSet.LandingDuration);
            }else{
                // Placing her gently or completing a voluntary hop is not a fall.
                Begin("land_good",now,.45);
            }
        }
        internal void Tick(double now,double dt,string reaction,bool move){
            if(Dragging)return;
            bool reacting=!String.IsNullOrEmpty(reaction);
            dt=Clamp(dt,0,.1);
            bool urgent=reaction=="error"||reaction=="attention"||reaction=="attention_urgent"||reaction=="done";
            if(Attached && (urgent || ((reacting || !move)&&!explicitTrip) || Zone.Height<Side))Fall(now);
            if(Airborne) {
                Fly(now,dt);
            } else if(Recovering){
                Y=Zone.Bottom;
                if(now>=until)Begin("idle",now,2);
            } else if(Mode=="climbing"){
                X=Left?Min:Max;
                double rise=Math.Min(edgeRemaining,ClimbSpeed*dt);
                Y-=rise;edgeRemaining-=rise;
                if(Y<=TopLimit)Ceiling(!Left,now,explicitTrip);
                else if(edgeRemaining<=0)Fall(now,true);
            } else if(Mode=="ceiling"){
                Y=TopLimit;
                // Pause on each supporting hand; move mostly while transferring weight.
                double omega=2*Math.PI/GripCycle;
                double distance=dt+.88*(Math.Sin(omega*(roofTime+dt))-Math.Sin(omega*roofTime))/omega;
                roofTime+=dt;
                double step=Math.Min(edgeRemaining,TraverseSpeed*distance);
                X+=(Left?-step:step);edgeRemaining-=step;
                if(edgeRemaining<=0||(Left?X<=Min:X>=Max))Fall(now);
            } else {
                Y=Zone.Bottom;
                if(reaction=="walking"){
                    if(X<Min+3)Left=false;else if(X>Max-3)Left=true;
                    X+=(Left?-1:1)*Side*.56*dt;
                } else if(reacting||!move){
                    if(Mode!="idle"||now>=until)Begin("idle",now,3.5);
                } else if(Mode=="walking"){
                    X+=(Left?-1:1)*Side*.54*dt;
                    if(X<=Min||X>=Max) {
                        if(Zone.Height>Side*1.1 && random.Next(4)!=0)Wall(Left,now,false);
                        else {Left=!Left;Begin("idle",now,1.5);}
                    } else if(now>=until) Begin("idle",now,2+random.NextDouble()*4);
                } else if(now>=until)Choose(now);
            }
            X=Clamp(X,Min,Max);Y=Clamp(Y,TopLimit,Zone.Bottom);
        }
    }
}
