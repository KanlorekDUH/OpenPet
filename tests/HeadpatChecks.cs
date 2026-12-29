using System;
using System.Drawing;
using System.IO;
using System.Web.Script.Serialization;

namespace OpenPet
{
    internal static class HeadpatChecks
    {
        static Point Pixel(DesktopPet p,float x,float y){
            return new Point((int)Math.Round(p.PixelSide*x/320),
                p.HeaderHeight+(int)Math.Round(p.PixelSide*y/320));
        }
        static bool Click(DesktopPet p,Point local,double now,bool captured=true){
            Point anchor=Point.Add(p.Origin,new Size(local));
            p.BeginPress(local,anchor,now-.06);
            return p.EndPress(anchor,now,captured);
        }
        static void Configure(DesktopPet p){
            p.Body.Zone=new Rectangle(-1600,-220,1200,920);
            p.Body.X=-995;p.Body.Y=p.Body.Zone.Bottom;
        }
        internal static void Check(Action<bool,string> ok,string dir){
            var js=new JavaScriptSerializer();
            var opt=js.Deserialize<Options>("{\"Size\":184}");
            ok(opt.Headpats,"old settings use the Headpats default");
            opt.Headpats=false;
            ok(!js.Deserialize<Options>(js.Serialize(opt)).Headpats,"Headpats opt-out persists");
            opt.Headpats=true;
            PetArt.Load(opt);
            for(int id=0;id<PetArt.Ids.Length;id++){
                PetArt.Select(opt,0,id);
                foreach(int size in new[]{112,144,184,224,268,320}){
                    opt.Size=size;
                    using(var host=new Host(opt))
                    using(var p=new DesktopPet(host,0,0))
                    using(var other=new DesktopPet(host,1,1)){
                        Configure(p);Configure(other);
                        p.DrawAt(0,"idle");
                        var head=Pixel(p,160,56);
                        var torso=Pixel(p,160,122);
                        ok(p.HeadAt(head)&&!p.HeadAt(torso),"head versus torso");
                        ok(!p.HeadAt(new Point(-1,-1))&&!p.HeadAt(Pixel(p,85,55)),"no hit in margin");
                        ok(Click(p,torso,.1)&&!p.Pats.Active(.1),"body click follows ordinary focus path");
                        ok(!Click(p,head,.2,false)&&!p.Pats.Active(.2),"lost capture is not a pat");
                        opt.Headpats=false;p.Apply();
                        ok(Click(p,head,.3)&&!p.Pats.Active(.3),"off preserves ordinary click");
                        opt.Headpats=true;opt.Through=true;p.Apply();
                        ok(!p.HeadAt(head),"click-through prevents pats");
                        opt.Through=false;p.Apply();
                        ok(!Click(p,head,1)&&p.Pats.Active(1),"head short click starts local pat");
                        ok(!other.Pats.Active(1)&&host.Events.Last==null&&host.DemoUntil==0,"no team demo or synthetic agent event");
                        var origin=p.Origin;
                        for(int f=0;f<8;f++){
                            double now=1+f*.25;
                            p.DrawAt(now,"idle");
                            ok(p.Pats.CelAt(now)==f&&p.Pats.CelAt(now+.249)==f,"eight cels at 4 fps");
                            ok(PetArt.Character(0).Select("headpat",f*.25,false)==SpriteSet.PatBase+f,"registered frame");
                            ok(p.HeadAt(head),"pat can be repeated on the moving head");
                            ok(Math.Abs(p.Origin.Y-origin.Y)<size*.04&&p.Origin.X==origin.X,"feet stay anchored");
                            using(var b=p.Snapshot()){
                                ok(b.GetPixel(head.X,head.Y).A>100,"visible face");
                            }
                        }
                        p.DrawAt(3,"idle");
                        ok(!p.Pats.Active(3)&&p.CurrentArt=="idle","return to idle");
                        Click(p,head,4);
                        p.DrawAt(5,"idle");
                        Click(p,head,5);
                        ok(p.Pats.CelAt(5)==4&&p.Pats.Active(6.7)&&!p.Pats.Active(7),"repeat extends without restarting");
                        p.DrawAt(5.1,"attention");
                        ok(p.CurrentArt=="attention"&&p.Pats.Active(5.1),"approval stays visible");
                        opt.Headpats=false;p.Apply();
                        ok(!p.Pats.Active(5.2),"toggle immediately cancels");
                        opt.Headpats=true;p.Apply();
                        foreach(string state in new[]{"working","sleeping","sitting"}){
                            p.DrawAt(8,state);
                            var seated=Pixel(p,162,136);
                            ok(p.HeadAt(seated)&&!p.HeadAt(head),"lower head in "+state);
                            ok(!Click(p,seated,8.1),"seated tap consumed");
                            p.DrawAt(8.5,state);
                            ok(p.CurrentArt==state&&p.HeadAt(seated),"pat keeps "+state);
                            p.Pats.Cancel();
                        }
                        foreach(bool left in new[]{true,false}){
                            p.Body.Left=left;
                            foreach(string mode in new[]{"walking","climbing","ceiling","done","thinking","attention","falling","land_flop","dragged","error","grateful"}){
                                for(int j=0;j<12;j++){
                                    p.DrawAt(10+j*.25,mode);
                                    var target=p.Pats.Head;
                                    ok(p.HeadAt(Pixel(p,target.X,target.Y)),PetArt.Names[0]+" at "+size+" px, left="+left+": "+mode+" "+j);
                                }
                            }
                        }
                        p.DrawAt(20,"idle");
                        var point=Point.Add(p.Origin,new Size(head));
                        Click(p,head,20.1);
                        p.BeginPress(head,point,20.2);
                        Point pulled=new Point(point.X+24,point.Y-12);
                        p.Track(pulled,20.24);
                        ok(p.Body.Dragging&&!p.Pats.Active(20.24),"drag interrupts a pat");
                        ok(!p.EndPress(pulled,20.26,true)&&!p.Pats.Active(20.26),"drag release does not pat");
                        other.DrawAt(21,"idle");
                        other.BeginPress(head,point,21);
                        ok(!other.EndPress(point,21.32,true)&&other.Body.Dragging&&!other.Pats.Active(21.32),"holding still picks up");
                    }
                }
            }
            PetArt.Replace(0,Path.Combine(dir,"a.png"));
            using(var h=new Host(opt))
            using(var p=new DesktopPet(h,0,0)){
                Configure(p);p.DrawAt(22,"idle");
                ok(!p.HeadAt(Pixel(p,160,56)),"no remapping of custom images");
                p.Pats.Touch(0,22);ok(!p.Pats.Active(22),"custom image stays unchanged");
            }
            PetArt.Free();
            Console.WriteLine("Headpats: both characters, gestures, six sizes, settings and isolation: OK");
        }
    }
}
