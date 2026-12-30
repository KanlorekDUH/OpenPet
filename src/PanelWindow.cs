using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using System.Collections.Generic;

namespace OpenPet
{
    internal sealed class PanelWindow:Form
    {
        class Hit {public Rectangle Bounds; public Action Invoke;}
        readonly List<Hit> targets=new List<Hit>();
        readonly Host host;
        readonly Timer repaint=new Timer();
        const int W=828,H=600;
        float z;
        int hover=-1,key=-1,page;
        readonly Headpat previewPat=new Headpat();
        PointF? click;
        bool[] setup=new bool[4];
        readonly bool[] updates=new bool[4];
        string[] status={"Not connected","Not connected","No configuration found","No configuration found"};
        bool autorun;
        Options opt;
        Graphics g;
        static readonly string[] Names={"Characters","Agents","Settings"};
        static readonly string[] Demos={"thinking","working","attention","done","error","sleeping"};
        static readonly string[] DemoLabels={"Thinking","Coding","Approval request","Success","Error","Nap"};
        static readonly string[] Notes={"Review and approve OpenPet in /hooks or Settings → Hooks.","Start a new Claude Code session in a trusted project.","Restart the app, IDE or CLI after changing the connection.","Uses a local Cordis plugin. Restart dsh after making changes."};
        static readonly Color bg=Palette.Bg,white=Palette.Ink,mint=Palette.Mint,soft=Palette.Soft,dim=Palette.Muted,line=Palette.Line,card=Palette.Surface;
        static Rectangle R(int x,int y,int w,int h){return new Rectangle(x,y,w,h);}
        public PanelWindow(Host app) {
            host=app; opt=app!=null?host.Opt:new Options();
            view=opt.Character;
            if(opt.Party&&host!=null&&!host.IsRunning(view)){
                for(int slot=0;slot<Signal.Agents.Length;slot++)
                    if(host.IsRunning(slot)){view=slot;break;}
            }
            DoubleBuffered=true; AutoScaleMode=AutoScaleMode.None;
            StartPosition=FormStartPosition.CenterScreen;
            ShowInTaskbar=true;FormBorderStyle=FormBorderStyle.FixedSingle;
            MaximizeBox=false;MinimizeBox=true;KeyPreview=true;
            if(host!=null) Icon=host.Logo;
            Text="OpenPet "+Application.ProductVersion;BackColor=bg;
            var area=Screen.FromPoint(Cursor.Position).WorkingArea;
            using(var gg=Graphics.FromHwnd(IntPtr.Zero))z=Math.Min(gg.DpiX/96f,Math.Min((area.Height-54f)/H,(area.Width-20f)/W));
            ClientSize=new Size((int)(W*z),(int)(H*z));
            repaint.Tick+=(s,e)=>{if(page==0 && WindowState!=FormWindowState.Minimized) Invalidate();};
            repaint.Interval=59;
            VisibleChanged+=(s,e)=>{
                repaint.Enabled=Visible;
                if(!Visible){previewPat.Cancel();if(host!=null)host.CancelDemo();}
            };
            Resize+=(s,e)=>{if(WindowState==FormWindowState.Minimized&&host!=null)host.CancelDemo();};
        }
        protected override void Dispose(bool disposing) {if(disposing)repaint.Dispose();base.Dispose(disposing);}
        protected override void OnFormClosing(FormClosingEventArgs e){
            if(e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();return;}
            base.OnFormClosing(e);
        }
        public void SwitchTab(int n){
            if(n!=0){previewPat.Cancel();if(host!=null)host.CancelDemo();}
            page=n;key=hover=-1;
            if(host!=null&&host.Interactive){
                if(n==1)RefreshAgents();
                if(n==2)autorun=Options.AutoStart;
            }
            Invalidate();
        }
        protected override void OnPaintBackground(PaintEventArgs e){}
        protected override void OnPaint(PaintEventArgs e) {Draw(e.Graphics,page,z);}
        internal void Draw(Graphics ctx,int tab,float zoom) {
            g=ctx;page=tab;
            var snap=g.Save();
            g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            g.Clear(bg);g.ScaleTransform(zoom,zoom);
            targets.Clear();
            Palette.Mark(g,32,19,38);
            L("OpenPet",79,16,167,42,24,white,true,false);
            int[] xx={437,567,668};int[] ww={130,101,128};
            for(int i=0;i<3;i++) {
                int k=i;var r=R(xx[i],17,ww[i],42);
                bool hit=HitArea(r,()=>SwitchTab(k));
                if(page==i||hit) Box(r,page==i?Palette.C(0x293d3d):card,12);
                L(Names[i],r,15,page==i?mint:hit?white:soft,true,true);
            }
            Rule(0,75,W);
            if(page==0)Characters(); else if(page==1) Agents(); else Behavior();
            Footer();
            g.Restore(snap);
        }
        void Box(Rectangle r,Color fill,int rad) {Palette.Box(g,r,fill,rad,Color.Empty,0);}
        void Outline(Rectangle r,Color stroke,int rad,float width) {Palette.Box(g,r,Color.Transparent,rad,stroke,width);}
        void Rule(int x,int y,int length){using(var p=new Pen(line))g.DrawLine(p,x,y,x+length,y);}
        void L(string s,int x,int y,int width,int height,int size,Color c,bool bold,bool center){Palette.Label(g,s,x,y,width,height,size,c,bold,center);}
        void L(string s,Rectangle r,int size,Color c,bool bold,bool center){Palette.Label(g,s,r.X,r.Y,r.Width,r.Height,size,c,bold,center);}
        bool HitArea(Rectangle r,Action a){
            int id=targets.Count;targets.Add(new Hit{Bounds=r,Invoke=a});
            if(id==key){var br=r;br.Inflate(3,3);Outline(br,Palette.Gold,13,1.3f);}
            return hover==id || key==id;
        }
        int Find(Point p){int x=(int)(p.X/z),y=(int)(p.Y/z);return targets.FindIndex(a=>a.Bounds.Contains(x,y));}
        protected override void OnMouseMove(MouseEventArgs e){
            int n=Find(e.Location);
            if(n!=hover){hover=n;Cursor=n>=0?Cursors.Hand:Cursors.Default;Invalidate();}
        }
        protected override void OnMouseLeave(EventArgs e){hover=-1;Invalidate();}
        protected override void OnMouseUp(MouseEventArgs e){
            if(e.Button!=MouseButtons.Left)return;
            int n=Find(e.Location); key=-1;
            if(n>=0){
                click=new PointF(e.X/z,e.Y/z);
                try{targets[n].Invoke();}finally{click=null;}
            }
            Invalidate();
        }
        protected override bool ProcessCmdKey(ref Message m,Keys keys) {
            if(keys==Keys.Escape){Hide();return true;}
            if((keys==Keys.Tab || keys==(Keys.Shift|Keys.Tab))&&targets.Count>0) {
                key=key<0?(keys==Keys.Tab?0:targets.Count-1):(key+(keys==Keys.Tab?1:-1)+targets.Count)%targets.Count;
                Invalidate();return true;
            }
            if((keys==Keys.Space||keys==Keys.Enter) && key>=0 && key<targets.Count){targets[key].Invoke();Invalidate();return true;}
            return base.ProcessCmdKey(ref m,keys);
        }
        void Button(string text,Rectangle r,Action click,bool primary,bool chosen,int px) {
            bool over=HitArea(r,click);
            Color fill=primary?(over?Palette.C(0xa6ffdf):mint):chosen?Palette.C(0x203e3d):over?Palette.C(0x30374c):card;
            Box(r,fill,11);
            if(!primary)Outline(r,chosen?mint:over?dim:Palette.C(0x393e54),11,1);
            L(text,r,px,primary?bg:chosen?mint:white,true,true);
        }
        void Toggle(Rectangle r,bool value,Action click) {
            bool over=HitArea(r,click);
            int x=r.Right-44,y=r.Y+r.Height/2;
            Box(R(x,y-12,44,24),value?mint:over?dim:Palette.C(0x44495c),12);
            Palette.Dot(g,value?bg:white,x+(value?32:12),y,8);
        }
        void Title(string text,string sub) {
            L(text,30,89,760,41,26,white,true,false);
            L(sub,31,129,765,25,14,soft,false,false);
        }
        string lastPreview="";
        double startPose;
        int view;
        void CharacterCard(int slot,int id,Rectangle r){
            bool chosen=PetArt.Slots[slot]==null&&PetArt.Errors[slot]==null&&PetArt.BuiltIn(slot)==id;
            bool hit=HitArea(r,()=>{
                if(!chosen){host.ChooseBuiltIn(slot,id);lastPreview="";}
            });
            int theme=Palette.Theme(id);
            Color accent=Palette.Accents[theme];
            Box(r,chosen?Palette.Dark[theme]:hit?line:card,12);
            Outline(r,chosen?accent:hit?dim:line,12,chosen?1.6f:1);
            int x=r.X+r.Width/2,y=r.Y+22;
            Palette.Dot(g,Color.FromArgb(52,accent),x,y,18);
            var keep=g.Save();
            using(var disc=new GraphicsPath()){
                disc.AddEllipse(x-18,y-18,36,36);
                g.SetClip(disc,CombineMode.Intersect);
            }
            g.TranslateTransform(x,y);
            g.ScaleTransform(.48f,.48f);
            g.TranslateTransform(-160,id==3?-51:id==1?-67:-64);
            PetArt.Portrait(g,id);
            g.Restore(keep);
            L(PetArt.Titles[id],r.X+1,r.Y+41,r.Width-2,21,13,chosen?white:soft,true,true);
            if(chosen)Palette.Check(g,accent,r.Right-14,r.Y+14);
        }
        void Characters(){
            int i=opt.Party?view:opt.Character;
            int theme=Palette.Theme(PetArt.Slots[i]==null?PetArt.BuiltIn(i):0);
            var accent=Palette.Accents[theme];
            double t=host==null?.74:host.Now;
            var hero=R(32,97,304,326);
            Palette.Scenery(g,hero,theme);
            Outline(hero,Color.FromArgb(100,accent),17,1);
            Activity active;
            string pose=host==null?"":host.PoseFor(opt.Party?i:-1,t,out active);
            if(pose=="")pose="idle";
            if(pose=="climbing"&&host!=null&&host.DemoUntil-t<2.35)pose="ceiling";
            if(lastPreview!=pose){lastPreview=pose;startPose=t;}
            bool canPat=opt.Headpats&&PetArt.Slots[i]==null;
            Palette.Sprite(g,i,pose,t-startPose,34,104,300,false,previewPat,t,canPat);
            if(HitArea(hero,()=>{
                if(canPat&&click.HasValue&&previewPat.Head.Contains(
                    (click.Value.X-34)*320f/300,(click.Value.Y-104)*320f/300))
                    previewPat.Touch(i,host.Now);
                else host.Demo("surprised",i);
            }))Outline(hero,accent,17,1.5f);
            Palette.Star(g,Color.FromArgb(153,accent),80,182,7);
            Palette.Star(g,Color.FromArgb(211,accent),303,316,10);
            L(PetArt.Names[i],360,92,270,49,29,white,true,false);
            L("Team mode",647,98,97,37,15,opt.Party?mint:white,true,false);
            Toggle(R(646,98,150,37),opt.Party,()=>{view=i;opt.Party=!opt.Party;opt.Character=i;host.Change(true);host.ShowPets(true);});
            string meta=PetArt.Slots[i]==null?"Frame-by-frame   /   "+SpriteSet.Rate+" fps":PetArt.Slots[i].IsPng?"PNG   /   Full-body motion":
                PetArt.Slots[i].PoseCount+(PetArt.Slots[i].PoseCount==1?" pose":" poses")+"   /   "+
                PetArt.Slots[i].AnimationCount+(PetArt.Slots[i].AnimationCount==1?" animation":" animations");
            if(PetArt.Errors[i]!=null)meta="Unable to load artwork. Select the file again.";
            else if(PetArt.Slots[i]==null&&PetArt.Character(i) is Claude)meta="Opus 5.6   /   "+meta;
            L(meta,361,140,432,25,14,PetArt.Errors[i]==null?accent:Palette.Peach,true,false);
            int stride=(433+8)/PetArt.Ids.Length;
            for(int id=0;id<PetArt.Ids.Length;id++)
                CharacterCard(i,id,R(363+stride*id,170,stride-8,66));
            L(opt.Party?"AGENT PROFILES":"PROFILE  /  REACTS TO ALL AGENTS",362,240,429,21,12,dim,true,false);
            if(opt.Party){
                int count=host==null?0:host.PetCount;
                Palette.Dot(g,count>0?mint:dim,711,251,3.5f);
                L(count+" running",719,240,79,21,12,count>0?mint:dim,true,false);
            }
            for(int j=0;j<4;j++){
                int k=j,x=363+j%2*222,y=265+j/2*45;
                var r=R(x,y,211,39);
                bool hit=HitArea(r,()=>{view=k;if(!opt.Party)host.Choose(k);else host.CancelDemo();lastPreview="";});
                bool on=i==j;
                var tone=Palette.Accents[j];
                Box(r,on?Palette.Dark[j]:hit?line:card,10);
                Outline(r,on?tone:line,10,1.2f);
                if(opt.Party){
                    bool live=host!=null&&host.IsRunning(j);
                    Palette.Dot(g,live?Color.FromArgb(36,mint):dim,x+15,y+20,live?8:4);
                    Palette.Dot(g,live?mint:on?Palette.Dark[j]:hit?line:card,x+15,y+20,live?4:2.6f);
                }else if(on)Palette.Check(g,tone,x+15,y+20);
                else Palette.Dot(g,tone,x+15,y+20,4);
                string agent=j==3?"DeepSeek":Signal.Titles[j];
                L(agent,x+25,y,87,39,13,on?white:soft,true,false);
                L(PetArt.Names[j],x+113,y,95,39,12,on?white:dim,false,false);
            }
            Button("Load PNG or pack…",R(363,356,252,42),()=>Import(i),false,false,14);
            Button(PetArt.Slots[i]==null&&PetArt.Errors[i]==null?(host!=null&&host.Showing?"Stop preview":"Play animations"):"Restore built-in",R(627,356,169,42),()=>{
                if(PetArt.Slots[i]==null&&PetArt.Errors[i]==null)host.Showcase(i);
                else {host.ChooseBuiltIn(i,PetArt.BuiltIn(i));lastPreview="";}
            },false,false,14);
            string hint=!opt.Party?"Choose a profile, then pick its character above.":
                host!=null&&host.IsRunning(i)?"Only running apps show a pet. Each reacts to its own agent.":
                "This app is closed. You can still preview its character here.";
            L(hint,361,401,438,26,13,dim,false,false);
            L("Try a reaction",31,433,300,30,18,white,true,false);
            if(canPat)Button("Headpat",R(278,430,151,35),()=>previewPat.Touch(i,host.Now),false,previewPat.Active(t),13);
            Button("Pick up",R(439,430,151,35),()=>host.Demo("dragged",i),false,false,13);
            Button("Climb and hang",R(601,430,195,35),()=>host.Trip(i),false,false,13);
            int bx=32;
            int[] widths={120,99,163,108,97,127};
            for(int j=0;j<Demos.Length;j++){
                int k=j;
                Button(DemoLabels[j],R(bx,474,widths[j],42),()=>host.Demo(Demos[k],i),false,host!=null&&host.Previewing(i,t)&&host.DemoState==Demos[j],14);
                bx+=widths[j]+10;
            }
        }
        void Import(int slot){
            using(var dlg=new OpenFileDialog{Title="OpenPet  ·  Choose pack.json or a PNG image",Filter="Character packs and images|*.json;*.png|Pack manifest|*.json|PNG image|*.png",CheckFileExists=true,RestoreDirectory=true}) {
                if(dlg.ShowDialog(this)!=DialogResult.OK)return;
                try {
                    PetArt.Replace(slot,dlg.FileName);opt.Packs[slot]=dlg.FileName;
                    host.Change(false);if(!opt.Party)host.ShowPets(true);lastPreview="";
                } catch(Exception e){MessageBox.Show(this,e.Message,"OpenPet  ·  Could not load file",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
            }
        }
        void RefreshAgents(){
            for(int i=0;i<4;i++){
                string agent=Signal.Agents[i];
                setup[i]=i<2?CodingHooks.IsInstalled(agent):OtherHooks.IsInstalled(agent);
                status[i]=i<2?CodingHooks.Status(agent):OtherHooks.Status(agent);
                updates[i]=false;
                if(!setup[i])continue;
                try{
                    updates[i]=i<2?CodingHooks.NeedsUpdate(agent,Application.ExecutablePath):
                        i==2?OtherHooks.NeedsGoogleUpdate(Application.ExecutablePath,OtherHooks.ConfigPath(agent)):
                        OtherHooks.NeedsHarnessUpdate(Application.ExecutablePath,OtherHooks.ConfigPath(agent));
                    if(updates[i])status[i]=i==0?"Update hooks for this version":"Update available";
                }catch(IOException){status[i]="Check the configuration";}
            }
        }
        void Connect(int i,bool update=false) {
            try {
                string a=Signal.Agents[i],title=Signal.Titles[i],exe=Application.ExecutablePath;
                string path=i<2?CodingHooks.ConfigPath(a):OtherHooks.ConfigPath(a);
                bool add=update||!setup[i];
                string intro=update?"Update the "+title+" connection?":
                    add?"Connect OpenPet to "+title+"?":"Disconnect OpenPet from "+title+"?";
                string note=add?"The agent will run this file when events occur:\n"+exe+
                     "\n\nOpenPet processes events locally and does not save prompts or code. Keep the executable in this folder while connected.":
                    "Your other agent connections will stay active.";
                if(i==0&&add)note+="\n\nAfter updating, approve the OpenPet entries in Codex Settings → Hooks.";
                if(i==3)note+="\nThis also updates the openpet-desktop.mjs module.";
                if(MessageBox.Show(this,intro+"\n\n"+note+"\n\nConfiguration file:\n"+path+
                    "\n\nOpenPet will create a .bak backup before changing an existing file.","OpenPet  ·  "+title,
                    MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                string message=i<2?(add?CodingHooks.Connect(a,exe):CodingHooks.Disconnect(a,exe)):
                    (add?OtherHooks.Connect(a,exe):OtherHooks.Disconnect(a,exe));
                host.LastEventAt[i]=null;
                MessageBox.Show(this,message,"OpenPet  ·  "+title,MessageBoxButtons.OK,MessageBoxIcon.Information);
            } catch(Exception ex){MessageBox.Show(this,ex.Message,"OpenPet  ·  Could not update connection",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
            finally {RefreshAgents();Invalidate();}
        }
        void Agents(){
            Title("Connect agents","Choose which tools send events to OpenPet. OpenPet does not save your conversations.");
            Button("Refresh",R(681,93,115,35),()=>RefreshAgents(),false,false,13);
            string[] glyph={">_","✳","A","ds"};
            for(int i=0;i<4;i++) {
                int y=167+i*91,k=i;
                var accent=Palette.Accents[i];
                Box(R(32,y,764,82),card,14);
                Box(R(48,y+19,44,44),Palette.Dark[i],12);
                L(glyph[i],48,y+18,44,44,21,accent,true,true);
                L(Signal.Titles[i],105,y+10,211,30,17,white,true,false);
                bool update=updates[i];
                bool received=setup[i]&&!update&&host!=null&&host.LastEventAt[i].HasValue;
                string label=received?"Last event · "+Age(host.Now-host.LastEventAt[i].Value):status[i];
                Color ink=received?mint:setup[i]?Palette.Gold:dim;
                L(label,321,y+11,update?230:335,29,13,ink,false,false);
                if(i==0&&setup[i]&&!update){
                    L("Approve OpenPet in Codex Settings → Hooks.",105,y+39,320,30,13,soft,false,false);
                    L("Permission hints",450,y+39,137,30,13,soft,true,false);
                    Toggle(R(450,y+39,194,30),opt.CodexPermissionHints,()=>{
                        opt.CodexPermissionHints=!opt.CodexPermissionHints;
                        if(!opt.CodexPermissionHints)host.Events.DismissReviews(host.Now);
                        host.Change(false);
                    });
                }else L(Notes[i],105,y+39,update?442:550,30,13,soft,false,false);
                if(update)Button("Update",R(563,y+22,92,38),()=>Connect(k,true),true,false,14);
                Button(setup[i]?"Disconnect":"Connect",R(666,y+22,110,38),()=>Connect(k),!setup[i],false,14);
            }
        }
        void Behavior(){
            Title("Desktop settings","Changes take effect immediately. Right-click your pet or the system tray icon to open the menu.");
            Box(R(32,169,375,90),card,14);
            L("Pet size",47,179,210,29,16,white,true,false);
            L(opt.Size+" px",303,179,92,29,14,mint,true,true);
            int[] sizes={112,144,184,224,268,320};
            for(int i=0;i<sizes.Length;i++){
                int v=sizes[i];Button(v.ToString(),R(48+i*58,213,52,32),()=>{opt.Size=v;host.Change(true);},false,opt.Size==v,13);
            }
            Box(R(421,169,375,90),card,14);
            int count=Screen.AllScreens.Length;
            L("Display "+(opt.Monitor+1)+" of "+count,437,179,220,29,16,white,true,false);
            L("Where your pet starts",437,209,204,30,13,soft,false,false);
            Button(count==1?"Center pet":"Next display",R(648,196,131,38),()=>{opt.Monitor=(opt.Monitor+1)%count;opt.Home=.5;host.Change(true);host.ShowPets(true);},false,false,14);
            Setting(0,"Roam and climb",opt.Move,()=>opt.Move=!opt.Move);
            Setting(1,"Always on top",opt.Top,()=>opt.Top=!opt.Top);
            Setting(2,"Notification sounds",opt.Sound,()=>opt.Sound=!opt.Sound);
            Setting(3,"Click through pet",opt.Through,()=>opt.Through=!opt.Through);
            Setting(4,"Power saving",opt.Eco,()=>opt.Eco=!opt.Eco);
            Setting(5,"Start with Windows",autorun,()=>{Options.AutoStart=!autorun;autorun=Options.AutoStart;},false);
            Setting(6,"Pause agent reactions",host!=null&&host.Quiet,()=>host.Quiet=!host.Quiet,false);
            Setting(7,"Headpats",opt.Headpats,()=>opt.Headpats=!opt.Headpats);
        }
        void Setting(int i,string title,bool value,Action change,bool saveOptions=true){
            int x=32+(i%2)*389,y=272+i/2*65,width=375;
            Box(R(x,y,width,56),card,12);
            if(i>=5){
                L(title,x+16,y+4,283,25,15,white,true,false);
                string hint=i==5?"Start quietly in the tray at sign-in":
                i==6?"Applies to this session only":
                opt.Through?"Turn off click-through to pet on desktop":"Click a built-in character on the head";
                L(hint,x+16,y+27,286,23,12,soft,false,false);
            }else L(title,x+16,y,283,56,15,white,true,false);
            Toggle(R(x+15,y,width-33,56),value,()=>{
                try {change();if(saveOptions)host.Change(false);}catch(Exception e){MessageBox.Show(this,e.Message,"OpenPet");}
            });
        }
        void Footer(){
            Rule(32,540,764);
            bool hide=host!=null&&host.Hidden;
            bool waiting=host==null||host.Events.Last==null;
            bool empty=opt.Party&&host!=null&&host.PetCount==0;
            bool issue=host!=null&&host.PipeError!="";
            string last=issue?"Event channel unavailable. Restart OpenPet.":host!=null&&host.Quiet?"Agent reactions paused":
                empty?"Waiting for an agent app to open":waiting?"Waiting for agent activity":host.Events.Last.Title+"  ·  "+host.Events.Last.Caption+"  ·  "+Age(host.Now-host.Events.LastAt);
            Palette.Dot(g,issue?Palette.Peach:empty?dim:mint,40,569,4.3f);
            L(last,52,549,436,39,13,soft,false,false);
            Button(hide?"Show on desktop":"Hide from desktop",R(496,552,144,35),()=>host.ShowPets(hide),false,false,13);
            Button(page==0?"Connect agents":"Back to characters",R(652,552,144,35),()=>SwitchTab(page==0?1:0),true,false,13);
        }
        static string Age(double t){return t<3?"Just now":t<60?((int)t+"s ago"):t<3600?((int)t/60+"m ago"):((int)t/3600+"h ago");}
    }
}
