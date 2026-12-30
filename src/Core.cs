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
                        if(older)MessageBox.Show("An older version of OpenPet is running. Right-click its tray icon, exit OpenPet, then start this version again.","OpenPet "+Application.ProductVersion);
                        else Bus.Send("open");
                    }
                    return 0;
                }
                Thread.CurrentThread.CurrentUICulture=System.Globalization.CultureInfo.GetCultureInfo("en-US");
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                try { using (var host=new Host(args.Length==0)) Application.Run(host); }
                catch(Exception e) { MessageBox.Show("OpenPet could not start.\n"+e.Message,"OpenPet",MessageBoxButtons.OK,MessageBoxIcon.Error); return 1;}
                finally { singleton.ReleaseMutex(); }
            }
            return 0;
        }
    }

    public sealed class Options
    {
        public int Character=0, Size=184, Monitor=0;
        internal static string[] DefaultCast(){return new[]{"astra6","claude5","gemini4","deepseek41"};}
        public string[] BuiltIns=DefaultCast();
        public string[] Packs=new string[4];
        public bool Headpats=true;
        public bool CodexPermissionHints=false;
        public int TeamVersion=1;
        public bool Party=true, Move=true, Sound=false, Through=false, Top=true, Eco=false;
        public double Home=0.82;
        public static string PathName {
            get {return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OpenPet","preferences.json");}
        }
        internal static Options ReadPreferences(string json){
            var serializer=new JavaScriptSerializer();
            var saved=serializer.Deserialize<Dictionary<string,object>>(json);
            var p=serializer.ConvertToType<Options>(saved);
            // The old fixed team was off by default. Only migrate recognized
            // stock profiles; leave custom assignments and packs untouched.
            if(!saved.ContainsKey("TeamVersion") &&
               (p.Packs==null||!Array.Exists(p.Packs,path=>!String.IsNullOrEmpty(path)))){
                string cast=String.Join(",",p.BuiltIns??new string[0]);
                if(cast=="astra6,claude5,gemini4,astra6"||cast=="astra6,claude5,gemini4,deepseek41"){
                    p.BuiltIns=DefaultCast();
                    p.Party=true;
                }
            }
            return p;
        }
        public static Options Load(){
            try {
                if(File.Exists(PathName)&&new FileInfo(PathName).Length<8192) {
                    var p=ReadPreferences(File.ReadAllText(PathName));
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
            } catch(Exception e) {MessageBox.Show("Could not save your settings:\n"+e.Message,"OpenPet");}
        }
        internal static string StartupCommand(string exe){return "\""+exe+"\" --tray";}
        public static bool AutoStart {
            get {
                try {using(var k=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
                    return k!=null && String.Equals(k.GetValue("OpenPet") as string,StartupCommand(Application.ExecutablePath),StringComparison.OrdinalIgnoreCase);} catch {return false;}
            }
            set {
                using(var k=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")) {
                    if(value) k.SetValue("OpenPet",StartupCommand(Application.ExecutablePath)); else k.DeleteValue("OpenPet",false);
                }
            }
        }
    }

    // A hook is evidence about one session, not a request to paint a frame.
    // The panel and the desktop read the same settled pose. Interruptions and
    // permission requests skip the settling delay.
    internal sealed class Activity
    {
        internal Signal Value, PendingStop;
        internal HashSet<string> OpenCalls;
        internal double Time, Until, Thanks, Since, FinishAt, TypingUntil, BackgroundUntil;
        internal string Previous="";
        internal bool ToolExpired(double now){
            // An outstanding shell command can outlast an editor call.
            return Value.State=="working"&&!Value.HarnessCommand&&now-Time>=(Value.ShowQuickTools||Value.Call!=null?180:8);
        }
        internal bool Running {
            get {
                string s=Value.State;
                return s=="thinking"||s=="working"||Value.Attention||s=="grateful"||s=="background";
            }
        }
        internal string Shown(double now){
            if(PendingStop!=null)return Previous;
            if(now<Thanks)return "grateful";
            if(now<TypingUntil)return "working";
            string state=Value.State;
            if(state=="review")return "attention";
            if(state=="background")return "working";
            if(now<BackgroundUntil&&(state=="thinking"||state=="working"||
                (state=="grateful"&&now-Time>=2.5)||(state=="attention"&&now-Time>=1800)))return "working";
            if(state=="thinking"||state=="working"){
                // Wake immediately on a Codex turn. Keep the debounce for
                // laptop transitions, including rapid tool/result pairs.
                if(Value.Agent=="codex"&&state=="thinking"&&Previous=="")return state;
                if(now-Since<.25)return Previous;
                if(ToolExpired(now))return "thinking";
            }
            return state;
        }
    }

    internal sealed class Feed
    {
        const double FinishDelay=.9;
        // A render can outlive a normal tool by hours. Expiry is a safety
        // net for a lost session, never evidence of a successful result.
        const double BackgroundLifetime=6*60*60;
        readonly Dictionary<string,Activity> sessions=new Dictionary<string,Activity>();
        public int Turns;
        internal Signal Last;
        public double LastAt;

        // A newly opened application must not inherit a previous session's
        // attention prompt, pending celebration or unfinished tool.
        internal void RetainAgents(int mask){
            var expired=new List<string>();
            foreach(var pair in sessions)
                if((mask&(1<<pair.Value.Value.AgentIndex))==0)expired.Add(pair.Key);
            foreach(string key in expired)sessions.Remove(key);
            if(Last!=null&&(mask&(1<<Last.AgentIndex))==0){Last=null;LastAt=0;}
        }

        // A single pet represents all agents; in team mode each one has its
        // own lane. Never replay a superseded celebration when a lane clears.
        bool BusyElsewhere(Activity current,Signal s,double now,bool team){
            foreach(var a in sessions.Values)
                if(a!=current&&a.Until>now&&a.Running&&a.PendingStop==null&&
                   (!team||a.Value.Agent==s.Agent))return true;
            return false;
        }
        void CancelFinishes(Signal s,double now,bool team){
            foreach(var a in sessions.Values)
                if((!team||a.Value.Agent==s.Agent)&&(a.PendingStop!=null||a.Value.State=="done")){
                    a.PendingStop=null;
                    a.Until=now;
                }
        }
        internal void DismissReviews(double now){
            foreach(var a in sessions.Values)
                if(a.Value.State=="review"&&a.PendingStop==null)a.Until=now;
            if(Last!=null&&Last.State=="review"){Last=null;LastAt=0;}
        }
        internal bool Accept(Signal s,double now,bool team=false,bool permissionHints=false) {
            // Ignore speculative Codex checks before touching pending states,
            // the panel, timers, notification sounds or previous tool calls.
            if(s.State=="review"&&!permissionHints)return false;
            string key=s.Agent+"."+s.Session;
            Activity old;
            if(sessions.TryGetValue(key,out old)&&old.Until<=now){
                sessions.Remove(key);old=null;
            }
            if(s.State=="idle"){
                if(!sessions.Remove(key))return false;
                Last=s;LastAt=now;return true;
            }
            if(s.State=="command_end"){
                // Standalone Harness slash commands have no enclosing turn.
                // Finish silently and never turn the result into a new task.
                if(s.Agent!="deepseek"||old==null||old.Value.State!="working"||old.PendingStop!=null)return false;
                old.Value=s;old.Until=Math.Max(now,old.TypingUntil);
                Last=s;LastAt=now;return true;
            }
            if(s.State=="done"){
                // Stray and duplicate Stop messages do not start a new turn.
                if(old==null||!old.Running||old.PendingStop!=null)return false;
                // Older Claude observers and unavailable registries have no
                // snapshot. Silence is not proof that a known job finished.
                if(old.BackgroundUntil>now&&!s.BackgroundCleared)return false;
                if(BusyElsewhere(old,s,now,team)){
                    sessions.Remove(key);
                    return false;
                }
                string hold=old.Shown(now);
                old.Previous=hold=="working"||hold=="thinking"?hold:"";
                old.BackgroundUntil=0;
                old.PendingStop=s;
                old.FinishAt=now+FinishDelay;
                old.Until=old.FinishAt+4.4;
                return true;
            }
            // Claude and Antigravity report a result per call, even for simultaneous reads
            // of the same kind. Harness already joins calls in its observer.
            var calls=old==null||old.PendingStop!=null||old.ToolExpired(now)?null:old.OpenCalls;
            bool afterPermission=false;
            if(s.State=="tool_end"){
                if(old==null||!old.Running||old.PendingStop!=null||old.Value.State=="background")return false;
                if(s.Call!=null && calls!=null){
                    if(!calls.Remove(s.Call)||calls.Count!=0)return false;
                    afterPermission=old.Value.State=="attention";
                }else if(s.Agent!="deepseek"&&old.Value.State=="working"&&s.Activity!=old.Value.Activity)return false;
            }
            if(s.State=="working"&&s.Call!=null){
                if(calls==null||calls.Count>=128)calls=new HashSet<string>();
                if(!calls.Add(s.Call))return false;
            }else if(s.State!="attention")calls=null;
            // A tool's category describes its caption, not whether it is work.
            // Harness v1 also sent nameless "working" for denied permissions.
            bool denied=s.Agent=="deepseek"&&s.State=="working"&&s.Activity=="0"&&
                old!=null&&old.Value.State=="attention";
            if(s.State=="tool_end"||denied)
                s=new Signal(s.Agent,s.Session,"thinking",s.Activity);

            string previous=old==null?"":old.Shown(now);
            if(previous!="thinking"&&previous!="working")previous="";
            bool same=old!=null&&old.PendingStop==null&&old.Value.State==s.State&&!old.ToolExpired(now);
            bool approved=!denied&&old!=null&&old.PendingStop==null&&old.Value.Attention;
            CancelFinishes(s,now,team);
            if(old==null&&sessions.Count>=96){
                string first=null;double age=double.MaxValue;
                foreach(var pair in sessions)
                    if(pair.Value.Time<age){age=pair.Value.Time;first=pair.Key;}
                if(first!=null)sessions.Remove(first);
            }
            bool back=s.State=="working"||s.State=="thinking";
            double grace=!back||old==null?0:approved?now+1.05:old.Thanks;
            double ttl=s.HarnessCommand?BackgroundLifetime:s.State=="error"?4.5:s.State=="review"?60:s.State=="attention"?1800:back?900:2.5;
            double background=s.State=="background"?now+BackgroundLifetime:
                old!=null&&(back||s.State=="attention"||s.State=="grateful")?old.BackgroundUntil:0;
            // A short call can start and finish between two desktop ticks.
            // Keep its three cels through the result, never through an error,
            // a cancellation or a request for input. Claude can report only
            // the result after a permission prompt, without another start.
            double typing=back&&old!=null?old.TypingUntil:0;
            if((s.ShowQuickTools&&s.State=="working")||afterPermission){
                typing=now+3.0/SpriteSet.Rate;
                if(s.Agent=="claude")grace=0;
            }
            sessions[key]=new Activity{Value=s,Time=now,Until=Math.Max(now+ttl,background),Thanks=grace,BackgroundUntil=background,
                Since=same?old.Since:now,Previous=previous,TypingUntil=typing,OpenCalls=calls};
            Last=s;LastAt=now;
            return true;
        }

        // Commit completion, the counter and the sound on the same UI tick.
        // An intervening event cancels the pending Stop instead of flashing it.
        internal bool Advance(double now){
            bool completed=false;
            foreach(var a in sessions.Values){
                if(a.PendingStop==null||now<a.FinishAt)continue;
                var stop=a.PendingStop;a.PendingStop=null;
                if(now>=a.Until)continue;
                a.Value=stop;a.Time=a.Since=a.FinishAt;a.Thanks=0;
                Last=stop;LastAt=a.Time;Turns++;completed=true;
            }
            return completed;
        }
        internal Activity Pick(double now,int agent){
            Activity best=null; int highest=-1;
            foreach(var a in sessions.Values){
                if(a.Until<=now||(agent>=0&&a.Value.AgentIndex!=agent)||a.Shown(now)=="")continue;
                // A step/start in one session must not hide a live Harness
                // job or slash command running on the same desktop companion.
                int p=a.Value.Attention?5:a.Value.State=="error"?4:a.Value.State=="done"?1:
                    a.Value.HarnessCommand||a.Value.State=="background"?3:2;
                if(p>highest||(p==highest&&best.Time<a.Time)){best=a;highest=p;}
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
        internal readonly double?[] LastEventAt=new double?[Signal.Agents.Length];
        internal bool Hidden;
        internal Icon Logo;
        internal string PipeError="";
        public string DemoState="";
        public double DemoUntil;
        internal PanelWindow Panel;
        readonly Control dispatcher;
        internal bool Interactive {get{return dispatcher!=null;}}
        double previous, nextUpdate, nextScan, soundAt;
        int running;
        internal int PetCount {get{return pets.Count;}}
        internal bool IsRunning(int slot){return slot>=0&&(running&(1<<slot))!=0;}
        internal DesktopPet PetFor(int slot){return pets.Find(p=>p.Assigned==slot);}
        internal bool Quiet;
        ContextMenuStrip flyout;
        internal Host(Options settings) {Opt=settings;}  // noninteractive test fixture, no tray or user settings
        internal Host(bool open) {
            Opt=Options.Load();PetArt.Load(Opt);
            dispatcher=new Control();var h=dispatcher.Handle;
            Logo=Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application;
            tray=new NotifyIcon{Icon=Logo,Visible=true,Text="OpenPet  •  Right-click for options"};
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
        int showcaseIndex=-1,demoSlot=-1;
        readonly string[] showcase={"walking","thinking","working","dragged","attention","grateful","done","error","sleeping","surprised"};
        internal bool Previewing(int slot,double now){
            return now<DemoUntil&&(!Opt.Party||demoSlot==slot);
        }
        internal void CancelDemo(){showcaseIndex=-1;DemoUntil=0;demoSlot=-1;}
        internal void Trip(int slot=-1){
            CancelDemo();
            if(Opt.Party&&slot>=0&&!IsRunning(slot)){
                Demo("climbing",slot);return;
            }
            if(Hidden)ShowPets(true);
            foreach(var p in pets)if(slot<0||!Opt.Party||p.Assigned==slot)p.Body.StartTrip(Now);
        }
        internal void Showcase(int slot=-1){
            if(Showing){CancelDemo();return;}
            Demo(showcase[0],slot);
            showcaseIndex=0;
            DemoUntil=Now+2.6;
        }
        internal bool Showing{get{return showcaseIndex>=0;}}
        internal void Demo(string state,int slot=-1){
            showcaseIndex=-1;
            demoSlot=slot<0?Opt.Character:slot;
            DemoState=state; DemoUntil=Now+(state=="done"?3.8:4.7);
            if(!Opt.Party&&Hidden)ShowPets(true);
            if(Panel!=null) Panel.Invalidate();
        }
        internal void Receive(Signal s) {
            if(s.State=="open"){if(Hidden)ShowPets(true);Open(0);return;}
            double now=Now;
            // A tool can run before the first scheduled scan after launch.
            // A delayed hook by itself must never resurrect a closed agent.
            if(Opt.Party&&!IsRunning(s.AgentIndex)){
                if(Interactive)RefreshRunning(now);
                if(!IsRunning(s.AgentIndex))return;
            }
            // A valid relay message proves delivery even when the animation
            // filter ignores it (e.g. a Stop after OpenPet was restarted).
            LastEventAt[s.AgentIndex]=now;
            if(!Events.Accept(s,now,Opt.Party,Opt.CodexPermissionHints))return;
            if(!Opt.Party||demoSlot==s.AgentIndex)CancelDemo();
            if(s.Attention||s.State=="error")Notify(s.Attention?"attention":s.State,now);
            if(Panel!=null&&Panel.Visible)Panel.Invalidate();
        }
        void Notify(string state,double now){
            if(!Opt.Sound||Quiet||now<=soundAt)return;
            soundAt=now+1;
            if(state=="attention")SystemSounds.Exclamation.Play();else SystemSounds.Asterisk.Play();
        }
        internal void Change(bool rearrange) {
            if(Interactive)Opt.Save();
            if(rearrange) ResetPets();else foreach(var p in pets) p.Apply();
            if(Panel!=null) Panel.Invalidate();
        }
        internal void ClearPets(){
            foreach(var pet in pets)pet.Dispose();
            pets.Clear();
        }
        void AddPet(int slot){
            var pet=new DesktopPet(this,slot<0?Opt.Character:slot,slot);
            pets.Add(pet);
            if(Interactive&&!Hidden){
                pet.Show();
                clock.Interval=30;
            }
        }
        internal void ResetPets() {
            CancelDemo();
            ClearPets();
            if(!Opt.Party){running=0;AddPet(-1);return;}
            int mask=Interactive?RunningApps.Snapshot():running;
            SyncRunning(mask<0?running:mask);
            nextScan=Now+1;
        }
        void RefreshRunning(double now){
            nextScan=now+1;
            int mask=RunningApps.Snapshot();
            if(mask>=0&&mask!=running)SyncRunning(mask);
        }
        // Reconcile by agent, not by position in the list. A client opening or
        // exiting must not reset a survivor's drag, location or animation.
        internal void SyncRunning(int mask){
            if(!Opt.Party||mask<0)return;
            running=mask;
            for(int i=0;i<LastEventAt.Length;i++)if(!IsRunning(i))LastEventAt[i]=null;
            Events.RetainAgents(mask);
            for(int i=pets.Count-1;i>=0;i--){
                var pet=pets[i];
                if(IsRunning(pet.Assigned))continue;
                if(pet.Assigned==demoSlot)CancelDemo();
                pets.RemoveAt(i);
                pet.Dispose();
            }
            for(int slot=0;slot<Signal.Agents.Length;slot++)
                if(IsRunning(slot)&&PetFor(slot)==null)AddPet(slot);
            if(Panel!=null&&Panel.Visible)Panel.Invalidate();
        }
        internal string PoseFor(int slot,double now,out Activity active){
            active=Quiet?null:Events.Pick(now,slot);
            if(Previewing(slot,now))return DemoState;
            if(active==null)return "";
            string state=active.Shown(now);
            return state=="attention"&&now-active.Time>30?"attention_urgent":state;
        }
        void Step(object sender,EventArgs args){
            double now=Now,delta=Math.Min(.09,Math.Max(0,now-previous)); previous=now;
            if(Opt.Party&&now>=nextScan)RefreshRunning(now);
            if(Events.Advance(now))Notify("done",now);
            if(showcaseIndex>=0&&now>=DemoUntil){
                if(++showcaseIndex>=showcase.Length)showcaseIndex=-1;
                else { DemoState=showcase[showcaseIndex];DemoUntil=now+(DemoState=="done"?3.7:DemoState=="grateful"?1.5:2.45); }
            }
            int period=128;
            if(!Hidden) {
                foreach(var p in pets) {
                    Activity a;
                    string state=PoseFor(p.Assigned,now,out a);
                    p.Frame(now,delta,state,a);
                    period=Math.Min(period,p.Period);
                }
            }
            if(Opt.Eco) period=Math.Max(period,67);
            if(Hidden) period=200;
            if(pets.Count==0&&!Showing) period=1000;
            if(clock.Interval!=period)clock.Interval=period;
            if(now>=nextUpdate) {
                nextUpdate=now+1;
                tray.Text=Hidden?"OpenPet  ·  Hidden":Quiet?"OpenPet  ·  Paused":
                    Opt.Party&&pets.Count==0?"OpenPet  ·  Waiting for apps":"OpenPet";
                if(Panel!=null && Panel.Visible) Panel.Invalidate();
            }
        }
        internal void ShowPets(bool show){
            Hidden=!show;
            if(Interactive)foreach(var p in pets)if(show)p.Show();else p.Hide();
            if(Panel!=null)Panel.Invalidate();
        }
        internal void ChooseBuiltIn(int slot,int id){
            CancelDemo();
            PetArt.Select(Opt,slot,id);
            Change(false);if(!Opt.Party)ShowPets(true);
        }
        internal void Choose(int n) {CancelDemo();Opt.Character=n;Opt.Party=false;Change(true);ShowPets(true);}
        internal void Menu(){
            if(flyout!=null) flyout.Dispose();
            var m=flyout=new ContextMenuStrip {Font=new Font("Segoe UI",10f),ShowImageMargin=false, ShowCheckMargin=true};
            Action<string,Action,bool> item=(s,a,check)=>m.Items.Add(new ToolStripMenuItem(s,null,(o,e)=>a()){Checked=check});
            item("Open panel",()=>Open(0),false);
            item("Connect agents…",()=>Open(1),false);
            m.Items.Add(new ToolStripSeparator());
            for(int i=0;i<PetArt.Names.Length;i++){int n=i;item((Opt.Party?"Solo: ":"")+Signal.Titles[n]+"   ·   "+PetArt.Names[n].Replace("&","&&"),()=>Choose(n),!Opt.Party && n==Opt.Character);}
            item("Team mode",()=>{Opt.Party=!Opt.Party;Change(true);ShowPets(true);},Opt.Party);
            m.Items.Add(new ToolStripSeparator());
            item("Roam and climb",()=>{Opt.Move=!Opt.Move;Change(false);},Opt.Move);
            item("Climb and hang",()=>Trip(),false);
            item("Click through pets",()=>{Opt.Through=!Opt.Through;Change(false);},Opt.Through);
            item("Pause reactions",()=>Quiet=!Quiet,Quiet);
            item(Hidden?"Show pets":"Hide pets",()=>ShowPets(Hidden),false);
            item("Bring pets here",()=>{Opt.Monitor=Array.IndexOf(Screen.AllScreens,Screen.FromPoint(Cursor.Position));Opt.Home=.75;Change(true);ShowPets(true);},false);
            m.Items.Add(new ToolStripSeparator());item("Exit OpenPet",()=>ExitThread(),false);
            m.Show(Cursor.Position);
        }

        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr hwnd,int cmd);
        internal void PetClick(Activity active) {
            // Never send keys or responses. A unique visible client window is the only focus target.
            if(active!=null) {
                IntPtr w;
                if(RunningApps.Scan(active.Value.AgentIndex,out w)>=0 && w!=IntPtr.Zero){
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
            ClearPets();
            PetArt.Free();dispatcher.Dispose();
            base.ExitThreadCore();
        }
    }
}
