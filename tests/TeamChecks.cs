using System;
using System.Web.Script.Serialization;

namespace OpenPet
{
    // Synthetic process snapshots, real Host, Feed, sprite and form lifecycle.
    // The test host has no tray, writes no preferences and never shows windows.
    internal static class TeamChecks
    {
        static int Apps(params string[] names){
            int mask=0;
            foreach(string name in names){
                int slot=RunningApps.Slot(name);
                if(slot>=0)mask|=1<<slot;
            }
            return mask;
        }
        static string Pose(Host host,int slot){
            Activity active;
            return host.PoseFor(slot,host.Now,out active);
        }
        static void CodexWake(Host h,Action<bool,string> check){
            h.SyncRunning(Apps("codex","Claude"));
            var pet=h.PetFor(0);
            pet.Body.Mode="sleeping";
            pet.DrawAt(h.Now,"");
            check(pet.CurrentArt=="sleeping"&&!h.LastEventAt[0].HasValue,"opening Codex alone is not model activity");

            string evt="PreModelRequest";
            const string request="{\"session_id\":\"A\",\"turn_id\":\"one\",\"model\":\"test\"";
            foreach(string extra in new[]{",\"kind\":\"background_compaction\"",",\"agent_id\":\"child\""})
                check(Signal.Parse("codex",request+extra+"}",ref evt)==null,"no wake for unrelated attempts");
            check(Signal.Parse("claude",request+"}",ref evt)==null,"Codex-only hook");
            var start=Signal.Parse("codex",request+"}",ref evt);
            h.Receive(Signal.Decode(start.Encode()));
            Activity active;
            double now=h.Now;
            string pose=h.PoseFor(0,now,out active);
            pet.Frame(now,.03,pose,active);
            check(h.LastEventAt[0].HasValue&&pet.CurrentArt=="thinking"&&pet.Body.Mode=="idle","model request wakes Astra on the first frame");
            check(Pose(h,1)=="","model attempt does not wake Claude");
            var review=Signal.Direct("codex","review","A","Bash");
            h.Receive(review);
            check(Pose(h,0)=="thinking"&&h.Events.Last.State=="thinking","automatic permission checks leave Astra thinking");
            h.Opt.CodexPermissionHints=true;
            h.Receive(review);
            check(Pose(h,0)=="attention","optional review hints reach Astra");
            h.Opt.CodexPermissionHints=false;
            h.SyncRunning(0);
            check(!h.LastEventAt[0].HasValue&&h.Events.Last==null,"closing Codex resets delivery status and pose");

            var feed=new Feed();
            feed.Accept(start,0);
            feed.Accept(Signal.Direct("codex","done","A",""),899);
            evt="PreModelRequest";
            feed.Accept(Signal.Parse("codex",request+",\"kind\":\"sampling\",\"attempt_number\":2}",ref evt),899.5);
            check(!feed.Advance(901)&&feed.Pick(901,0).Shown(901)=="thinking","retry refreshes a turn without confetti");
            evt="PostModelRequest";
            check(Signal.Parse("codex",request+",\"status\":\"completed\"}",ref evt)==null,"a completed request does not complete a turn");
            feed.Accept(Signal.Direct("codex","idle","A",""),902);
            check(feed.Pick(902,0)==null&&feed.Turns==0,"interrupt clears resumed thinking");
        }
        internal static void Check(Action<bool,string> check){
            check(new Options().Party&&Options.ReadPreferences("{}").Party,"automatic team is the default");
            check(Options.StartupCommand(@"C:\My Apps\OpenPet.exe")=="\"C:\\My Apps\\OpenPet.exe\" --tray","silent sign-in with a spaced path");
            const string stock="{\"Party\":false,\"Character\":1,\"Size\":320,\"BuiltIns\":[\"astra6\",\"claude5\",\"gemini4\",\"astra6\"]}";
            var old=Options.ReadPreferences(stock);
            check(old.Party&&old.Character==1&&old.Size==320&&old.BuiltIns[3]=="deepseek41","upgrade legacy stock team");
            var json=new JavaScriptSerializer();
            old.Party=false;
            old.BuiltIns[3]="astra6";
            var saved=Options.ReadPreferences(json.Serialize(old));
            check(!saved.Party&&saved.BuiltIns[3]=="astra6","save a deliberate solo choice and reassignment");
            var custom=Options.ReadPreferences(stock.Replace("claude5","gemini4"));
            check(custom.BuiltIns[1]=="gemini4"&&custom.BuiltIns[3]=="astra6","custom assignment is not a factory preset");
            var packed=Options.ReadPreferences(stock.Replace("{","{\"Packs\":[null,null,null,\"my-pack.json\"],"));
            check(packed.Packs[3]=="my-pack.json"&&packed.BuiltIns[3]=="astra6","pack and its fallback are preserved");
            check(Apps("codex-command-runner","codex-windows-sandbox-service","node.exe","dsh-cua-windows","OpenPet","claude-updater","Antigravity Helper")==0,"helpers are not apps");
            check(Apps("codex.exe","CLAUDE","Antigravity","DeepSeek Harness")==15,"installed desktop names");
            check(Apps("codex","claude-code","agy","DSH.exe")==15,"native executable aliases");
            int dsh=Apps("DeepSeek Harness.exe","DeepSeek Harness","dsh");
            int claude=Apps("Claude","claude.exe","Claude Code");
            check(dsh==8&&claude==2,"multiple processes collapse into one agent");

            var opt=new Options{Top=false,Move=false};
            PetArt.Load(opt);
            using(var h=new Host(opt)){
                try{
                    h.ResetPets();
                    check(h.PetCount==0&&h.Panel==null,"no startup pet or panel in the waiting state");
                    CodexWake(h,check);
                    h.Receive(Signal.Direct("deepseek","working","gone","bash"));
                    check(h.PetCount==0&&h.Events.Last==null,"a late hook cannot spawn a pet");
                    h.Demo("working",3);
                    check(Pose(h,3)=="working"&&Pose(h,1)==""&&h.PetCount==0,"offline preview stays in panel");
                    h.CancelDemo();
                    h.SyncRunning(dsh);
                    var first=h.PetFor(3);
                    check(h.PetCount==1&&first!=null&&PetArt.Character(3) is DeepSeek,"Harness only");
                    first.Body.X=491;
                    h.SyncRunning(dsh);
                    h.SyncRunning(-1);
                    check(h.PetCount==1&&first==h.PetFor(3),"unchanged and unavailable scans keep the pet");
                    h.SyncRunning(dsh|claude);
                    var second=h.PetFor(1);
                    check(h.PetCount==2&&second!=null&&PetArt.Character(1) is Claude,"Claude joins Harness");
                    check(first==h.PetFor(3)&&first.Body.X==491,"joining never moves a survivor");
                    h.Receive(Signal.Direct("deepseek","working","d","bash"));
                    check(h.LastEventAt[3].HasValue&&!h.LastEventAt[1].HasValue,"only the reporting app shows a delivery timestamp");
                    h.Receive(Signal.Direct("claude","attention","c",""));
                    check(Pose(h,3)=="working"&&Pose(h,1)=="attention","simultaneous events stay in their own lanes");
                    h.Demo("sleeping",1);
                    h.Receive(Signal.Direct("deepseek","working","d","read"));
                    check(Pose(h,3)=="working"&&Pose(h,1)=="sleeping","a preview is local and an unrelated tool cannot cancel it");
                    h.Receive(Signal.Direct("claude","error","c",""));
                    check(Pose(h,1)=="error"&&Pose(h,3)=="working","own signal ends own preview");
                    h.Receive(Signal.Direct("deepseek","done","d",""));
                    h.SyncRunning(claude);
                    check(!h.LastEventAt[3].HasValue&&h.LastEventAt[1].HasValue,"closing one app preserves its sibling's status");
                    check(first.IsDisposed&&h.PetCount==1&&h.PetFor(1)==second,"remove only the departed app");
                    check(!h.Events.Advance(h.Now+1)&&h.Events.Turns==0,"closed app cannot celebrate");
                    h.ShowPets(false);
                    h.SyncRunning(dsh|claude);
                    check(h.Hidden&&h.PetCount==2&&h.PetFor(3)!=first&&Pose(h,3)=="","hidden relaunch starts with a clean feed");
                    h.ShowPets(true);
                    h.SyncRunning(0);
                    check(h.PetCount==0&&second.IsDisposed&&h.Events.Last==null,"back to tray with no agents");
                    for(int mask=0;mask<=15;mask++){
                        h.SyncRunning(mask);
                        int count=0;
                        for(int i=0;i<4;i++){
                            bool open=(mask&(1<<i))!=0;
                            if(open)count++;
                            check((h.PetFor(i)!=null)==open,"profile "+i+" for mask "+mask);
                        }
                        check(h.PetCount==count,"one pet per open app");
                    }
                    h.Choose(2);
                    h.SyncRunning(0);
                    check(!opt.Party&&h.PetCount==1&&h.PetFor(-1)!=null,"solo stays visible without apps");
                    h.Receive(Signal.Direct("claude","working","solo","Read"));
                    check(Pose(h,-1)=="working","solo reacts to any agent");
                    opt.Party=true;h.ResetPets();
                    check(h.PetCount==0&&h.Events.Last==null,"return to automatic team from solo");
                }finally{h.ClearPets();PetArt.Free();}
            }
            Console.WriteLine("Automatic team: 16 app combinations, process changes, isolated reactions and startup defaults: OK");
        }
    }
}
