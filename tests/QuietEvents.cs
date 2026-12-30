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
            Google(check);
            CodexPermissionChecks(check);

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
            ClaudeBackground(check);
            Console.WriteLine("Reaction timing, old hooks, overlaps, cancellations and team mode: OK");
        }
        static void CodexPermissionChecks(Action<bool,string> check){
            var f=new Feed();
            var review=Signal.Decode(Hook("PermissionRequest","Bash").Encode());
            check(!new Options().CodexPermissionHints&&!f.Accept(review,0)&&At(f,10)=="","silent by default even if review takes time");
            f.Accept(Hook("UserPromptSubmit"),11);
            var tool=Hook("PreToolUse","Bash");
            f.Accept(tool,12);
            check(!f.Accept(review,12.1)&&At(f,13)=="working"&&f.Last==tool,"policy checks do not replace the laptop or panel");
            f.Accept(Hook("PostToolUse","Bash"),14);
            check(At(f,14.4)=="thinking","auto-review does not trigger a thank-you animation");
            f.Accept(Hook("PreToolUse","request_user_input_async"),15);
            check(At(f,16)=="attention"&&!f.Accept(review,16.1)&&At(f,17)=="attention","explicit user questions still trigger attention");
            f.Accept(Hook("Interrupt"),18);
            check(f.Accept(review,19,true,true)&&At(f,20)=="attention","manual approval hints can be enabled");
            f.DismissReviews(21);
            check(At(f,21)==""&&f.Last==null,"turning permission hints off dismisses an existing hint");
            check(Signal.Decode("claude|1234567890abcdef|review|0")==null,"Codex permission filter is isolated");
        }
        static Signal ClaudePayload(string evt,string fields){
            var signal=Signal.Parse("claude","{\"session_id\":\"render\","+fields+"}",ref evt);
            return Signal.Decode(signal.Encode());
        }
        static Signal GoogleHook(string evt,string fields){
            var signal=Signal.Parse("antigravity","{\"conversationId\":\"gem\","+fields+"}",ref evt);
            return Signal.Decode(signal.Encode());
        }
        static void Google(Action<bool,string> check){
            const string stop="\"terminationReason\":\"NO_TOOL_CALL\",\"fullyIdle\":";
            var start=GoogleHook("PreInvocation","\"invocationNum\":1");
            var busy=GoogleHook("Stop",stop+"false");
            var done=GoogleHook("Stop",stop+"true");
            var f=new Feed();
            f.Accept(start,0,true);
            f.Accept(done,1,true);
            f.Accept(busy,1.1,true);
            f.Accept(start,5,true);
            check(At(f,4000,2)=="working"&&f.Turns==0,"continued Antigravity work cancels a premature finish");
            f.Accept(done,4001,true);
            check(At(f,4001.5,2)=="working"&&At(f,4002,2)=="done"&&f.Turns==1,"fully idle root finishes once");
            foreach(string reason in new[]{"MAX_INVOCATIONS","MAX_FORCED_INVOCATIONS","MAX_TOKEN_BUDGET_EXCEEDED","ERROR"}){
                var limit=GoogleHook("Stop","\"terminationReason\":\""+reason+"\",\"fullyIdle\":true");
                check(limit.State=="error","no celebration for "+reason);
            }
            foreach(string fields in new[]{stop+"\"false\"","\"terminationReason\":\"NO_TOOL_CALL\"",
                stop+"true,\"rootConversationId\":\"other\"","\"terminationReason\":\"USER_CANCELED\",\"fullyIdle\":true",
                "\"terminationReason\":\"TERMINAL_CUSTOM_HOOK\",\"fullyIdle\":true"}){
                f=new Feed();f.Accept(start,0);f.Accept(GoogleHook("Stop",fields),1);
                check(At(f,3)==""&&f.Turns==0,"no celebration for partial, canceled or child stop");
            }
            const string a="\"toolCall\":{\"name\":\"read_file\",\"id\":\"a\"}";
            const string b="\"toolCall\":{\"name\":\"read_file\",\"id\":\"b\"}";
            f=new Feed();
            f.Accept(GoogleHook("PreToolUse",a),0);
            f.Accept(GoogleHook("PreToolUse",b),.05);
            f.Accept(GoogleHook("PostToolUse",a),.1);
            check(!f.Accept(GoogleHook("PostToolUse",a),.2)&&At(f,20)=="working","simultaneous Google reads stay paired by ID");
            f.Accept(GoogleHook("PostToolUse",b),21);
            check(At(f,21.5)=="thinking","last Google read releases laptop");
            Console.WriteLine("Antigravity parallel tool calls, background tasks and non-success stops: OK");
        }
        static void ClaudeBackground(Action<bool,string> check){
            const string job="{\"type\":\"shell\",\"status\":\"running\",\"id\":\"SECRET\"}";
            var start=Signal.Direct("claude","thinking","render","");
            var two=ClaudePayload("Stop","\"background_tasks\":["+job+","+job+"]");
            var one=ClaudePayload("Stop","\"background_tasks\":["+job+"]");
            var clear=ClaudePayload("Stop","\"background_tasks\":[],\"session_crons\":[{}]");
            var unknown=ClaudePayload("Stop","\"stop_hook_active\":false");
            var launch=ClaudePayload("PostToolUse","\"tool_name\":\"Bash\",\"tool_response\":{\"backgroundTaskId\":\"SECRET\"}");
            var end=ClaudePayload("PostToolUse","\"tool_name\":\"Bash\",\"tool_response\":{\"stdout\":\"SECRET\"}");
            check(launch.State=="background"&&!launch.Encode().Contains("SECRET")&&end.State=="tool_end","only a confirmed background launch counts");
            check(Signal.Decode("codex|1234567890abcdef|done|0|clear")==null&&
                Signal.Decode("claude|1234567890abcdef|working|0|clear")==null,"snapshot flag is only valid on Claude Stop");
            var f=new Feed();
            f.Accept(start,0,true);
            f.Accept(two,.5,true);
            check(!f.Advance(2)&&f.Turns==0&&At(f,2,1)=="working","a response is not a finished render");
            check(!f.Accept(end,4,true)&&At(f,310,1)=="working","late foreground result does not end a background job");
            f.Accept(one,312,true);
            check(!f.Accept(unknown,313,true)&&At(f,1300,1)=="working","one job remaining, even beyond normal task TTL");
            f.Accept(Signal.Direct("codex","thinking","work",""),1301,true);
            f.Accept(Signal.Direct("codex","done","work",""),1302,true);
            check(At(f,1303,0)=="done"&&At(f,1303,1)=="working"&&f.Turns==1,"Codex can finish independently");
            f.Accept(clear,1304,true);
            check(At(f,1304.5,1)=="working"&&At(f,1305,1)=="done"&&f.Turns==2,"only the last job finishes after settling");
            check(!f.Accept(clear,1306,true)&&!f.Advance(1308),"no double completion");

            f=new Feed();f.Accept(start,0);f.Accept(clear,1);f.Accept(one,1.3);
            check(!f.Advance(2)&&At(f,2)=="working"&&f.Turns==0,"a busy snapshot cancels queued confetti and sound");
            f.Accept(Signal.Direct("claude","attention","render",""),3);
            check(At(f,4)=="attention","permissions take priority during background work");
            f.Accept(start,5);
            check(!f.Accept(unknown,7)&&At(f,8)=="working","foreground updates preserve background evidence");
            f.Accept(Signal.Direct("claude","idle","render",""),9);
            check(At(f,10)==""&&!f.Accept(clear,11)&&f.Turns==0,"interrupt clears background without celebrating");
            f.Accept(launch,12);
            check(!f.Accept(unknown,13)&&At(f,14)=="working","missing registry cannot complete a launched job");
            f.Accept(Signal.Direct("claude","error","render",""),15);
            check(At(f,15)=="error"&&At(f,21)==""&&f.Turns==0,"stop failure clears a background task");
            f.Accept(one,22);
            check(At(f,22000)==""&&f.Turns==0,"abandoned job expires without confetti");
            f.Accept(start,22001);f.Accept(unknown,22002);
            check(At(f,22003)=="done"&&f.Turns==1,"legacy ordinary turns still complete");
            Console.WriteLine("Claude background job snapshots, silent expiry and final Stop: OK");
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
            var jobs=new Feed();
            var job=Signal.Decode(Signal.Direct("deepseek","background","job.render","").Encode());
            jobs.Accept(job,0,true);
            jobs.Accept(Dsh("thinking"),1,true);
            check(At(jobs,3,3)=="working"&&!jobs.Accept(Dsh("done"),4,true),"a new step cannot hide a background job or finish early");
            jobs.Accept(Dsh("attention"),6,true);
            check(At(jobs,7,3)=="attention","approval takes priority over background tasks");
            jobs.Accept(Dsh("working","mcp__plugin__foo"),8,true);
            check(jobs.Last.State=="working","approved unfamiliar tool is not a legacy denial");
            jobs.Accept(Dsh("idle"),10,true);
            check(At(jobs,3600,3)=="working"&&jobs.Turns==0,"long-running job survives across turns");
            jobs.Accept(Signal.Direct("deepseek","idle","job.render",""),3601,true);
            check(At(jobs,3602,3)==""&&jobs.Turns==0,"background settlement does not impersonate a completed response");
            jobs.Accept(Signal.Direct("deepseek","working","cmd.42.a","command"),3603,true);
            jobs.Accept(Dsh("thinking"),3604,true);
            check(At(jobs,3605,3)=="working"&&At(jobs,5000,3)=="working","long slash command remains visible over model steps");
            jobs.Accept(Signal.Direct("deepseek","command_end","cmd.42.a",""),5001,true);
            check(At(jobs,5002,3)==""&&jobs.Turns==0,"a standalone slash command always ends silently");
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
