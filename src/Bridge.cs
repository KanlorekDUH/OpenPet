using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Diagnostics;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using System.Text;
using System.Web.Script.Serialization;

namespace OpenPet
{
    // Only bounded IDs and enums cross this boundary. No prompts, args, outputs, paths or model responses.
    internal sealed class Signal
    {
        internal readonly string Agent, Session, State, Activity, Call;
        internal readonly bool BackgroundCleared;
        internal bool ShowQuickTools { get { return Agent=="deepseek"||Agent=="claude"; } }
        internal readonly long Stamp;
        internal static readonly string[] Agents = { "codex", "claude", "antigravity", "deepseek" };
        internal static readonly string[] Titles = { "Codex", "Claude Code", "Antigravity", "DeepSeek Harness" };
        internal static readonly string[] States = { "idle","thinking","working","attention","grateful","done","error","surprised","tool_end","command_end","background","review" };
        internal bool Attention {get{return State=="attention"||State=="review";}}
        internal static readonly string[] Work = { "Working", "Writing code", "Reading files", "Searching", "Running a command", "Running tests", "Using a tool", "Running a slash command" };
        internal bool HarnessCommand { get {return Agent=="deepseek"&&State=="working"&&Activity=="7";} }
        internal int AgentIndex { get { return Array.IndexOf(Agents,Agent); } }
        internal string Title { get { return AgentIndex < 0 ? "OpenPet" : Titles[AgentIndex]; } }
        internal string Caption
        {
            get {
                switch (State) {
                    case "thinking": return "Thinking";
                    case "background": return "Working in the background";
                    case "working": return Work[int.Parse(Activity)];
                    case "attention": return "Needs your input";
                    case "review": return "Checking permissions";
                    case "grateful": return "Input received";
                    case "done": return "Done";
                    case "error": return "Error";
                    case "surprised": return "Surprise";
                    default: return "Idle";
                }
            }
        }
        internal Signal(string agent,string id,string state,string activity,string call=null,bool backgroundCleared=false) {
            Agent=agent; Session=id; State=state; Activity=activity; Call=call; Stamp=Stopwatch.GetTimestamp();
            BackgroundCleared=backgroundCleared;
        }
        internal string Encode() { return Agent+"|"+Session+"|"+State+"|"+Activity+(BackgroundCleared?"|clear":Call==null?"":"|"+Call); }
        static bool ValidTag(string tag){
            if(tag.Length!=16)return false;
            foreach(char c in tag)if(!Uri.IsHexDigit(c))return false;
            return true;
        }
        internal static Signal Decode(string text) {
            if (text=="open") return new Signal("ui","","open","0");
            var a=text.Split('|');
            // Older observers send four fields. Claude and Antigravity can append an opaque
            // tool token OR confirmation that its job registry was empty.
            if (a.Length!=4 && a.Length!=5) return null;
            if (Array.IndexOf(Agents,a[0])<0 || Array.IndexOf(States,a[2])<0 || !ValidTag(a[1]) ||
                a[3].Length!=1 || a[3][0]<'0' || a[3][0]-'0'>=Work.Length) return null;
            bool paired=a[0]=="claude"||a[0]=="antigravity";
            if(a[2]=="review"&&a[0]!="codex")return null;
            if(a[2]=="background"&&!paired&&a[0]!="deepseek")return null;
            if(a.Length==5&&paired&&a[2]=="done"&&a[4]=="clear")
                return new Signal(a[0],a[1],a[2],a[3],null,true);
            if (a.Length==5 && (!paired || (a[2]!="working"&&a[2]!="tool_end") || !ValidTag(a[4]))) return null;
            return new Signal(a[0],a[1],a[2],a[3],a.Length==5?a[4]:null);
        }
        static string Tag(string id) {
            // Non-persistent correlation token; no session identifier is sent to the desktop.
            unchecked { ulong x=14695981039346656037UL;
                foreach(char c in id) x=(x^c)*1099511628211UL;
                return x.ToString("x16");
            }
        }
        static string Tool(string name) {
            string s=name.ToLowerInvariant();
            if(s.Contains("test")) return "5";
            // A tool name is not a command line. In particular write_stdin
            // polls a shell, and neither "credit" nor "dispatch" edits a file.
            int sep=s.LastIndexOf("__",StringComparison.Ordinal);
            if(sep>=0)s=s.Substring(sep+2);
            switch(s){
                case "edit":case "write":case "multiedit":case "notebookedit":
                case "apply_patch":case "applypatch":case "patch":case "patch_file":
                case "edit_file":case "editfile":case "edit_notebook":case "create_file":
                case "write_file":case "writefile":case "write_to_file":case "write_to_notebook":
                case "replace":case "str_replace":case "replace_file_content":
                case "multi_replace_file_content":case "replace_in_file":return "1";
                case "write_stdin":case "run":case "cmd":case "run_process":return "4";
            }
            if(s.Contains("read")||s.Contains("view")||s.Contains("list")||s.Contains("open_file")) return "2";
            if(s.Contains("search")||s.Contains("fetch")||s.Contains("grep")||s.Contains("find")||s.Contains("browse")) return "3";
            if(s.Contains("exec")||s.Contains("shell")||s.Contains("pwsh")||s.Contains("bash")||s.Contains("command")||s.Contains("terminal")) return "4";
            return "0";
        }
        static string Field(IDictionary<string,object> d,params string[] keys) {
            object obj;
            if (d!=null) foreach(string k in keys)
                if (d.TryGetValue(k,out obj) && obj is string && ((string)obj).Length!=0) return (string)obj;
            return "";
        }
        internal static Signal Direct(string a,string state,string id,string tool) {
            if (Array.IndexOf(Agents,a)<0 || Array.IndexOf(States,state)<0 || (state=="background"&&a=="codex")||
                (state=="review"&&a!="codex")) return null;
            string category=Tool(tool);
            if(a=="deepseek"&&state=="working"){
                // The old relay used an empty name to signal a denial. An
                // approved plugin with an unfamiliar name is still real work.
                if(category=="0"&&tool.Length!=0)category="6";
                if(tool=="command"&&id.StartsWith("cmd.",StringComparison.Ordinal))category="7";
            }
            return new Signal(a,Tag(id),state,category);
        }
        internal static Signal Parse(string agent,string json,ref string evt) {
            var js = new JavaScriptSerializer {MaxJsonLength=4194304, RecursionLimit=70};
            IDictionary<string,object> data = null;
            if(!string.IsNullOrWhiteSpace(json)) {
                try { data=js.DeserializeObject(json) as IDictionary<string,object>; } catch(Exception) { return null; }
            }
            if(data==null||data.Count==0)return null;
            if(evt=="") evt=Field(data,"hook_event_name","hookEventName","event");
            string sess=Field(data,"session_id","sessionId","conversationId");
            string name=Field(data,"tool_name","toolName");
            object call;
            string googleCall="";
            if(data.TryGetValue("toolCall",out call)){
                var googleTool=call as IDictionary<string,object>;
                name=Field(googleTool,"name");
                googleCall=Field(googleTool,"id");
            }
            string state;
            switch(evt) {
                case "PreModelRequest":
                    // A main-thread attempt (including a retry) is fresh evidence
                    // of work even if OpenPet missed the original prompt. Child
                    // requests share the session and must not mask a permission
                    // prompt. Background compaction can run outside a turn.
                    if(agent!="codex"||sess.Length==0||Field(data,"agent_id","agentId").Length!=0||
                       Field(data,"kind")=="background_compaction")return null;
                    state="thinking";break;
                case "UserPromptSubmit": case "PreInvocation": case "PreCompact": state="thinking"; break;
                case "PreToolUse":
                    var t=name.ToLowerInvariant();
                    if(t.Length==0)return null;
                    state=t=="ask_user"||t=="ask_user_question"||t=="ask_question"||t=="askuserquestion"||t=="request_user_input"||t=="request_user_input_async"||t=="exitplanmode" ? "attention":"working"; break;
                case "PostToolUse":
                    data.TryGetValue("tool_response",out call);
                    state=Field(data,"error").Length>0 || IsFailure(call)?"error":"tool_end";
                    if(agent=="claude"&&state=="tool_end"&&LaunchedJob(name,call))state="background";
                    break;
                case "PermissionRequest":
                    // This Codex hook runs BEFORE a decision. A policy or an
                    // automatic reviewer may resolve it with no visible prompt.
                    state=agent=="codex"?"review":"attention";break;
                case "Elicitation": state="attention";break;
                case "Notification": if (Field(data,"notification_type")!="permission_prompt") return null; state="attention";break;
                case "ElicitationResult": state=Field(data,"action")=="cancel"?"idle":"grateful";break;
                case "PostToolUseFailure": case "StopFailure": state="error";break;
                case "Stop":
                    string reason=Field(data,"terminationReason");
                    if(agent=="antigravity"){
                        // The end of an invocation isn't necessarily the end of
                        // the root conversation or its asynchronous commands.
                        string root=Field(data,"rootConversationId");
                        if((root!=""&&root!=sess)||reason=="USER_CANCELED"||reason=="TERMINAL_CUSTOM_HOOK")state="idle";
                        else if(reason=="ERROR"||reason.StartsWith("MAX_",StringComparison.Ordinal)||Field(data,"error").Length>0)state="error";
                        else if(!data.TryGetValue("fullyIdle",out call)||!(call is bool))state="idle";
                        else if(!(bool)call)state="background";
                        else if(reason=="NO_TOOL_CALL"||reason=="TERMINAL_STEP_TYPE"||reason=="INJECTED_RESPONSE"||reason=="")
                            return new Signal(agent,Tag(sess),"done","0",null,true);
                        else state="idle";
                    }
                    else if(reason=="USER_CANCELED") state="idle";
                    else if(reason=="ERROR"||Field(data,"error").Length>0) state="error";
                    else if(data!=null && data.TryGetValue("fullyIdle",out call) && false.Equals(call)) state="thinking";
                    else if(agent=="claude" && data.TryGetValue("background_tasks",out call) && call is System.Collections.IList){
                        // Stop ends a response, not necessarily the work. The
                        // registry lists in-flight tasks, unlike session_crons.
                        // Only a busy/clear bit leaves this process.
                        if(((System.Collections.IList)call).Count==0)
                            return new Signal(agent,Tag(sess),"done","0",null,true);
                        state="background";
                    }
                    else state="done";
                    break;
                case "SessionEnd": case "Interrupt": state="idle";break;
                default: return null;
            }
            if((agent=="claude"||agent=="antigravity")&&(state=="working"||state=="tool_end")){
                string use=agent=="antigravity"?googleCall:Field(data,"tool_use_id","toolUseId");
                if(use.Length>0)return new Signal(agent,Tag(sess),state,Tool(name),Tag(use));
            }
            return Direct(agent,state,sess,name);
        }
        static bool LaunchedJob(string name,object response){
            var result=response as IDictionary<string,object>;
            // A request to run in the background is not proof of a launch.
            // Only use the tool's structured result, never stdout or a prompt.
            switch(name.ToLowerInvariant()){
                case "bash":case "powershell":case "monitor":
                    return Field(result,"backgroundTaskId","background_task_id").Length>0;
                case "agent":case "task":
                    string status=Field(result,"status");
                    return status=="async_launched"||status=="remote_launched";
                default:return false;
            }
        }
        static bool IsFailure(object response) {
            var o=response as IDictionary<string,object>; object b;
            return o!=null && ((o.TryGetValue("is_error",out b)&&true.Equals(b)) || (o.TryGetValue("success",out b)&&false.Equals(b)));
        }
    }

