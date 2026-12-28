using System;
using System.Collections.Generic;
using System.Drawing;

namespace OpenPet
{
    internal static class QuietMotion
    {
        internal static void Check(Action<bool,string> assert){
            // An hour of deterministic free roaming, sampling every frame so
            // even a single stray reaction registers in the set.
            var motion=new Motion(184,new Rectangle(0,0,1440,900),.5,0,17);
            var seen=new HashSet<string>();
            for(int i=1;i<=3600*20;i++){
                motion.Tick(i*.05,.05,"",true);
                seen.Add(motion.Mode);
            }
            foreach(string reaction in new[]{"working","done","surprised","thinking","attention","attention_urgent","grateful","error"})
                assert(!seen.Contains(reaction),"no automatic "+reaction+" while roaming");
            foreach(string behavior in new[]{"walking","sitting","sleeping"})
                assert(seen.Contains(behavior),"free roaming still includes "+behavior);

            // The test host has no tray, agent listener or desktop pets.
            // Never show the panel or run a real-time message loop.
            using(var host=new Host(new Options()))
            using(var panel=new PanelWindow(host)){
                foreach(string state in new[]{"working","done"}){
                    panel.SwitchTab(0);
                    host.Demo(state);
                    assert(host.DemoState==state&&host.DemoUntil>host.Now,"manual preview: "+state);
                    panel.SwitchTab(2);
                    assert(host.DemoUntil<=host.Now&&!host.Showing,"leaving Characters ends "+state);
                }
                panel.SwitchTab(0);
                host.Showcase();
                assert(host.Showing&&host.DemoUntil>host.Now,"explicit animation showcase");
                panel.SwitchTab(2);
                assert(!host.Showing&&host.DemoUntil<=host.Now,"leaving Characters ends showcase");
            }
            Console.WriteLine("Autonomous roaming and preview cancellation: OK");
        }
    }
}
