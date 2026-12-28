using System;
using System.IO;
using System.Threading;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using System.Media;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace OpenPet
{
    internal static class Start
    {
        [STAThread] static int Main(string[] args)
        {
            if(args.Length>0 && args[0]!="--tray") return Bus.Command(args);
            bool first;
            using (var singleton=new Mutex(true,@"Local\"+Bus.Name,out first)) {
                if(!first){
                    if(args.Length==0){
                        bool older=false;
                        var current=typeof(Start).Assembly.GetName().Version;
                        using(var mine=Process.GetCurrentProcess())
                        foreach(var p in Process.GetProcessesByName("OpenPet"))using(p)try{
                            if(p.Id==mine.Id||p.SessionId!=mine.SessionId)continue;
                            var v=p.MainModule.FileVersionInfo;
                            if(new Version(v.FileMajorPart,v.FileMinorPart,v.FileBuildPart,v.FilePrivatePart)<current)older=true;
                        }catch{}
                        if(older)MessageBox.Show("Działa jeszcze starsza wersja OpenPet. Kliknij prawym przyciskiem jej ikonę w zasobniku, wybierz „Zakończ OpenPet” i uruchom nową wersję ponownie.","OpenPet "+Application.ProductVersion);
                        else Bus.Send("open");
                    }
                    return 0;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                try { using (var host=new Host(args.Length==0)) Application.Run(host); }
                catch(Exception e) { MessageBox.Show("Nie udało się uruchomić OpenPet.\n"+e.Message,"OpenPet",MessageBoxButtons.OK,MessageBoxIcon.Error); return 1;}
                finally { singleton.ReleaseMutex(); }
            }
            return 0;
        }
    }

    public sealed class Options
    {
        public int Character=0, Size=184, Monitor=0;
        public string[] Packs=new string[4];
        public bool Party=false, Move=true, Bubbles=true, Sound=false, Through=false, Top=true, Eco=false;
        public double Home=0.82;
        public static string PathName {
            get {return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OpenPet","preferences.json");}
        }
        public static Options Load(){
            try {
                if(File.Exists(PathName)&&new FileInfo(PathName).Length<8192) {
                    var p=new JavaScriptSerializer().Deserialize<Options>(File.ReadAllText(PathName));
                    p.Size=Math.Min(320,Math.Max(112,p.Size));
                    p.Monitor=Math.Min(Screen.AllScreens.Length-1,Math.Max(0,p.Monitor));
                    p.Character=Math.Min(PetArt.Names.Length-1,Math.Max(0,p.Character));
                    if(!(p.Home>=0 && p.Home<=1)) p.Home=0.82;
                    return p;
                }
            } catch(Exception) {}
            var def=new Options();def.Monitor=Array.FindIndex(Screen.AllScreens,s=>s.Primary);return def;
        }
        public void Save(){
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(PathName));
                string tmp=PathName+".tmp";
                File.WriteAllText(tmp,new JavaScriptSerializer().Serialize(this));
                if(File.Exists(PathName)) File.Replace(tmp,PathName,null); else File.Move(tmp,PathName);
            } catch(Exception e) {MessageBox.Show("Nie zapisano ustawień:\n"+e.Message,"OpenPet");}
        }
        public static bool AutoStart {
            get {
                try {using(var k=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
                    return k!=null && (k.GetValue("OpenPet") as string)=="\""+Application.ExecutablePath+"\" --tray";} catch {return false;}
            }
            set {
                using(var k=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")) {
                    if(value) k.SetValue("OpenPet","\""+Application.ExecutablePath+"\" --tray"); else k.DeleteValue("OpenPet",false);
                }
            }
        }
    }

    // One session per thread. An unresolved approval on one thread must not be hidden by
    // an unrelated "done" event. A bounded lifetime covers abrupt agent shutdowns.
    internal sealed class Activity
    {
        internal Signal Value;
        internal double Time, Until, Thanks;
        internal string Shown(double now){return now<Thanks?"grateful":Value.State;}
    }
    internal sealed class Feed
    {
        internal readonly Dictionary<string,Activity> Sessions=new Dictionary<string,Activity>();
        public int Turns;
        internal Signal Last;
        public double LastAt;
        internal void Accept(Signal s,double now) {
            Last=s; LastAt=now;
            string key=s.Agent+"."+s.Session;
            Activity old; Sessions.TryGetValue(key,out old);
            if(s.State=="idle") {if(old==null || old.Value.State!="done" && old.Value.State!="error") Sessions.Remove(key);return;}
            if(s.State=="done") Turns++;
            if(old==null && Sessions.Count>=96) {
                string first=null;double age=double.MaxValue;
                foreach(var pair in Sessions) if(pair.Value.Time<age){age=pair.Value.Time;first=pair.Key;}
                if(first!=null) Sessions.Remove(first);
            }
            bool back=s.State=="working"||s.State=="thinking";
            double grace=old!=null && back?(old.Value.State=="attention"?now+1.05:old.Thanks):0;
            double ttl=s.State=="done"?4.4:s.State=="error"?4.5:s.State=="attention"?1800:back?900:2.5;
            Sessions[key]=new Activity {Value=s,Time=now,Until=now+ttl,Thanks=grace};
        }
        internal Activity Pick(double now,int agent){
            Activity best=null; int highest=-1;
            foreach(var a in Sessions.Values) {
                if(a.Until<=now || (agent>=0 && a.Value.AgentIndex!=agent)) continue;
                int p=a.Value.State=="attention"?4:a.Value.State=="error"?3:a.Value.State=="done"?2:1;
                if(p>highest || (p==highest && best.Time<a.Time)) {best=a;highest=p;}
            }
            return best;
        }
    }

    internal sealed class Host: ApplicationContext
    {
        internal Options Opt;
        readonly List<DesktopPet> pets=new List<DesktopPet>();
        readonly NotifyIcon tray;
        readonly System.Windows.Forms.Timer clock=new System.Windows.Forms.Timer();
        readonly Stopwatch time=Stopwatch.StartNew();
        internal double Now {get {return time.Elapsed.TotalSeconds;}}
        internal readonly Feed Events=new Feed();
        internal bool Hidden;
        internal Icon Logo;
        internal string PipeError="";
        public string DemoState="";
        public double DemoUntil;
        internal PanelWindow Panel;
        readonly Control dispatcher;
        double previous, nextUpdate, soundAt;
        internal bool Quiet;
        ContextMenuStrip flyout;
        internal Host(Options settings) {Opt=settings;}  // noninteractive test fixture, no tray or user settings
        internal Host(bool open) {
            Opt=Options.Load();PetArt.Load(Opt);
            dispatcher=new Control();var h=dispatcher.Handle;
            Logo=Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application;
            tray=new NotifyIcon{Icon=Logo,Visible=true,Text="OpenPet  •  Prawy przycisk: menu"};
            tray.MouseClick+=(s,e)=>{ if(e.Button==MouseButtons.Left) Open(0);else if(e.Button==MouseButtons.Right) Menu();};
            Bus.Listen(s=>Post(delegate{Receive(s);}),error=>Post(delegate{PipeError=error; if(Panel!=null)Panel.Invalidate();}));
            ResetPets();
            clock.Interval=30;
            clock.Tick+=Step;
            previous=Now;
            clock.Start();
            if(open) Open(0);
        }
        void Post(Action a) {try {if(!dispatcher.IsDisposed)dispatcher.BeginInvoke(a);}catch(InvalidOperationException){}}
        internal void Open(int tab){
            if(Panel==null||Panel.IsDisposed) Panel=new PanelWindow(this);
            Panel.SwitchTab(tab);
            if(!Panel.Visible) Panel.Show();
            if(Panel.WindowState==FormWindowState.Minimized) Panel.WindowState=FormWindowState.Normal;
            Panel.Activate();
        }
        int showcaseIndex=-1;
        readonly string[] showcase={"walking","thinking","working","dragged","attention","grateful","done","error","sleeping","surprised"};
        internal void CancelDemo(){showcaseIndex=-1;DemoUntil=0;}
        internal void Trip(){
            CancelDemo();
            if(Hidden)ShowPets(true);
            foreach(var p in pets)p.Body.StartTrip(Now);
        }
        internal void Showcase(){if(showcaseIndex>=0){showcaseIndex=-1;DemoUntil=0;return;}showcaseIndex=0;DemoState=showcase[0];DemoUntil=Now+2.6;ShowPets(true);}
        internal bool Showing{get{return showcaseIndex>=0;}}
        internal void Demo(string state){
            showcaseIndex=-1;
            DemoState=state; DemoUntil=Now+(state=="done"?3.8:4.7);
            if(Hidden) ShowPets(true);
            if(Panel!=null) Panel.Invalidate();
        }
        internal void Receive(Signal s) {
            if(s.State=="open"){if(Hidden)ShowPets(true);Open(0);return;}
            DemoUntil=0;showcaseIndex=-1;
            Events.Accept(s,Now);
            if(Opt.Sound && (s.State=="attention"||s.State=="done"||s.State=="error") && Now>soundAt) {
                soundAt=Now+1;
                if(s.State=="attention") SystemSounds.Exclamation.Play();else SystemSounds.Asterisk.Play();
            }
            if(Panel!=null && Panel.Visible) Panel.Invalidate();
        }
        internal void Change(bool rearrange) {
            Opt.Save();
            if(rearrange) ResetPets();else foreach(var p in pets) p.Apply();
            if(Panel!=null) Panel.Invalidate();
        }
        internal void ResetPets() {
            foreach(var p in pets) p.Dispose(); pets.Clear();
            int n=Opt.Party?PetArt.Names.Length:1;
            for(int i=0;i<n;i++) {
                var pet=new DesktopPet(this,Opt.Party?i:Opt.Character,Opt.Party?i:-1);
                pets.Add(pet);
                if(!Hidden) pet.Show();
            }
        }
        void Step(object sender,EventArgs args){
            double now=Now,delta=Math.Min(.09,Math.Max(0,now-previous)); previous=now;
            if(showcaseIndex>=0&&now>=DemoUntil){
                if(++showcaseIndex>=showcase.Length)showcaseIndex=-1;
                else { DemoState=showcase[showcaseIndex];DemoUntil=now+(DemoState=="done"?3.7:DemoState=="grateful"?1.5:2.45); }
            }
            int period=128;
            if(!Hidden) {
                foreach(var p in pets) {
                    Activity a=Quiet?null:Events.Pick(now,p.Assigned);
                    string state=now<DemoUntil?DemoState:a==null?"":a.Shown(now);
                    string label=now<DemoUntil?"Próba  ·  "+Words.ForState(state):a==null?"":a.Value.Title+"  ·  "+(state=="grateful"?"Dzięki!":a.Value.Caption);
                    if(a!=null && now>=DemoUntil && state=="attention" && now-a.Time>30) {label=a.Value.Title+"  ·  Nadal czekam!";state="attention_urgent";}
                    p.Frame(now,delta,state,label,a);
                    period=Math.Min(period,p.Period);
                }
            }
            if(Opt.Eco) period=Math.Max(period,67);
            if(Hidden) period=200;
            if(clock.Interval!=period)clock.Interval=period;
            if(now>=nextUpdate) {
                nextUpdate=now+1;
                var a=Events.Pick(now,-1);
                tray.Text="OpenPet  ·  "+(Hidden?"Ukryty":Quiet?"Przerwa":a==null?"Czuwam":a.Value.Title+"  ·  "+a.Value.Caption);
                if(Panel!=null && Panel.Visible) Panel.Invalidate();
            }
        }
        internal void ShowPets(bool show){Hidden=!show;foreach(var p in pets)if(show)p.Show();else p.Hide();if(Panel!=null) Panel.Invalidate();}
        internal void Choose(int n) {Opt.Character=n;Opt.Party=false;Change(true);ShowPets(true);}
        internal void Menu(){
            if(flyout!=null) flyout.Dispose();
            var m=flyout=new ContextMenuStrip {Font=new Font("Segoe UI",10f),ShowImageMargin=false, ShowCheckMargin=true};
            Action<string,Action,bool> item=(s,a,check)=>m.Items.Add(new ToolStripMenuItem(s,null,(o,e)=>a()){Checked=check});
            item("OpenPet   ·   Panel",()=>Open(0),false);
            item("Połącz agentów…",()=>Open(1),false);
            m.Items.Add(new ToolStripSeparator());
            for(int i=0;i<PetArt.Names.Length;i++){int n=i;item(Signal.Titles[n]+"   ·   "+PetArt.Names[n].Replace("&","&&"),()=>Choose(n),!Opt.Party && n==Opt.Character);}
            item("Cała ekipa",()=>{Opt.Party=!Opt.Party;Change(true);ShowPets(true);},Opt.Party);
            m.Items.Add(new ToolStripSeparator());
            item("Spacery",()=>{Opt.Move=!Opt.Move;Change(false);},Opt.Move);
            item("Wspinaczka i sufit",Trip,false);
            item("Klikaj przez maskotkę",()=>{Opt.Through=!Opt.Through;Change(false);},Opt.Through);
            item("Wstrzymaj reakcje",()=>Quiet=!Quiet,Quiet);
            item(Hidden?"Pokaż maskotkę":"Ukryj maskotkę",()=>ShowPets(Hidden),false);
            item("Przywołaj tutaj",()=>{Opt.Monitor=Array.IndexOf(Screen.AllScreens,Screen.FromPoint(Cursor.Position));Opt.Home=.75;Change(true);ShowPets(true);},false);
            m.Items.Add(new ToolStripSeparator());item("Zakończ OpenPet",()=>ExitThread(),false);
            m.Show(Cursor.Position);
        }

        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr hwnd,int cmd);
        internal void PetClick(Activity active) {
            // Never send keys or responses. A unique visible client window is the only focus target.
            if(active!=null) {
                string app=new[]{"Codex","Claude","Antigravity","dsh"}[active.Value.AgentIndex];
                var windows=new HashSet<IntPtr>();
                foreach(var p in Process.GetProcessesByName(app)) using(p) {try{if(p.MainWindowHandle!=IntPtr.Zero)windows.Add(p.MainWindowHandle);} catch{}}
                if(windows.Count==1) foreach(IntPtr w in windows) {
                    if(IsIconic(w)) ShowWindowAsync(w,9);
                    if(SetForegroundWindow(w)) return;
                }
                Open(1);return;
            }
            Open(0);
        }
        protected override void ExitThreadCore() {
            clock.Stop();clock.Dispose();
            tray.Visible=false;tray.Dispose();
            if(flyout!=null)flyout.Dispose();
            if(Panel!=null)Panel.Dispose();
            foreach(var p in pets) p.Dispose();
            PetArt.Free();Astra.Close();dispatcher.Dispose();
            base.ExitThreadCore();
        }
    }
    internal static class Words {
        public static string ForState(string s) {
            switch(s){
                case "working":return "Piszę kod…";
                case "walking":return "Spacer";
                case "dragged":case "drag_left":case "drag_right":return "";
                case "thinking":return "Myślę…";
                case "attention":return "Potrzebuję Cię!";
                case "grateful":return "Dziękuję!";
                case "error":return "Ups…";
                case "done":return "Gotowe!";
                case "sleeping":return "Dobranoc…";
                case "surprised":return "Niespodzianka!";
                default:return "Cześć!";
            }
        }
    }
}
