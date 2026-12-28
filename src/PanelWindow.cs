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
        bool[] setup=new bool[4];
        string[] status={"Brak integracji","Brak integracji","Nie wykryto konfiguracji","Nie wykryto konfiguracji"};
        bool autorun;
        Options opt;
        Graphics g;
        static readonly string[] Names={"Postacie","Agenci","Ustawienia"};
        static readonly string[] Demos={"thinking","working","attention","done","error","sleeping"};
        static readonly string[] DemoLabels={"Myślenie","Praca","Prośba o zgodę","Sukces","Błąd","Drzemka"};
        static readonly string[] Notes={"Po dodaniu zaufaj wpisom OpenPet w /hooks lub Ustawienia → Hooks.","Otwórz nową sesję Claude Code w zaufanym projekcie.","Działa przez zdarzenia w aplikacji, IDE i CLI. Po zmianie uruchom je ponownie.","Lokalna wtyczka Cordis. Po zmianie uruchom dsh ponownie."};
        static readonly Color bg=Palette.Bg,white=Palette.Ink,mint=Palette.Mint,soft=Palette.Soft,dim=Palette.Muted,line=Palette.Line,card=Palette.Surface;
        static Rectangle R(int x,int y,int w,int h){return new Rectangle(x,y,w,h);}
        public PanelWindow(Host app) {
            host=app; opt=app!=null?host.Opt:new Options();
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
            VisibleChanged+=(s,e)=>{repaint.Enabled=Visible;};
        }
        protected override void Dispose(bool disposing) {if(disposing)repaint.Dispose();base.Dispose(disposing);}
        protected override void OnFormClosing(FormClosingEventArgs e){
            if(e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();return;}
            base.OnFormClosing(e);
        }
        public void SwitchTab(int n){
            page=n;key=hover=-1;
            if(n==1)RefreshAgents();
            if(n==2)autorun=Options.AutoStart;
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
            int[] xx={437,549,650};int[] ww={112,101,146};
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
            if(n>=0)targets[n].Invoke();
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
        void Characters(){
            int i=opt.Party?view:opt.Character;
            var accent=Palette.Lilac;
            double t=host==null?.74:host.Now;
            var hero=R(32,97,304,326);
            Palette.Scenery(g,hero,1);
            Outline(hero,Palette.C(0x584d79),17,1);
            var active=host==null||host.Quiet?null:host.Events.Pick(host.Now,opt.Party?i:-1);
            string pose=host!=null&&host.DemoUntil>t?host.DemoState:active!=null?active.Shown(t):"idle";
            if(lastPreview!=pose){lastPreview=pose;startPose=t;}
            Palette.Sprite(g,i,pose,t-startPose,34,104,300,false);
            if(HitArea(hero,()=>host.Demo("surprised")))Outline(hero,accent,17,1.5f);
            Palette.Star(g,Color.FromArgb(153,accent),80,182,7);
            Palette.Star(g,Color.FromArgb(211,accent),303,316,10);
            L(PetArt.Names[i],360,92,270,49,29,white,true,false);
            L("Cała ekipa",647,98,97,37,15,opt.Party?mint:white,true,false);
            Toggle(R(646,98,150,37),opt.Party,()=>{view=i;opt.Party=!opt.Party;opt.Character=i;host.Change(true);host.ShowPets(true);});
            string meta=PetArt.Slots[i]==null?"Animacja klatkowa   /   10 kl./s":PetArt.Slots[i].IsPng?"PNG   /   ruch całej sylwetki":
                PetArt.Slots[i].PoseCount+" póz   /   "+PetArt.Slots[i].AnimationCount+" animacji";
            if(PetArt.Errors[i]!=null)meta="Nie znaleziono grafiki. Wybierz plik ponownie.";
            L(meta,361,140,432,25,14,PetArt.Errors[i]==null?accent:Palette.Peach,true,false);
            L(opt.Party?"Każdy agent ma osobną postać.":"Wybrana postać reaguje na wszystkich agentów.",361,172,438,27,15,soft,false,false);
            L(opt.Party?"PODGLĄD AGENTA":"PROFILE POSTACI",362,218,429,21,12,dim,true,false);
            for(int j=0;j<4;j++){
                int k=j,x=363+j%2*222,y=246+j/2*50;
                var r=R(x,y,211,42);
                bool hit=HitArea(r,()=>{view=k;if(!opt.Party)host.Choose(k);lastPreview="";});
                bool on=i==j;
                var tone=Palette.Accents[j];
                Box(r,on?Palette.Dark[j]:hit?line:card,10);
                Outline(r,on?tone:line,10,1.2f);
                Palette.Dot(g,tone,x+18,y+21,4);
                L(Signal.Titles[j],x+30,y,154,42,14,on?white:soft,true,false);
                if(on)Palette.Check(g,tone,x+190,y+21);
            }
            Button("Wczytaj PNG lub paczkę…",R(363,356,252,42),()=>Import(i),false,false,14);
            Button(PetArt.Slots[i]==null&&PetArt.Errors[i]==null?(host!=null&&host.Showing?"Zatrzymaj pokaz":"Pokaz animacji"):"Przywróć Astrę",R(627,356,169,42),()=>{
                if(PetArt.Slots[i]==null&&PetArt.Errors[i]==null)host.Showcase();
                else {PetArt.Replace(i,null);opt.Packs[i]=null;host.Change(true);}
            },false,false,14);
            L("Przeciągnij i puść przy górze lub boku ekranu, żeby się złapała.",361,401,438,26,13,dim,false,false);
            L("Przetestuj reakcje",31,433,300,30,18,white,true,false);
            Button("Podniesienie",R(439,430,151,35),()=>host.Demo("dragged"),false,false,13);
            Button("Wspinaczka i sufit",R(601,430,195,35),()=>host.Trip(),false,false,13);
            int bx=32;
            int[] widths={120,99,163,108,97,127};
            for(int j=0;j<Demos.Length;j++){
                int k=j;
                Button(DemoLabels[j],R(bx,474,widths[j],42),()=>host.Demo(Demos[k]),false,host!=null&&host.DemoUntil>t&&host.DemoState==Demos[j],14);
                bx+=widths[j]+10;
            }
        }
        void Import(int slot){
            using(var dlg=new OpenFileDialog{Title="OpenPet  ·  Wybierz pack.json lub grafikę PNG",Filter="Paczka lub grafika|*.json;*.png|Manifest paczki|*.json|Grafika PNG|*.png",CheckFileExists=true,RestoreDirectory=true}) {
                if(dlg.ShowDialog(this)!=DialogResult.OK)return;
                try {
                    PetArt.Replace(slot,dlg.FileName);opt.Packs[slot]=dlg.FileName;
                    host.Change(true);host.ShowPets(true);lastPreview="";
                } catch(Exception e){MessageBox.Show(this,e.Message,"OpenPet  ·  Nie można wczytać pliku",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
            }
        }
        void RefreshAgents(){
            for(int i=0;i<4;i++){
                string agent=Signal.Agents[i];
                setup[i]=i<2?CodingHooks.IsInstalled(agent):OtherHooks.IsInstalled(agent);
                status[i]=i<2?CodingHooks.Status(agent):OtherHooks.Status(agent);
            }
        }
        void Connect(int i) {
            try {
                string a=Signal.Agents[i],title=Signal.Titles[i],exe=Application.ExecutablePath;
                string path=i<2?CodingHooks.ConfigPath(a):OtherHooks.ConfigPath(a);
                bool add=!setup[i];
                string intro=add?"Dodać lokalną integrację OpenPet dla "+title+"?":"Usunąć integrację OpenPet dla "+title+"?";
                string note=add?"Agent będzie uruchamiał ten plik przy zdarzeniach:\n"+exe+
                     "\n\nOpenPet przetwarza dane na komputerze. Nie zapisuje treści poleceń ani kodu. Nie przenoś pliku EXE po podłączeniu.":
                    "Pozostałe integracje nie zostaną odłączone.";
                if(i==3)note+="\nZmiana obejmuje również moduł openpet-desktop.mjs.";
                if(MessageBox.Show(this,intro+"\n\n"+note+"\n\nPlik konfiguracji:\n"+path+
                    "\n\nPrzed zmianą istniejącego pliku powstanie kopia .bak.","OpenPet  ·  "+title,
                    MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                string message=i<2?(add?CodingHooks.Connect(a,exe):CodingHooks.Disconnect(a,exe)):
                    (add?OtherHooks.Connect(a,exe):OtherHooks.Disconnect(a,exe));
                MessageBox.Show(this,message,"OpenPet  ·  "+title,MessageBoxButtons.OK,MessageBoxIcon.Information);
            } catch(Exception ex){MessageBox.Show(this,ex.Message,"OpenPet  ·  Nie zmieniono połączenia",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
            finally {RefreshAgents();Invalidate();}
        }
        void Agents(){
            Title("Połącz agentów","Wybierz narzędzia, które mają wysyłać zdarzenia. Treść rozmów nie jest zapisywana.");
            Button("Odśwież",R(681,93,115,35),()=>RefreshAgents(),false,false,13);
            string[] glyph={">_","✳","A","ds"};
            for(int i=0;i<4;i++) {
                int y=167+i*91,k=i;
                var accent=Palette.Accents[i];
                Box(R(32,y,764,82),card,14);
                Box(R(48,y+19,44,44),Palette.Dark[i],12);
                L(glyph[i],48,y+18,44,44,21,accent,true,true);
                L(Signal.Titles[i],105,y+10,211,30,17,white,true,false);
                L(status[i],321,y+11,335,29,13,setup[i]?mint:dim,false,false);
                L(Notes[i],105,y+39,550,30,13,soft,false,false);
                Button(setup[i]?"Odłącz":"Połącz",R(666,y+22,110,38),()=>Connect(k),!setup[i],false,14);
            }
        }
        void Behavior(){
            Title("Na pulpicie","Zmiany widać od razu. Prawy przycisk na maskotce lub ikonie w zasobniku otwiera menu.");
            Box(R(32,169,375,90),card,14);
            L("Rozmiar",47,179,210,29,16,white,true,false);
            L(opt.Size+" px",303,179,92,29,14,mint,true,true);
            int[] sizes={112,144,184,224,268,320};
            for(int i=0;i<sizes.Length;i++){
                int v=sizes[i];Button(v.ToString(),R(48+i*58,213,52,32),()=>{opt.Size=v;host.Change(true);},false,opt.Size==v,13);
            }
            Box(R(421,169,375,90),card,14);
            int count=Screen.AllScreens.Length;
            L("Ekran "+(opt.Monitor+1)+" z "+count,437,179,220,29,16,white,true,false);
            L("Punkt startowy maskotki",437,209,204,30,13,soft,false,false);
            Button(count==1?"Wyśrodkuj":"Następny",R(648,196,131,38),()=>{opt.Monitor=(opt.Monitor+1)%count;opt.Home=.5;host.Change(true);host.ShowPets(true);},false,false,14);
            Setting(0,"Spacery i wspinaczka",opt.Move,()=>opt.Move=!opt.Move);
            Setting(1,"Dymki z opisem czynności",opt.Bubbles,()=>opt.Bubbles=!opt.Bubbles);
            Setting(2,"Zawsze na wierzchu",opt.Top,()=>opt.Top=!opt.Top);
            Setting(3,"Dźwięki powiadomień",opt.Sound,()=>opt.Sound=!opt.Sound);
            Setting(4,"Klikanie przez maskotkę",opt.Through,()=>opt.Through=!opt.Through);
            Setting(5,"Tryb oszczędny  ·  15 kl./s",opt.Eco,()=>opt.Eco=!opt.Eco);
            Setting(6,"Uruchamiaj z Windows",autorun,()=>{Options.AutoStart=!autorun;autorun=Options.AutoStart;});
            Setting(7,"Wstrzymaj reakcje agentów",host!=null&&host.Quiet,()=>host.Quiet=!host.Quiet);
        }
        void Setting(int i,string title,bool value,Action change){
            int x=32+(i%2)*389,y=272+i/2*65;
            Box(R(x,y,375,56),card,12);
            L(title,x+16,y,283,56,15,white,true,false);
            Toggle(R(x+15,y,342,56),value,()=>{
                try {change();if(i<6)host.Change(false);}catch(Exception e){MessageBox.Show(this,e.Message,"OpenPet");}
            });
        }
        void Footer(){
            Rule(32,540,764);
            bool hide=host!=null&&host.Hidden;
            bool waiting=host==null||host.Events.Last==null;
            bool issue=host!=null&&host.PipeError!="";
            string last=issue?"Nie działa kanał zdarzeń. Uruchom program ponownie.":host!=null&&host.Quiet?"Reakcje wstrzymane":
                waiting?"Czekam na sygnał agenta":host.Events.Last.Title+"  ·  "+host.Events.Last.Caption+"  ·  "+Age(host.Now-host.Events.LastAt);
            Palette.Dot(g,issue?Palette.Peach:mint,40,569,4.3f);
            L(last,52,549,436,39,13,soft,false,false);
            Button(hide?"Pokaż na pulpicie":"Ukryj z pulpitu",R(496,552,144,35),()=>host.ShowPets(hide),false,false,13);
            Button(page==0?"Połącz agentów":"Wróć do postaci",R(652,552,144,35),()=>SwitchTab(page==0?1:0),true,false,13);
        }
        static string Age(double t){return t<3?"teraz":t<60?((int)t+" s temu"):t<3600?((int)t/60+" min temu"):((int)t/3600+" godz. temu");}
    }
}