    internal static class Bus
    {
        static string Channel(){
            Guid probe;
            string channel="OpenPet.v1."+WindowsIdentity.GetCurrent().User.Value+"."+Process.GetCurrentProcess().SessionId;
            return Guid.TryParse(Environment.GetEnvironmentVariable("OPENPET_TEST_CHANNEL"),out probe) ? channel+".qa."+probe.ToString("N") : channel;
        }
        internal static readonly string Name=Channel();
        internal static bool Send(string data) {
            try {
                using(var pipe=new NamedPipeClientStream(".",Name,PipeDirection.Out,PipeOptions.None,TokenImpersonationLevel.Identification)) {
                    pipe.Connect(200);
                    byte[] b=Encoding.ASCII.GetBytes(data);
                    pipe.Write(b,0,b.Length);
                }
                return true;
            } catch(Exception) {return false;}
        }
        internal static void Listen(Action<Signal> receive,Action<string> failed) {
            Thread thread = new Thread(delegate() {
                try {
                    var security=new PipeSecurity();
                    security.SetAccessRuleProtection(true,false);
                    security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid,null),PipeAccessRights.FullControl,AccessControlType.Deny));
                    security.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User,PipeAccessRights.FullControl,AccessControlType.Allow));
                    using (var pipe=new NamedPipeServerStream(Name, PipeDirection.In,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous,1024,1024,security)) {
                        byte[] buf = new byte[128];
                        while(true) {
                            pipe.WaitForConnection();
                            try {
                                int pos=0;
                                while(pos<buf.Length) {
                                    IAsyncResult pending=pipe.BeginRead(buf,pos,buf.Length-pos,null,null);
                                    using (var ev=pending.AsyncWaitHandle) {
                                        if(!ev.WaitOne(900)) break;
                                        int n=pipe.EndRead(pending);
                                        if(n==0) break;
                                        pos+=n;
                                    }
                                }
                                Signal msg=Signal.Decode(Encoding.ASCII.GetString(buf,0,pos));
                                if(msg!=null) receive(msg);
                            } catch(IOException) {} finally {pipe.Disconnect();}
                        }
                    }
                } catch(Exception e) {failed(e.Message);}
            });
            thread.IsBackground=true; thread.Name="OpenPet local events"; thread.Start();
        }
        internal static int Command(string[] args) {
            if(args.Length<2) return 2;
            if(args[0]=="--event") {
                if(args.Length<3) return 2;
                Signal ev=Signal.Direct(args[1],args[2],args.Length>3?args[3]:"",args.Length>4?args[4]:"");
                return ev==null?2:Send(ev.Encode())?0:3;
            }
            if(args[0]!="--hook" || Array.IndexOf(Signal.Agents,args[1])<0) return 2;
            string agent=args[1], evt=args.Length>2?args[2]:"";
            try {
                StringBuilder body=new StringBuilder(); char[] block=new char[4096];
                using(var input = new StreamReader(Console.OpenStandardInput(),Encoding.UTF8,true)) {
                    int n; while((n=input.Read(block,0,block.Length))>0) {
                        if(body.Length+n<=4194304) body.Append(block,0,n);
                    }
                }
                Signal s=Signal.Parse(agent,body.ToString(),ref evt);
                if(s!=null) Send(s.Encode());
            } catch(Exception) { /* Observers must not break a tool. */ }
            if(agent=="antigravity") {
                try {
                    byte[] json=Encoding.ASCII.GetBytes(evt=="Stop"?"{\"decision\":\"stop\"}\n":"{}\n");
                    using(Stream output=Console.OpenStandardOutput()) {output.Write(json,0,json.Length);output.Flush();}
                } catch(Exception) {}
            }
            return 0;
        }
    }
}
