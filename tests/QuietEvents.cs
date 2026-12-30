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

            // A working signal is explicit tool activity, including older relays.
            foreach(string code in new[]{"0","2","3","4","5"}){
                f=new Feed();
                var legacy=Signal.Decode("codex|1234567890abcdef|working|"+code);
                f.Accept(legacy,0);
                check(At(f,1)=="working","legacy tool category "+code);
            }
            foreach(string tool in new[]{"Bash","read","write_stdin","test","fetch","dispatch","get_credit","mcp__fs__read_file"}){
                f=new Feed();
                f.Accept(Hook("PreToolUse",tool),0);
                check(At(f,.1)==""&&At(f,.3)=="working","tool on laptop: "+tool);
                f.Accept(Hook("PostToolUse",tool),.4);
                check(At(f,.8)=="thinking","tool end: "+tool);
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
            Harness(check);
            ClaudeTools(check);
            Console.WriteLine("Reaction timing, old hooks, overlaps, cancellations and team mode: OK");
        }
        static Signal ClaudeHook(string evt,string name="",string call=""){
            string data="{\"session_id\":\"sample\",\"hook_event_name\":\""+evt+
                "\",\"tool_name\":\""+name+"\",\"tool_use_id\":\""+call+"\"}";
            string eventName="";
            return Signal.Decode(Signal.Parse("claude",data,ref eventName).Encode());
        }
        static void ClaudeTools(Action<bool,string> check){
            foreach(string tool in new[]{"Bash","PowerShell","Edit","Read","Glob","Grep","mcp__demo__tool","Agent"}){
                var f=new Feed();
                f.Accept(ClaudeHook("UserPromptSubmit"),0);
                check(At(f,.4)=="thinking","Claude does not type on a prompt");
                f.Accept(ClaudeHook("PreToolUse",tool,"one"),1);
                f.Accept(ClaudeHook("PostToolUse",tool,"one"),1.012);
                check(At(f,1.02,1)=="working"&&At(f,1.02,3)=="","short Claude tool in the right lane: "+tool);
                check(At(f,1.74)=="working"&&At(f,1.76)=="thinking","Claude holds exactly three cels: "+tool);
            }
            var feed=new Feed();
            var read=ClaudeHook("PreToolUse","Read","first");
            var result=ClaudeHook("PostToolUse","Read","first");
            check(!feed.Accept(result,0),"orphan Claude result");
            feed.Accept(read,1);
            check(!feed.Accept(read,1.01),"duplicate Claude start");
            feed.Accept(ClaudeHook("PreToolUse","Read","second"),1.05);
            feed.Accept(ClaudeHook("PreToolUse","Bash","third"),1.1);
            feed.Accept(ClaudeHook("PostToolUse","Bash","third"),2);
            feed.Accept(result,3);
            check(!feed.Accept(result,4)&&At(feed,14)=="working","parallel Claude calls, including two reads");
            feed.Accept(ClaudeHook("PostToolUse","Read","second"),15);
            check(At(feed,15.3)=="thinking","last Claude result releases laptop");
            feed.Accept(read,16);
            feed.Accept(ClaudeHook("PermissionRequest","Read","first"),16.05);
            check(At(feed,16.1)=="attention","permission interrupts typing");
            feed.Accept(result,17);
            check(At(feed,17.1)=="working","successful tool after permission");
            feed.Accept(ClaudeHook("PreToolUse","AskUserQuestion","ask"),17.15);
            check(At(feed,17.2)=="attention","user questions do not type");
            feed.Accept(ClaudeHook("PostToolUse","AskUserQuestion","ask"),17.3);
            check(At(feed,17.4)!="working","answering is not a tool animation");
            feed.Accept(read,18);
            feed.Accept(ClaudeHook("PostToolUseFailure","Read","first"),18.02);
            check(At(feed,18.03)=="error","Claude tool error wins");
            feed.Accept(read,19);
            feed.Accept(ClaudeHook("Interrupt"),19.01);
            check(At(feed,19.1)==""&&!feed.Accept(result,19.2),"Claude cancellation wins");
            feed.Accept(ClaudeHook("PreToolUse","Bash"),20);
            feed.Accept(ClaudeHook("PostToolUse","Bash"),20.02);
            check(At(feed,20.05)=="working","legacy Claude relay without call ID");
            feed.Accept(ClaudeHook("Stop"),20.1);
            check(At(feed,20.5)=="working"&&At(feed,21.1)=="done"&&feed.Turns==1,"one settled Claude stop");
            feed.Accept(read,22);
            check(At(feed,212)=="thinking","missing result cannot latch typing forever");
        }
        static Signal Dsh(string state,string tool=""){
            return Signal.Direct("deepseek",state,"dsh-test",tool);
        }
        static void Harness(Action<bool,string> check){
            foreach(string tool in new[]{"bash","pwsh","read","write","mcp__test__search","unknown_plugin"}){
                var f=new Feed();
                f.Accept(Dsh("thinking"),0);
                check(At(f,.3)=="thinking","prompt only: no laptop");
                f.Accept(Signal.Decode(Dsh("working",tool).Encode()),1);
                check(At(f,1.01,3)=="working"&&At(f,1.01,0)=="","DeepSeek tool starts: "+tool);
                f.Accept(Dsh("tool_end"),1.04);
                f.Accept(Dsh("thinking"),1.06);
                check(At(f,1.7)=="working"&&At(f,1.8)=="thinking","short tools show a readable beat");
                f.Accept(Dsh("working",tool),2);
                check(At(f,22)=="working","long-running tool stays visible");
                f.Accept(Dsh("tool_end"),23);
                check(At(f,23.3)=="thinking","last result releases laptop");
                f.Accept(Dsh("done"),24);
                check(At(f,25)=="done"&&f.Turns==1,"one completion");
                check(!f.Accept(Dsh("tool_end"),25.1),"ignore stale result");
            }
            var feed=new Feed();
            feed.Accept(Dsh("working","command"),0);
            feed.Accept(Dsh("command_end"),.04);
            check(At(feed,.55)=="working"&&At(feed,.8)==""&&feed.Turns==0,"standalone command ends without confetti");
            check(!feed.Accept(Dsh("command_end"),1),"orphan command result");
            feed.Accept(Dsh("working","bash"),2);
            feed.Accept(Dsh("attention"),2.1);
            check(At(feed,2.1)=="attention","approval takes precedence");
            feed.Accept(Dsh("working"),2.2);
            check(At(feed,2.6)=="thinking","legacy denial is not a tool");
            feed.Accept(Dsh("working","bash"),3);
            feed.Accept(Dsh("idle"),3.01);
            check(At(feed,3.1)=="","cancellation clears a quick tool");
            feed.Accept(Dsh("working","bash"),4);
            feed.Accept(Dsh("error"),4.01);
            check(At(feed,4.1)=="error","error interrupts typing");
            feed.Accept(Dsh("working","bash"),5);
            check(At(feed,190)=="thinking","abandoned observer cannot latch typing");
        }
    }
}
