using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Diagnostics;
using System.Windows.Forms;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Security.Principal;
using System.Web.Script.Serialization;

namespace OpenPet {
    internal static class Checks {
        static int tests;
        static void Assert(bool ok,string w){if(!ok)throw new Exception("FAIL: "+w);tests++;}
        static string executable;
        static AutoResetEvent got=new AutoResetEvent(false);
        static Signal latest;
        static string err="";
        static void CLI(string args,string body,string expected,string output,string program=null){
            latest=null;got.Reset();
            var psi=new ProcessStartInfo(program??executable,args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};
            using(var child=Process.Start(psi)){
                byte[] b=Encoding.UTF8.GetBytes(body);
                child.StandardInput.BaseStream.Write(b,0,b.Length);child.StandardInput.Close();
                Assert(child.WaitForExit(3600),"observer timeout");
                string read=child.StandardOutput.ReadToEnd().Trim(),errors=child.StandardError.ReadToEnd();
                Assert(child.ExitCode==0 && errors==""&&read==output,args+" stdout/stderr "+read+" | "+errors);
                Assert(got.WaitOne(1100)&&latest!=null&&latest.State==expected,args+" -> "+expected+" "+err);
                Assert(!latest.Encode().Contains("SECRET"),"redaction");
            }
        }
        static void Pipes(){
            Bus.Listen(s=>{latest=s;got.Set();},e=>{err=e;got.Set();});
            Thread.Sleep(120);
            foreach(string a in new[]{"codex","claude"}){
                foreach(string p in new[]{"UserPromptSubmit thinking","PreToolUse working","PostToolUse tool_end","PermissionRequest attention","Interrupt idle","Stop done","SessionEnd idle"}){
                    var pair=p.Split(' ');
                    string expected=a=="codex"&&pair[0]=="PermissionRequest"?"review":pair[1];
                    CLI("--hook "+a,"{\"hook_event_name\":\""+pair[0]+"\",\"tool_name\":\"Bash\",\"prompt\":\"SECRET\",\"session_id\":\"SECRET\"}",expected,"");
                }
            }
            CLI("--hook claude","{\"hook_event_name\":\"PostToolUseFailure\"}","error","");
            CLI("--hook claude","{\"hook_event_name\":\"ElicitationResult\"}","grateful","");
            const string stop="{\"hook_event_name\":\"Stop\",\"session_id\":\"SECRET\","+
                "\"session_crons\":[{\"id\":\"cron-SECRET\",\"recurring\":true,\"prompt\":\"SECRET\"}],\"background_tasks\":";
            CLI("--hook claude",stop+"[{\"id\":\"task-SECRET\",\"type\":\"shell\",\"status\":\"running\","+
                "\"command\":\"render SECRET\",\"description\":\"SECRET\"}]}","background","");
            Assert(!latest.BackgroundCleared,"Claude still has a running shell task");
            CLI("--hook claude",stop+"[]}","done","");
            Assert(latest.BackgroundCleared,"Claude confirms an empty task list despite a scheduled wakeup");
            CLI("--hook antigravity PostToolUse","{\"conversationId\":\"SECRET\",\"toolCall\":{\"name\":\"run_command\"},\"error\":\"SECRET\"}","error","{}");
            CLI("--hook antigravity Stop","{\"conversationId\":\"SECRET\",\"terminationReason\":\"ERROR\",\"fullyIdle\":true}","error","{\"decision\":\"stop\"}");
            foreach(string s in new[]{"working","thinking","attention","grateful","done","error","idle","tool_end","command_end"})
                CLI("--event deepseek "+s+" SECRET pwsh","",s,"");
            Assert(latest.Activity=="4","pwsh");
            Console.WriteLine("CLI + pipe: OK");
        }
        static void Timing(){
            var f=new Feed();var a=Signal.Direct("codex","attention","a","");var b=Signal.Direct("claude","done","b","");
            f.Accept(a,1,true);
            f.Accept(Signal.Direct("claude","thinking","b",""),1.1,true);
            f.Accept(b,2,true);f.Advance(3);
            Assert(f.Pick(3,-1).Value==a,"priority");
            Assert(f.Pick(3,1).Value==b,"isolation");
            f.Accept(Signal.Direct("codex","working","a","apply_patch"),7,true);
            Assert(f.Pick(7.5,-1).Shown(7.5)=="grateful","thanks");
            Assert(f.Pick(9,-1).Shown(9)=="working","back to work");
            Assert(f.Pick(1808,-1)==null,"timeout");
            Assert(Signal.Decode("codex|../|error|14")==null,"reject");
            Console.WriteLine("Sessions: OK");
        }
        static void Layers(){
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            using(var host=new Host(new Options())) {
                PetArt.Load(host.Opt);
                ClaudeLaptop(host);
                for(int n=0;n<4;n++){
                    host.Opt.Size=new[]{112,184,268,320}[n];host.Opt.Through=n==0;
                    using(var pet=new DesktopPet(host,n,n)){
                        string[] states={"","thinking","working","attention","done","error","sleeping","grateful","walking","jumping","falling","climbing","sitting","dragged","surprised"};
                        for(int i=0;i<80;i++){
                            pet.Frame(i*.4,.04,states[i%states.Length],null);
                            Assert(pet.LayerError==0,"layer "+n+" Win32 "+pet.LayerError);
                        }
                    }
                }
            }
            Console.WriteLine("Layered HWNDs: OK");
        }
        static void ClaudeLaptop(Host host){
            // Both CLI invocations finish before the first desktop tick.
            string payload="{\"hook_event_name\":\"EVENT\",\"tool_name\":\"Bash\",\"session_id\":\"SECRET\","+
                "\"tool_use_id\":\"toolu_SECRET\",\"tool_input\":{\"command\":\"SECRET\"}}";
            CLI("--hook claude",payload.Replace("EVENT","PreToolUse"),"working","");
            Assert(latest.Call!=null&&latest.Call.Length==16&&host.Events.Accept(latest,0),"Claude call ID token");
            CLI("--hook claude",payload.Replace("EVENT","PostToolUse"),"tool_end","");
            Assert(host.Events.Accept(latest,.04),"Claude result paired");
            Assert(Signal.Decode("claude|1234567890abcdef|working|4|toolu_SECRET")==null,"reject raw tool IDs");
            using(var pet=new DesktopPet(host,1,1)){
                var ids=new HashSet<int>();
                foreach(double t in new[]{.1,.35,.60}){
                    var a=host.Events.Pick(t,pet.Assigned);
                    Assert(a!=null&&a.Shown(t)=="working","Claude hook to desktop before first tick");
                    pet.DrawAt(t,a.Shown(t));
                    ids.Add(PetArt.Character(1).Select(pet.CurrentArt,t-.1,false));
                }
                Assert(ids.SetEquals(new[]{16,17,18}),"Claude renders three typing poses after a 40 ms call");
            }
        }
        static int AlphaEdge(Bitmap b,string edge,int fromRow,int toRow){
            var bd=b.LockBits(new Rectangle(0,0,b.Width,b.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
            int[] p=new int[b.Width*b.Height];
            try{System.Runtime.InteropServices.Marshal.Copy(bd.Scan0,p,0,p.Length);}finally{b.UnlockBits(bd);}
            bool reverse=edge=="right"||edge=="bottom";
            int result=reverse?-1:1000000;
            for(int y=fromRow;y<Math.Min(toRow,b.Height);y++)for(int x=0;x<b.Width;x++){
                if(((uint)p[y*b.Width+x]>>24)<128)continue;
                int n=edge=="left"||edge=="right"?x:y;
                result=reverse?Math.Max(result,n):Math.Min(result,n);
            }
            return result;
        }
        static void Movement(){
            var bounds=new Rectangle(-1820,-287,1703,973);
            using(var h=new Host(new Options{Move=false})){
                foreach(int n in new[]{112,144,184,224,268,320}){
                    h.Opt.Size=n;
                    using(var pet=new DesktopPet(h,0,-1)){
                        var m=pet.Body;m.Zone=bounds;
                        double t=0;
                        foreach(string state in new[]{"","working","thinking","walking","sleeping","attention","grateful","error"}){
                            for(int k=0;k<8;k++){
                                t+=.101;m.Tick(t,.1,state,false);pet.DrawAt(t,state);
                                using(var b=pet.Snapshot())Assert(pet.Origin.Y+AlphaEdge(b,"bottom",0,b.Height)==bounds.Bottom-1,"feet "+n+" "+state);
                            }
                        }
                        foreach(bool left in new[]{true,false}){
                            // Start close enough to test the turn without a mid-wall jump.
                            var p=new Point(left?bounds.Left:bounds.Right-1,bounds.Top+n/4+85);
                            m.Grab(p,t);m.Release(p,t+.3,true,true); t+=.3;
                            Assert(m.Mode=="climbing"&&m.Left==left,"side grab");
                            for(int k=0;k<8;k++){
                                pet.DrawAt(t+k*.251,"");
                                using(var b=pet.Snapshot()){
                                    int contact=pet.Origin.X+AlphaEdge(b,left?"left":"right",pet.HeaderHeight,pet.HeaderHeight+(int)(pet.PixelSide*.39));
                                    Assert(contact==(left?bounds.Left:bounds.Right-1),"wall "+left+"/"+n+" got "+contact);
                                }
                            }
                            for(int k=0;k<240&&m.Mode=="climbing";k++)m.Tick(t+=.05,.05,"",true);
                            Assert(m.Mode=="ceiling"&&m.Left!=left,"turn corner");
                            double x=m.X;
                            for(int k=0;k<9;k++){
                                m.Tick(t+=.251,.1,"",true);pet.DrawAt(t,"");
                                using(var b=pet.Snapshot())Assert(pet.Origin.Y+AlphaEdge(b,"top",0,b.Height)==bounds.Top,"roof "+n);
                            }
                            Assert(left?m.X>x:m.X<x,"moving across top");
                            for(int k=0;k<680&&m.Attached;k++)m.Tick(t+=.05,.05,"",true);
                            Assert(m.Airborne,"release from ceiling");
                            for(int k=0;k<100&&m.Airborne;k++)m.Tick(t+=.05,.05,"",true);
                            Assert(m.Y==bounds.Bottom,"land");
                        }
                        Point grip=new Point(-985,24);
                        m.Grab(grip,t);grip.X+=57;m.Pull(grip,t+=.04);
                        pet.DrawAt(t,"");
                        using(var b=pet.Snapshot()){
                            int pinX=pet.Origin.X+(int)Math.Round(b.Width*.5);
                            int pinY=pet.Origin.Y+pet.HeaderHeight+(int)Math.Round(SpriteSet.PinY*pet.PixelSide/320.0);
                            Assert(Math.Abs(pinX-grip.X)<=1&&Math.Abs(pinY-grip.Y)<=1,"collar attached");
                        }
                        Assert(m.Angle>0&&m.Angle<=24,"drag inertia");
                        for(int k=0;k<200;k++)m.Pull(grip,t+=.02);
                        Assert(Math.Abs(m.Angle)<2,"swing damping");
                        grip.Y=bounds.Top;m.Release(grip,t+.2,true,true);t+=.2;
                        Assert(m.Mode=="ceiling","direct top grab");
                        m.Tick(t+=.03,.03,"attention",true);Assert(!m.Attached,"approval interrupts trip");
                        m.Grab(grip,t);m.Release(grip,t+.03,true,false);t+=.03;
                        Assert(m.Airborne&&!m.Dragging,"lost capture");
                    }
                }
            }
            var frames=new HashSet<int>();
            for(int i=0;i<28;i++){
                int id=PetArt.Character(0).Select("working",i*.25,true);
                Assert(id==PetArt.Character(0).Select("working",i*.25+.24999,true),"subframe change");
                frames.Add(id);
            }
            Assert(frames.Count==5&&SpriteSet.Rate==4,"typing at four fps");
            Console.WriteLine("Desktop contacts, carry, climb, ceiling, 4 fps: OK");
        }
        static void SilentCarry(){
            var frames=new HashSet<int>();
            foreach(string state in new[]{"dragged","drag_left","drag_right"}){
                for(int k=0;k<65;k++){
                    int cel=PetArt.Character(0).Select(state,k*.25,false);
                    bool folding=(k==1&&cel==53)||(k==2&&cel==54);
                    Assert(folding||(cel>=28&&cel<=31&&(k<2||cel>=29)),"carry cels and no arm reset");
                    frames.Add(cel);
                }
            }
            Assert(frames.Count==6,"distinct pickup frames");
            using(var h=new Host(new Options{Size=268}))
            using(var pet=new DesktopPet(h,0,0)){
                var m=pet.Body;
                int n=m.Side;
                m.Zone=new Rectangle(0,0,n*5,n*4);m.X=2*n;m.Y=4*n;
                var grip=new Point(2*n,n);
                for(int pass=0;pass<2;pass++){
                    if(pass==1)m.Grab(grip,3);
                    for(int i=0;i<28;i++){
                        double t=pass*3+i*.1;
                        if(pass==1)m.Pull(grip,t);
                        pet.DrawAt(t,pass==0?"dragged":"working");
                        using(var b=pet.Snapshot()){
                            int edge=AlphaEdge(b,"top",0,b.Height);
                            Assert(edge>=pet.HeaderHeight&&edge<pet.HeaderHeight+n/4,"no speech in preview or real pickup");
                        }
                    }
                }
                m.EndPickupPreview(6,n/2);
                Assert(m.Dragging,"preview cannot interrupt real pickup");
            }
            using(var h=new Host(new Options{Size=184}))
            using(var pet=new DesktopPet(h,0,-1)){
                pet.Frame(1,.02,"dragged",null);
                pet.Frame(2,.02,"",null);
                if(pet.Body.Zone.Height>pet.PixelSide*1.7+pet.HeaderHeight){
                    Assert(pet.Body.Airborne,"preview ends with a fall");
                    for(int i=1;i<=80;i++)pet.Frame(2+i*.02,.02,"",null);
                    Assert(pet.Body.LandedAt>2,"preview lands with dust");
                }
                pet.DrawAt(3.7,"working");
                using(var b=pet.Snapshot())Assert(AlphaEdge(b,"top",0,b.Height)>pet.HeaderHeight+pet.PixelSide*.28,"no bubble above the laptop");
            }
            Console.WriteLine("Silent carry and preview: OK");
        }
        static void LandingDust(){
            using(var h=new Host(new Options{Size=320}))
            using(var pet=new DesktopPet(h,0,-1))
            using(var plain=new DesktopPet(h,0,-1)){
                var m=pet.Body;
                int n=m.Side;
                m.Zone=new Rectangle(0,0,n*4,n*3);
                double t=0;
                m.Tick(t+=.02,.02,"working",true);
                Assert(double.IsNegativeInfinity(m.LandedAt),"no dust while working");
                var p=new Point(2*n,3*n-1);
                m.Grab(p,t);m.Release(p,t+=.3,true,true);m.Tick(t+=.02,.02,"",true);
                Assert(!m.Airborne&&double.IsNegativeInfinity(m.LandedAt),"resting placement");
                p.Y=3*n-(int)(n*.9);
                m.Grab(p,t);m.Release(p,t+=.3,false,true);
                for(int i=0;i<100&&m.Airborne;i++)m.Tick(t+=.02,.02,"working",false);
                Assert(m.Recovering&&m.LandedAt==t&&m.Impact>0&&m.Impact<.55,"soft landing during reaction");
                pet.DrawAt(t,"working");
                Assert(pet.CurrentArt=="land_flop","agent must not hide a seated impact");
                p.Y=n/2;
                m.Grab(p,t);m.Release(p,t+=.3,true,true);
                Assert(double.IsNegativeInfinity(m.LandedAt),"new pickup cancels recovery");
                for(int i=0;i<100&&m.Airborne;i++){
                    m.Tick(t+=.02,.02,"",true);
                    Assert(m.Mode!="jumping","no late rebound");
                    if(m.Airborne)Assert(double.IsNegativeInfinity(m.LandedAt)&&m.Y<m.Zone.Bottom,"no early dust");
                }
                Assert(m.Recovering&&m.LandedAt==t&&m.Impact==1,"burst on first ground contact");
                plain.Body.Zone=m.Zone;plain.Body.X=m.X;plain.Body.Y=m.Y;
                var ids=new HashSet<int>();
                for(int k=0;k<8;k++){
                    double age=k*.1;
                    m.Tick(t+age,k==0?0:.1,"working",false);
                    pet.DrawAt(t+age,"working");
                    plain.DrawAt(t+age,"land_flop");
                    Assert(m.Recovering&&pet.CurrentArt=="land_flop"&&m.LandedAt==t,"uninterrupted recovery");
                    int cel=PetArt.Character(0).Select(pet.CurrentArt,age,false);
                    ids.Add(cel);
                    Assert(cel==(k<3?26:27),"only seated poses at impact");
                    int floor=m.Zone.Bottom-pet.Origin.Y;
                    using(var puff=pet.Snapshot())
                    using(var clear=plain.Snapshot()){
                        Assert(AlphaEdge(puff,"bottom",0,puff.Height)==floor-1,"grounded recovery");
                        int left=0,right=0;
                        for(int y=floor-n/10;y<floor;y++)for(int x=0;x<puff.Width;x++){
                            if(puff.GetPixel(x,y)==clear.GetPixel(x,y))continue;
                            if(x<puff.Width/2)left++;else right++;
                        }
                        if(k<3)Assert(left>0&&right>0,"first-frame dust on both sides");
                        if(k>=4)Assert(left==0&&right==0,"no dust after impact");
                    }
                }
                Assert(ids.Count==2,"no stand-up cels");
                m.Tick(t+.751,.1,"thinking",true);
                pet.DrawAt(t+.751,"thinking");
                Assert(!m.Recovering&&pet.CurrentArt=="thinking"&&m.LandedAt==t,"return to work without a second puff");
            }
            Console.WriteLine("Landing dust: OK");
        }
        static void FastCollisions(){
            var zone=new Rectangle(-500,-20,840,830);
            foreach(int speed in new[]{-64000,64000}){
                var m=new Motion(184,zone,.5,0,1);
                m.Grab(new Point(-80-speed/100,260),0);
                m.Release(new Point(-80,260),.01,true,true);
                double start=m.X;
                double first=(speed>0?m.Max-start:start-m.Min)/Math.Abs(speed);
                double second=(m.Max-m.Min)/(.53*Math.Abs(speed));
                double next=(m.Max-m.Min)/(.53*.53*Math.Abs(speed));
                double dt=first+second+next*.32;
                m.Tick(.01+dt,dt,"",true);
                double expected=(speed>0?m.Min:m.Max)+speed*.53*.53*next*.32;
                Assert(Math.Abs(m.X-expected)<.01,"two side contacts within one frame");
                m.Grab(new Point(-80,850),1);
                m.Release(new Point(-80,210),1.01,true,true);
                m.Tick(1.09,.08,"",true);
                Assert(m.Recovering&&m.Y==zone.Bottom&&m.LandedAt==1.09,"ceiling and landing within one frame");
                m.Grab(new Point(-130,-120),2);
                m.Release(new Point(-80,520),2.01,true,true);
                double x=m.X,y=m.Y;
                m.Tick(2.07,.06,"",true);
                Assert(m.Recovering&&Math.Abs(m.LandedX-x-5000*(zone.Bottom-y)/64000)<.01,"diagonal throw stops at contact");
            }
            Console.WriteLine("Fast collisions: OK");
        }
        static void Artwork(){
            var opt=new JavaScriptSerializer().Deserialize<Options>("{\"Size\":320,\"Bubbles\":true,\"Home\":0.41}");
            Assert(opt.Size==320&&opt.Home==.41,"old preferences still load");
            Assert(!new JavaScriptSerializer().Serialize(opt).Contains("Bubbles"),"obsolete preference is ignored");
            foreach(int size in new[]{112,144,184,224,268,320})CheckCels(size);
            Console.WriteLine("No speech labels, nap marks and pixel-stable typing at all sizes: OK");
        }
        static void CheckCels(int size){
            var opt=new Options{Size=size};
            using(var h=new Host(opt))
            using(var pet=new DesktopPet(h,0,0)){
                int n=pet.PixelSide;
                var m=pet.Body;m.Zone=new Rectangle(0,0,4*n,4*n);m.X=2*n;m.Y=4*n;
                foreach(string state in new[]{"idle","working","thinking","attention","attention_urgent","error","done","grateful","sleeping"}){
                    pet.DrawAt(0,state);
                    using(var b=pet.Snapshot()){
                        Assert(b.Width==n&&b.Height==n+2,"no label area above pet");
                        Assert(AlphaEdge(b,"top",0,b.Height)>=pet.HeaderHeight,"single sprite surface");
                        if(state=="sleeping"){
                            int z=0;
                            for(int y=0;y<n*.3;y++)for(int x=(int)(n*.68);x<n;x++)if(b.GetPixel(x,y).A>80)z++;
                            Assert(z>12,"floating Zzz during naps");
                        }
                    }
                }
                if(PetArt.Character(0) is DeepSeek){
                    CheckLoop(pet,"working",1,16,new RectangleF(124,126,65,28),new RectangleF(95,185,76,66));
                    CheckLoop(pet,"idle",6,24,new RectangleF(129,47,58,27),new RectangleF(145,66,29,17));
                    CheckLoop(pet,"thinking",1,16,new RectangleF(127,48,59,26),RectangleF.Empty);
                }else if(PetArt.Character(0) is Claude){
                    CheckLoop(pet,"working",1,16,new RectangleF(132,135,61,34),new RectangleF(103,211,74,46));
                    CheckLoop(pet,"idle",6,24,new RectangleF(136,50,53,28),new RectangleF(149,66,29,23));
                    CheckLoop(pet,"thinking",1,16,new RectangleF(136,46,54,31),RectangleF.Empty);
                }else if(PetArt.BuiltIn(0)==1){
                    CheckLoop(pet,"working",1,16,new RectangleF(133,135,58,32),new RectangleF(103,210,78,50));
                    CheckLoop(pet,"idle",6,24,new RectangleF(134,53,56,40),RectangleF.Empty);
                }else{
                    // Astra's blink is lower on the new face; an idle smile
                    // changes only the mouth, not the rest of the sprite.
                    CheckLoop(pet,"working",1,16,new RectangleF(132,141,62,29),new RectangleF(107,215,66,43));
                    CheckLoop(pet,"idle",6,24,new RectangleF(133,58,52,27),new RectangleF(145,73,28,21));
                    CheckLoop(pet,"thinking",1,16,new RectangleF(130,56,54,30),RectangleF.Empty);
                }
            }
        }
        static void CheckLoop(DesktopPet pet,string state,double start,int length,RectangleF eyes,RectangleF gesture){
            int n=pet.PixelSide, moving=0;
            pet.DrawAt(start,state);
            using(var first=pet.Snapshot()){
                for(int i=1;i<=length;i++){
                    pet.DrawAt(start+i*.25,state);
                    using(var frame=pet.Snapshot()){
                        int changed=0,unexpected=0;
                        for(int y=0;y<n;y++)for(int x=0;x<n;x++){
                            int row=y+pet.HeaderHeight;
                            if(frame.GetPixel(x,row).ToArgb()==first.GetPixel(x,row).ToArgb())continue;
                            changed++;
                            float u=x*320f/n,v=y*320f/n;
                            if(!gesture.Contains(u,v)&&!eyes.Contains(u,v))unexpected++;
                        }
                        Assert(unexpected==0,state+" stable colors outside action regions: "+unexpected);
                        if(state=="working"&&i==1)Assert(changed>25,"typing motion");
                        if(changed>0)moving++;
                        if(i==length)Assert(changed==0,state+" exact loop");
                    }
                }
            }
            Assert(moving>=2,state+" visible movement");
        }
        static void ThrowSpeeds(){
            var zone=new Rectangle(0,0,20000,10000);
            var start=new Point(10000,5000);
            foreach(int size in new[]{112,144,184,224,268,320})
            foreach(int speed in new[]{2000,8000,-16000,64000})
            foreach(int events in new[]{1,40}){
                var m=new Motion(size,zone,.5,0,1);
                m.Grab(start,0);
                // A single mouse-up and 1 kHz input should transfer the same velocity.
                for(int k=1;k<events;k++)
                    m.Pull(new Point(start.X+speed*k/1000,start.Y-speed*k/2000),.001*k);
                m.Release(new Point(start.X+speed/25,start.Y-speed/50),.04,events>1,true);
                double x=m.X,y=m.Y;
                m.Tick(.05,.01,"",events>1);
                Assert(Math.Abs(m.X-x-speed*.01)<.001,"uncapped flick: "+speed+" px/s, size "+size);
                Assert(Math.Abs(m.Y-y+speed*.005)<1,"vertical flick without clipping");
            }
            var test=new Motion(184,zone,.5,0,1);
            var edge=new Point(zone.Right-1,5000);
            test.Grab(new Point(edge.X-320,edge.Y),0);
            test.Release(edge,.02,true,true);
            Assert(test.Airborne&&!test.Attached,"fast edge release is a throw");
            test.Grab(new Point(edge.X-320,edge.Y),1);
            test.Pull(edge,1.02);
            test.Release(edge,1.14,true,true);
            Assert(test.Mode=="climbing","holding after a flick catches the edge");
            test.Grab(start,2);
            test.Release(new Point(start.X+320,start.Y),2.02,true,false);
            double oldX=test.X;
            test.Tick(2.03,.01,"",true);
            Assert(test.X==oldX,"lost mouse capture clears velocity");
            test.Grab(start,3);
            test.Pull(new Point(start.X+40,start.Y),3.02);
            test.Release(new Point(start.X+80,start.Y),3.02,true,true);
            oldX=test.X;
            test.Tick(3.03,.01,"",true);
            Assert(Math.Abs(test.X-oldX-40)<.001,"coalesced final input");
            Console.WriteLine("Uncapped throws: OK");
        }
        static void CharacterProfiles(string dir){
            var json=new JavaScriptSerializer();
            var fresh=new Options();
            PetArt.Load(fresh);
            Assert(PetArt.Ids.Length==4&&PetArt.Names.Length==4,"four characters and four agent slots");
            Assert(PetArt.Names[0]=="Astra 6"&&PetArt.Names[1]=="Claude 5"&&PetArt.Names[2]=="Gemini 4"&&PetArt.Names[3]=="DeepSeek V4.1","initial agent defaults");
            Assert(PetArt.Character(3).Select("done",3,false)==15,"DeepSeek holds the raised finger");
            var prior=json.Deserialize<Options>("{\"BuiltIns\":[\"astra6\",\"claude5\",\"gemini4\",\"astra6\"]}");
            PetArt.Load(prior);
            Assert(PetArt.Names[3]=="Astra 6","0.4.0 DeepSeek assignment stays unchanged");
            PetArt.Select(prior,1,3);
            PetArt.Load(json.Deserialize<Options>(json.Serialize(prior)));
            Assert(prior.BuiltIns[1]=="deepseek41"&&PetArt.Character(1) is DeepSeek&&PetArt.Names[3]=="Astra 6","DeepSeek on a different profile survives restart");
            var upgrade=json.Deserialize<Options>("{\"BuiltIns\":[\"gemini4\",\"astra6\",\"astra6\",\"gemini4\"]}");
            PetArt.Load(upgrade);
            Assert(PetArt.Names[1]=="Astra 6"&&PetArt.Names[3]=="Gemini 4","0.3.1 assignments are never overwritten");
            PetArt.Select(upgrade,3,2);
            PetArt.Load(json.Deserialize<Options>(json.Serialize(upgrade)));
            Assert(upgrade.BuiltIns[3]=="claude5"&&PetArt.Names[3]=="Claude 5"&&PetArt.Names[1]=="Astra 6","Claude 5 can be used independently of Claude Code");
            Assert(PetArt.Character(3).Select("done",3,false)==15,"Claude holds the glasses adjustment");
            var old=json.Deserialize<Options>("{\"Size\":224,\"Character\":1}");
            PetArt.Load(old);
            Assert(PetArt.Names[1]=="Claude 5"&&PetArt.Names[2]=="Gemini 4","legacy settings without saved assignments get defaults");
            string picture=Path.Combine(dir,"a.png");
            old.Packs[3]=picture;
            PetArt.Load(old);
            PetArt.Select(old,0,1);
            PetArt.Select(old,2,0);
            old.Party=true;
            var saved=json.Serialize(old);
            PetArt.Free();
            var restored=json.Deserialize<Options>(saved);
            PetArt.Load(restored);
            Assert(restored.Party&&restored.Character==1&&restored.Size==224,"team preferences preserved");
            Assert(PetArt.Names[0]=="Gemini 4"&&PetArt.Names[1]=="Claude 5"&&PetArt.Names[2]=="Astra 6","profile choices survive restart");
            Assert(PetArt.Slots[3]!=null&&PetArt.Slots[3].IsPng&&restored.Packs[3]==picture,"custom slot preserved");
            PetArt.Select(restored,3,1);
            Assert(PetArt.Slots[3]==null&&PetArt.Names[3]=="Gemini 4"&&File.Exists(picture),"switching never modifies the imported file");
            restored.BuiltIns[0]="unavailable";
            PetArt.Load(restored);
            Assert(PetArt.Names[0]=="Astra 6"&&PetArt.Names[3]=="Gemini 4","unknown id falls back locally");
            using(var h=new Host(restored))
            using(var panel=new PanelWindow(h))
            using(var canvas=new Bitmap(828,600))
            using(var g=Graphics.FromImage(canvas)){
                panel.Draw(g,0,1);
                Assert(canvas.GetPixel(640,184).A>0,"built-in picker renders");
            }
            Assert(PetArt.Character(3).Select("done",3,false)==15,"Gemini holds a victory sign");
            for(int id=0;id<PetArt.Ids.Length;id++){
                PetArt.Select(restored,0,id);
                var seen=new HashSet<int>();
                using(var b=new Bitmap(320,320))
                using(var g=Graphics.FromImage(b))
                foreach(string state in new[]{"idle","working","sleeping","thinking","sitting","falling","land_flop","dragged","error","done","attention","grateful","walking","climbing","ceiling","surprised"})
                foreach(bool left in new[]{true,false})
                for(int k=0;k<32;k++){
                    var t=k*.25;
                    int cel=PetArt.Character(0).Select(state,t,left);
                    if(!seen.Add(cel))continue;
                    g.Clear(Color.Transparent);PetArt.Draw(g,0,state,t,left);
                    int top=AlphaEdge(b,"top",0,b.Height);
                    int bottom=AlphaEdge(b,"bottom",0,b.Height);
                    Assert(top>0&&bottom<319&&bottom-top>165,"visible, unclipped "+PetArt.Names[0]+" "+state+" "+cel);
                    Assert(AlphaEdge(b,"left",0,320)>0&&AlphaEdge(b,"right",0,320)<319,"horizontal clearance");
                }
                Assert(seen.Count>=53,"full built-in state coverage");
                Console.WriteLine(PetArt.Names[0]+": "+seen.Count+" distinct cels");
            }
            PetArt.Free();
        }
        static void Assets(string dir){
            var png=Path.Combine(dir,"a.png");
            using(var b=new Bitmap(128,128))using(var g=Graphics.FromImage(b)){
                Palette.Mark(g,28,28,72);b.Save(png,ImageFormat.Png);
            }
            string json="{\"format\":\"thatpet-pack/1\",\"name\":\"Tester\",\"id\":\"demo\",\"floor\":0.955,\"canvas\":128,\"poses\":{\"stand\":{\"file\":\"a.png\"}},\"animations\":{\"idle\":{\"frames\":[[\"stand\",200],[\"stand\",300]],\"loop\":true,\"xfade\":80,\"fx\":[\"breathe\"]},\"working\":{\"frames\":[[\"stand\",245]],\"next\":\"idle\"}}}";
            string file=Path.Combine(dir,"pack.json"); File.WriteAllText(file,json);
            using(var pack=Pack.Read(file))using(var one=Pack.Read(png))using(var b=new Bitmap(320,320))using(var g=Graphics.FromImage(b)){
                pack.Paint(g,"working",1,false);
                Assert(b.GetPixel(160,160).A>80&&b.GetPixel(0,0).A==0,"pack and alpha");
                one.Paint(g,"idle",2,false);Assert(one.IsPng,"PNG");
            }
            foreach(string malformed in new[]{json.Replace("a.png","../a.png"),json.Replace("\"stand\",200","\"no\",200"),json.Replace("200","0"),json.Replace("128","333")}){
                File.WriteAllText(file,malformed);
                bool threw=false;
                try {using(var ignored=Pack.Read(file)){} }catch{threw=true;}
                Assert(threw,"reject malformed");
            }
            Console.WriteLine("Import: OK");
        }
        static Dictionary<string,object> FirstHook(object list){
            return (Dictionary<string,object>)((System.Collections.IList)list)[0];
        }
        static void CodexHooks(string file,string config){
            // Only execute the newly generated handlers from our isolated CODEX_HOME.
            var js=new JavaScriptSerializer();
            var root=(Dictionary<string,object>)js.DeserializeObject(config);
            var hooks=(Dictionary<string,object>)root["hooks"];
            string shell=Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe");
            foreach(string name in new[]{"UserPromptSubmit","PreModelRequest","PreToolUse","PermissionRequest"}){
                var group=FirstHook(hooks[name]);
                string command=(string)FirstHook(group["hooks"])["command"];
                var data=new Dictionary<string,object>{{"hook_event_name",name},{"session_id","SECRET"},
                    {"turn_id","test-turn"},{"model","test-model"}};
                if(name=="UserPromptSubmit")data["prompt"]="SECRET";
                if(name=="PreToolUse"||name=="PermissionRequest")data["tool_name"]="Bash";
                string expected=name=="PreToolUse"?"working":name=="PermissionRequest"?"review":"thinking";
                CLI("-NoLogo -NoProfile -NonInteractive -Command \""+command+"\"",js.Serialize(data),expected,"",shell);
                var feed=new Feed();
                if(name=="PermissionRequest"){
                    Assert(!feed.Accept(latest,0,true)&&feed.Pick(5,0)==null&&feed.Last==null,"a Codex policy check is not a user-facing prompt");
                    continue;
                }
                Assert(latest.Agent=="codex"&&latest.Session==Signal.Direct("codex",expected,"SECRET","").Session&&
                    feed.Accept(latest,0,true),name+" through PowerShell and the local pipe");
                var active=feed.Pick(.3,0);
                Assert(active!=null&&active.Shown(.3)==expected&&feed.Pick(.3,1)==null,name+" wakes only the Codex lane");
                var body=new Motion(184,new Rectangle(0,0,1440,900),.5,0,17){Mode="sleeping"};
                body.Tick(.3,.03,active.Shown(.3),true);
                Assert(body.Mode=="idle",name+" interrupts an autonomous nap");
            }
            // An older installation can point at the right EXE but lack the model hook.
            hooks.Remove("PreModelRequest");
            File.WriteAllText(file,js.Serialize(root));
            Assert(CodingHooks.NeedsUpdate("codex",executable),"missing Codex model hook");
            CodingHooks.Connect("codex",executable);
            Assert(!CodingHooks.NeedsUpdate("codex",executable),"Codex model hook restored");
            root=(Dictionary<string,object>)js.DeserializeObject(File.ReadAllText(file));
            hooks=(Dictionary<string,object>)root["hooks"];
            var owned=FirstHook(hooks["UserPromptSubmit"]);
            var other=new {hooks=new[]{new {type="command",command="echo external"}}};
            hooks["UserPromptSubmit"]=new object[]{owned,other,owned};
            File.WriteAllText(file,js.Serialize(root));
            Assert(CodingHooks.NeedsUpdate("codex",executable),"duplicate Codex handlers");
            CodingHooks.Connect("codex",executable);
            string migrated=File.ReadAllText(file);
            Assert(!CodingHooks.NeedsUpdate("codex",executable)&&migrated.Contains("echo external"),"deduplicate only OpenPet hooks");
            CodingHooks.Connect("codex",executable);
            Assert(File.ReadAllText(file)==migrated,"idempotent Codex repair");
            Console.WriteLine("Codex PowerShell hooks + migration: OK");
        }
        static void GoogleHooks(string config){
            // Exercise the generated Windows commands, not a reconstruction of their arguments.
            var root=(Dictionary<string,object>)new JavaScriptSerializer().DeserializeObject(config);
            var hooks=(Dictionary<string,object>)root["openpet-desktop"];
            string shell=Path.Combine(Environment.SystemDirectory,"cmd.exe");
            Action<string,string,string> send=(name,fields,expected)=>{
                var handler=FirstHook(hooks[name]);
                if(name.EndsWith("ToolUse",StringComparison.Ordinal)){
                    Assert((string)handler["matcher"]=="*","Antigravity matches every tool");
                    handler=FirstHook(handler["hooks"]);
                }
                string payload="{\"hookEventName\":\""+name+"\",\"conversationId\":\"SECRET\","+
                    "\"rootConversationId\":\"SECRET\",\"lastUserInput\":\"SECRET\","+fields+"}";
                CLI("/D /S /C \""+handler["command"]+"\"",payload,expected,
                    name=="Stop"?"{\"decision\":\"stop\"}":"{}",shell);
                Assert(latest.Agent=="antigravity"&&latest.Session==Signal.Direct("antigravity","thinking","SECRET","").Session,
                    name+" preserves the Antigravity conversation through cmd.exe");
            };
            send("PreInvocation","\"invocationNum\":0,\"initialNumSteps\":1","thinking");
            var feed=new Feed();
            Assert(feed.Accept(latest,0,true),"Antigravity starts a turn");
            var active=feed.Pick(.3,2);
            Assert(active!=null&&active.Shown(.3)=="thinking"&&feed.Pick(.3,0)==null,"only Gemini wakes");
            var body=new Motion(184,new Rectangle(0,0,1440,900),.5,0,17){Mode="sleeping"};
            body.Tick(.3,.03,active.Shown(.3),true);
            Assert(body.Mode=="idle","Antigravity interrupts an autonomous nap");

            const string tool="\"toolCall\":{\"id\":\"call-SECRET\",\"name\":\"run_command\",\"args\":{\"CommandLine\":\"SECRET\"}}";
            send("PreToolUse",tool,"working");
            string id=latest.Call;
            Assert(id!=null&&id.Length==16&&id!=latest.Session,"opaque Antigravity tool ID");
            send("PostToolUse",tool+",\"result\":\"SECRET\",\"error\":\"\"","tool_end");
            Assert(latest.Call==id,"Antigravity result matches its tool");
            send("PreToolUse","\"toolCall\":{\"id\":\"ask-SECRET\",\"name\":\"ask_question\",\"args\":{}}","attention");
            const string stop="\"terminationReason\":\"NO_TOOL_CALL\",\"fullyIdle\":";
            send("Stop",stop+"false","background");
            Assert(!latest.BackgroundCleared&&feed.Accept(latest,1,true),"Antigravity reports background work");
            active=feed.Pick(3600,2);
            Assert(active!=null&&active.Shown(3600)=="working"&&!feed.Advance(3600)&&feed.Turns==0,
                "Antigravity keeps working without a premature celebration");
            send("Stop",stop+"true","done");
            Assert(latest.BackgroundCleared&&feed.Accept(latest,3601,true)&&feed.Advance(3602)&&feed.Turns==1,
                "only a fully idle Antigravity stop finishes the turn");
            Console.WriteLine("Antigravity cmd.exe hooks + background jobs: OK");
        }
        static void Files(string local){
            Environment.SetEnvironmentVariable("CODEX_HOME",local);Environment.SetEnvironmentVariable("CLAUDE_CONFIG_DIR",local);
            foreach(string a in Signal.Agents){
                bool native=a=="codex"||a=="claude";
                string f=native?CodingHooks.ConfigPath(a):Path.Combine(local,a=="deepseek"?"patch.yml":"agy.json");
                bool yaml=a=="deepseek";
                string orig=yaml?"# my profile\n[]\n":"{\"preserved\": {\"demo\": 25}}";
                File.WriteAllText(f,orig);
                Action<bool> set=add=>{
                    if(native){if(add)CodingHooks.Connect(a,executable);else CodingHooks.Disconnect(a,executable);}
                    else OtherHooks.Change(a,executable,add,f);
                };
                set(true);string config=File.ReadAllText(f);set(true);
                if(native){
                    Assert(!CodingHooks.NeedsUpdate(a,executable),a+" points at this version");
                    Assert(CodingHooks.NeedsUpdate(a,Path.Combine(local,"OpenPet.exe")),a+" detects moved executable");
                    File.WriteAllText(f,config.Replace("OpenPet.exe","old\\\\OpenPet.exe"));
                    Assert(CodingHooks.NeedsUpdate(a,executable),a+" stale observer detected");
                    set(true);
                    Assert(!CodingHooks.NeedsUpdate(a,executable),a+" hook migration");
                }
                if(yaml){
                    string module=Path.Combine(local,"openpet-desktop.mjs");
                    string current=File.ReadAllText(module);
                    Assert(current.Contains("observer v3")&&current.Contains("case 'tool/result'")&&current.Contains("job/settled"),"Harness observer embedded");
                    string legacy=OtherHooks.LegacyProgram(executable);
                    File.WriteAllText(module,legacy+"// user change");
                    bool protectedFile=false;
                    try{set(true);}catch(IOException){protectedFile=true;}
                    Assert(protectedFile&&File.ReadAllText(module)==legacy+"// user change","preserve edited observer");
                    File.WriteAllText(module,legacy);
                    Assert(OtherHooks.ReadTarget(a,f)==executable,"recognize unmodified observer v1");
                    Assert(OtherHooks.NeedsHarnessUpdate(executable,f),"legacy observer needs update even at same path");
                    set(true);
                    Assert(File.ReadAllText(module)==current&&File.ReadAllText(f)==config,"update observer without changing YAML");
                    Assert(!OtherHooks.NeedsHarnessUpdate(executable,f)&&OtherHooks.NeedsHarnessUpdate(executable+"new.exe",f),"detect changed Harness relay path");
                    Assert(Directory.GetFiles(local,"openpet-desktop.mjs.openpet-*.bak").Length==1,"observer backup");
                }
                Assert(config==File.ReadAllText(f),a+" idempotency");
                Assert(native?CodingHooks.IsInstalled(a):OtherHooks.ReadTarget(a,f)!=null,a+" configured");
                if(a=="codex")CodexHooks(f,config);
                if(a=="antigravity"){
                    GoogleHooks(config);
                    Assert(!OtherHooks.NeedsGoogleUpdate(executable,f),"Antigravity points at this version");
                    File.WriteAllText(f,config.Replace("OpenPet.exe","old\\\\OpenPet.exe"));
                    Assert(OtherHooks.NeedsGoogleUpdate(executable,f),"stale Antigravity observer detected");
                    set(true);
                    Assert(!OtherHooks.NeedsGoogleUpdate(executable,f)&&OtherHooks.ReadTarget(a,f)==executable,
                        "Antigravity observer repointed to this version");
                }
                set(false);
                string after=File.ReadAllText(f);
                if(a=="codex")Assert(after.Contains("echo external")&&!CodingHooks.NeedsUpdate(a,executable),"Codex disconnect preserves third-party hooks");
                Assert(after.Contains(yaml?"# my profile":"preserved")&&!after.Contains("openpet-desktop")&&!after.Contains("OpenPet.exe"),a+" disconnect");
                Assert(Directory.GetFiles(local,Path.GetFileName(f)+".openpet-*.bak").Length>=1,a+" backup");
            }
            Console.WriteLine("4 isolated integrations: OK");
        }
        [STAThread] public static int Main(string[] args) {
            try{
                Environment.SetEnvironmentVariable("OPENPET_TEST_CHANNEL",Guid.NewGuid().ToString("N"));
                if(args.Length<2)throw new Exception("Specify the OpenPet.exe and a new test folder.");
                executable=Path.GetFullPath(args[0]); string dir=Path.GetFullPath(args[1]);
                if(!File.Exists(executable)||Directory.Exists(dir))throw new Exception("Expected existing EXE and new folder");
                Directory.CreateDirectory(dir);
                Timing(); QuietEvents.Check(Assert); Pipes(); Files(dir);Assets(dir); Layers(); QuietMotion.Check(Assert);
                TeamChecks.Check(Assert);
                EdgeTrips.Check(Assert);
                CharacterProfiles(dir);
                HeadpatChecks.Check(Assert,dir);
                var settings=new Options();
                for(int id=0;id<PetArt.Ids.Length;id++){
                    PetArt.Select(settings,0,id);
                    Console.WriteLine(PetArt.Names[0]);
                    Movement(); SilentCarry(); Artwork(); LandingDust();
                }
                PetArt.Free();
                ThrowSpeeds(); FastCollisions();
                Console.WriteLine("PASS: "+tests+" assertions");
                return 0;
            }catch(Exception e){Console.WriteLine(e);return 1;}
        }
    }
}
