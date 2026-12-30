using System;
using System.ComponentModel;
using System.Diagnostics;

namespace OpenPet
{
    // Bits use Signal.Agents order, never the character or the window index.
    // Count minimized clients and native CLI processes. Do not look at titles,
    // command lines, prompts, files, or generic node.exe processes.
    internal static class RunningApps
    {
        internal static int Slot(string name){
            if(String.IsNullOrEmpty(name))return -1;
            if(name.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))
                name=name.Substring(0,name.Length-4);
            switch(name.ToLowerInvariant()){
                case "codex":return 0;
                case "claude":case "claude code":case "claude-code":return 1;
                case "antigravity":case "antigravity ide":case "agy":return 2;
                case "deepseek harness":case "deepseek-harness":case "dsh":return 3;
                default:return -1;
            }
        }

        // A failed snapshot is not the same thing as closing all four apps.
        // When looking for a focus target, only return a unique window.
        internal static int Scan(int focusSlot,out IntPtr window){
            int mask=0;
            window=IntPtr.Zero;
            bool ambiguous=false;
            try{
                int session;
                using(var current=Process.GetCurrentProcess())session=current.SessionId;
                foreach(var process in Process.GetProcesses())using(process){
                    try{
                        int slot=Slot(process.ProcessName);
                        if(slot<0||process.SessionId!=session)continue;
                        mask|=1<<slot;
                        if(slot!=focusSlot)continue;
                        IntPtr next=process.MainWindowHandle;
                        if(next==IntPtr.Zero)continue;
                        if(window!=IntPtr.Zero&&next!=window)ambiguous=true;
                        window=next;
                    }catch(InvalidOperationException){} // Process exited during enumeration.
                    catch(Win32Exception){}
                }
            }catch(InvalidOperationException){return -1;}
            catch(Win32Exception){return -1;}
            if(ambiguous)window=IntPtr.Zero;
            return mask;
        }
        internal static int Snapshot(){
            IntPtr unused;
            return Scan(-1,out unused);
        }
    }
}
