using System;

namespace OpenPet
{
    internal static class QuietEvents
    {
        static Signal Hook(string name,string tool=""){
            return Signal.Parse("codex","{\"session_id\":\"A\",\"tool_name\":\""+tool+"\"}",ref name);
        }
        static string At(Feed f,double time,int agent=-1){
            f.Advance(time);
            var active=f.Pick(time,agent);
            return active==null?"":active.Shown(time);
        }
        internal static void Check(Action<bool,string> check){
            var prompt=Hook("UserPromptSubmit");
            var edit=Hook("PreToolUse","apply_patch");
            var end=Hook("PostToolUse","apply_patch");
            var stop=Hook("Stop");
            var idle=Hook("Interrupt");
            var startB=Signal.Direct("codex","thinking","B","");
            var doneB=Signal.Direct("codex","done","B","");
            var f=new Feed();
            check(!f.Accept(stop,0)&&!f.Accept(end,.5)&&At(f,2)=="","orphan events stay silent");
            string eventName="Stop";
            foreach(string text in new[]{"","{","{}","null"})
                check(Signal.Parse("antigravity",text,ref eventName)==null,"no phantom completion from invalid input");
            check(Signal.Parse("antigravity","{\"fullyIdle\":false}",ref eventName).State=="thinking","non-final Stop");

            // Version 0.1 observers send the same working token for every tool.
            foreach(string code in new[]{"0","2","3","4","5"}){
                f=new Feed();
                var legacy=Signal.Decode("codex|1234567890abcdef|working|"+code);
                f.Accept(legacy,0);
                check(At(f,1)=="thinking","legacy non-edit "+code);
            }
            foreach(string tool in new[]{"Bash","read","write_stdin","test","fetch","dispatch","get_credit","mcp__fs__read_file"}){
                f=new Feed();
                f.Accept(Hook("PreToolUse",tool),0);
                check(At(f,.1)==""&&At(f,.3)=="thinking","no laptop for "+tool);
            }
            foreach(string tool in new[]{"apply_patch","Write","MultiEdit","mcp__fs__edit_file","replace_file_content"}){
                f=new Feed();
                f.Accept(Hook("PreToolUse",tool),0);
                check(At(f,.2)==""&&At(f,.26)=="working","real edit "+tool);
                check(At(f,9)=="thinking","missing end cannot latch typing");
                f.Accept(Hook("PreToolUse",tool),10);
                check(At(f,10.05)=="thinking","a stale edit does not skip the next filter");
            }
            f=new Feed();
            f.Accept(prompt,0);
            f.Accept(edit,1);
            f.Accept(end,1.08);
            check(At(f,1.15)=="thinking"&&At(f,1.8)=="thinking","short tools do not flash");
            f.Accept(edit,2);
            f.Accept(edit,2.1);
            check(At(f,2.26)=="working","edit burst does not starve typing");
            f.Accept(Hook("PostToolUse","Read"),2.3);
            check(At(f,2.7)=="working","parallel read result");
            f.Accept(end,3);
            check(At(f,3.3)=="thinking","edit ended");
            f.Accept(stop,4);
            check(At(f,4.4)=="thinking"&&f.Turns==0&&f.Last.State!="done","no immediate success");
            f.Accept(edit,4.5);
            check(At(f,5)=="working"&&f.Turns==0,"continued turn cancels Stop");
            f.Accept(stop,6);
            f.Accept(idle,6.1);
            check(At(f,8)==""&&f.Turns==0,"interrupt cancels Stop");
            f.Accept(edit,9);
            f.Accept(idle,9.1);
            check(At(f,9.3)=="","short abandoned edit");
            f.Accept(prompt,10);
            f.Accept(stop,11);
            check(!f.Accept(stop,11.3)&&!f.Accept(end,11.5),"no duplicate completion or late result");
            check(f.Advance(12)&&At(f,12)=="done"&&f.Turns==1,"one settled success");
            check(!f.Advance(12.1)&&!f.Accept(stop,12.2)&&f.Turns==1,"notify only once");
            check(At(f,17)=="","success expires");
            f.Accept(prompt,18);
            f.Accept(stop,19);
            check(At(f,40)==""&&f.Turns==1,"no stale celebration on resume");

            f=new Feed();
            f.Accept(prompt,0);
            f.Accept(startB,1);
            f.Accept(doneB,1.5);
            check(At(f,3)=="thinking"&&f.Turns==0,"one session cannot celebrate over another");
            f.Accept(stop,4);
            f.Accept(startB,4.2);
            check(At(f,5)=="thinking"&&f.Turns==0,"new session cancels pending success");
            f.Accept(doneB,6);
            check(At(f,7)=="done"&&f.Turns==1,"last active session finishes");
            f.Accept(prompt,7.2);
            f.Accept(idle,7.3);
            check(At(f,7.5)=="","do not redisplay stale success");
            f=new Feed();
            f.Accept(prompt,0,true);
            f.Accept(Signal.Direct("claude","thinking","C",""),1,true);
            f.Accept(stop,2,true);
            check(At(f,3,0)=="done"&&At(f,3,1)=="thinking","independent team lanes");
            Console.WriteLine("Reaction timing, old hooks, overlaps, cancellations and team mode: OK");
        }
    }
}
