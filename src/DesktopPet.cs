using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.ComponentModel;
using System.Windows.Forms;

namespace OpenPet
{
    // One retained, premultiplied 32-bit DIB per companion. Zero-alpha pixels pass mouse input through.
    internal sealed class Glass: IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] struct Bmi {
            internal uint size; internal int width,height;internal ushort planes,bits;
            internal uint compression,image;internal int x,y;internal uint used,important;
        }
        [StructLayout(LayoutKind.Sequential, Pack=1)] struct Blend {public byte op,flags,alpha,format;}
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
        [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref Bmi info, uint usage, out IntPtr bits, IntPtr section,uint offset);
        [DllImport("user32.dll",SetLastError=true)] static extern bool UpdateLayeredWindow(IntPtr wnd,IntPtr dst,ref Point at,ref Size sz,IntPtr src,ref Point origin,int key,ref Blend blend,int flags);
        IntPtr dc,dib,before,mem;Bitmap bmp; public Graphics G; Size size;
        int[] sample;
        public Glass(int width,int height) {
            dc=CreateCompatibleDC(IntPtr.Zero);
            var info=new Bmi {size=40,width=width,height=-height,planes=1,bits=32};
            dib=CreateDIBSection(dc,ref info,0,out mem,IntPtr.Zero,0);
            if(dc==IntPtr.Zero||dib==IntPtr.Zero||mem==IntPtr.Zero){Dispose();throw new Win32Exception();}
            before=SelectObject(dc,dib);
            bmp=new Bitmap(width,height,width*4,PixelFormat.Format32bppPArgb,mem);
            G=Graphics.FromImage(bmp); size=bmp.Size;
            sample=new int[width*height];
            G.SmoothingMode=SmoothingMode.AntiAlias;G.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
        }
        internal int LastError;
        internal Bitmap Snapshot(){G.Flush();return (Bitmap)bmp.Clone();}
        // Inspect only the actual rendered sprite (never the desktop, particles, or shadow).
        // Contact is measured after all DPI scaling, at the edge of a visible pixel.
        internal int Edge(string edge,int gap,int side){
            G.Flush();
            int w=size.Width,h=size.Height;
            if(edge=="bottom"||edge=="top"){
                bool bottom=edge=="bottom";
                int first=bottom?h-1:gap-1;
                int dir=bottom?-1:1;
                for(int y=first;y>=0&&y<h;y+=dir){
                    Marshal.Copy(IntPtr.Add(mem,4*y*w),sample,0,w);
                    for(int i=0;i<w;i++)if(sample[i]<0)return y+(bottom?1:0);
                }
                return bottom?h:gap;
            }
            int n=(int)(side*.39);
            Marshal.Copy(IntPtr.Add(mem,4*gap*w),sample,0,w*n);
            bool left=edge=="left";
            int limit=left?w:-1;
            for(int y=0;y<n;y++){
                int row=y*w;
                if(left){
                    for(int i=0;i<limit;i++)if(sample[row+i]<0){limit=i;break;}
                }else{
                    for(int i=w-1;i>limit;i--)if(sample[row+i]<0){limit=i;break;}
                }
            }
            return left?limit:limit+1;
        }
        public void Present(IntPtr handle,int x,int y){
            G.Flush(); var src=new Point(0,0);var at=new Point(x,y);var mix=new Blend {alpha=255,format=1};
            LastError=UpdateLayeredWindow(handle,IntPtr.Zero,ref at,ref size,dc,ref src,0,ref mix,2)?0:Marshal.GetLastWin32Error();
        }
        public void Dispose(){
            if(G!=null) G.Dispose(); if(bmp!=null)bmp.Dispose();
            if(before!=IntPtr.Zero)SelectObject(dc,before);
            if(dib!=IntPtr.Zero) DeleteObject(dib);
            if(dc!=IntPtr.Zero)DeleteDC(dc);
            G=null;bmp=null;dc=dib=before=IntPtr.Zero;
        }
    }

    internal sealed class DesktopPet:Form
    {
        readonly Host host;
        readonly int who, side, w, h, gap;
        public readonly int Assigned;
        public int Period=32;
        internal readonly Motion Body;
        readonly Glass screen;
        readonly Font bubble;
        readonly double scale;
        Activity focus;
        Rectangle zone{get{return Body.Zone;}}
        double x{get{return Body.X;}}
        double nextZone,artAt,downAt;
        internal int LayerError {get{return screen.LastError;}}
        internal Point Origin{get;private set;}
        internal int PixelSide{get{return side;}}
        internal int HeaderHeight{get{return gap;}}
        int PreviewLift{get{return (int)Math.Min(side*.6,Math.Max(0,zone.Height-side-gap));}}
        internal Bitmap Snapshot(){return screen.Snapshot();}
        bool held,ignore;
        Point anchor;
        string art="";
        internal string CurrentArt {get{return art;}}
        internal DesktopPet(Host owner,int character,int assigned){
            host=owner;who=character;Assigned=assigned;

            FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;
            StartPosition=FormStartPosition.Manual;
            AutoScaleMode=AutoScaleMode.None;
            using(var g=Graphics.FromHwnd(IntPtr.Zero))scale=Math.Min(2,Math.Max(1,g.DpiX/96.0));
            side=(int)Math.Round(host.Opt.Size*scale);
            w=Math.Max(side,(int)(316*scale));gap=(int)(54*scale);h=side+gap;
            bubble=new Font("Segoe UI", (float)(12.5*scale), FontStyle.Bold,GraphicsUnit.Pixel);
            screen=new Glass(w,h);
            double pos=assigned<0?host.Opt.Home:(assigned+.5)/PetArt.Names.Length;
            Body=new Motion(side,WorkingArea(),pos,host.Now,Environment.TickCount^who*33019);
            Bounds=new Rectangle((int)x-w/2,(int)Body.Y-h,w,h);
            Apply();
        }
        Rectangle WorkingArea() {
            Screen[] screens=Screen.AllScreens;
            return screens[Math.Max(0,Math.Min(screens.Length-1,host.Opt.Monitor))].WorkingArea;
        }
        static double Clamp(double x,double min,double max){return Motion.Clamp(x,min,max);}
        public void Apply(){
            TopMost=host.Opt.Top;
            if(ignore!=host.Opt.Through){ignore=host.Opt.Through;if(IsHandleCreated) RecreateHandle();}
            Cursor=Cursors.Hand;
        }
        protected override bool ShowWithoutActivation {get{return true;}}
        protected override CreateParams CreateParams{
            get{var p=base.CreateParams;p.ExStyle|=0x80000|0x80|0x08000000;if(ignore)p.ExStyle|=0x20;return p;}
        }
        protected override void OnPaintBackground(PaintEventArgs e){}
        protected override void OnPaint(PaintEventArgs e){}
        protected override void Dispose(bool disposing){
            if(disposing) { if(screen!=null)screen.Dispose();if(bubble!=null)bubble.Dispose(); }
            base.Dispose(disposing);
        }
        internal void Frame(double now,double dt,string state,string label,Activity active) {
            focus=active;
            if(held) {
                if((Control.MouseButtons&MouseButtons.Left)==0)Drop(Capture&&Body.Dragging);
                else Track(Cursor.Position,now);
            }
            if(!held && now>=nextZone){Body.Zone=WorkingArea();nextZone=now+3;}
            if(!held){
                if(Astra.Carried(art)&&String.IsNullOrEmpty(state))Body.EndPickupPreview(now,PreviewLift);
                Body.Tick(now,dt,state,host.Opt.Move);
            }
            DrawAt(now,state,label);
            screen.Present(Handle,Origin.X,Origin.Y);
        }
        internal void DrawAt(double now,string state,string label){
            bool drag=Body.Dragging;
            bool moving=drag||Body.Attached||Body.Airborne||Body.Recovering;
            bool reacting=!moving&&!String.IsNullOrEmpty(state);
            string show=reacting?state:Body.Mode;
            if(show!=art){artAt=now;art=show;}
            double t=Body.Recovering?now-Body.LandedAt:now-artAt;
            if(art=="idle"||art=="sleeping")t+=who*1.44;
            Period=drag||Body.Airborne?16:Body.Attached||art=="walking"?29:art=="sleeping"?95:48;
            var g=screen.G;
            g.ResetTransform();g.Clear(Color.Transparent);
            g.TranslateTransform((w-side)/2f,gap);
            g.ScaleTransform(side/320f,side/320f);
            var save=g.Save();
            float angle=(float)(drag?Body.Angle:Astra.Carried(art)?13*Math.Sin(5*t)*Math.Exp(-.5*t):0);
            PetArt.Draw(g,who,art,t,Body.Left,angle);
            g.Restore(save);
            int px=(int)Math.Round(x-w*.5),py=(int)Math.Round(Body.Y-gap-305*side/320.0);
            bool ground=!drag&&!Body.Attached&&!Body.Airborne&&!Astra.Carried(art);
            if(drag){
                px=(int)Math.Round(Body.X-(w-side)*.5-Astra.PinX*side/320.0);
                py=(int)Math.Round(Body.Y-gap-Astra.PinY*side/320.0);
            }else if(Astra.Carried(art)){
                py-=PreviewLift;
            }else if(art=="ceiling"){
                py=zone.Top-screen.Edge("top",gap,side);
            }else if(art=="climbing"){
                px=Body.Left?zone.Left-screen.Edge("left",gap,side):zone.Right-screen.Edge("right",gap,side);
            }else if(ground){
                int bounce=(int)Math.Round(Astra.Hop(art,t)*side/320.0);
                py=zone.Bottom-screen.Edge("bottom",gap,side)-bounce;
            }
            Origin=new Point(px,py);
            if(ground){
                // Keep the ground shadow above the taskbar, not below the shoes.
                float floorY=(zone.Bottom-py-gap)*320f/side;
                using(var b=new SolidBrush(Color.FromArgb(32,16,19,34)))g.FillEllipse(b,84,floorY-7,152,6);
                if(Body.Recovering&&t>=0&&t<.4){
                    Period=Math.Min(Period,24);
                    float at=160+(float)(Body.LandedX-px-w*.5)*320/side;
                    LandingDust(g,at,floorY,(float)t,Body.Impact);
                }
            }
            Sparks(g,art,t,who);
            g.ResetTransform();
            if(host.Opt.Bubbles&&py>=zone.Top-6&&!moving&&!Astra.Carried(art)){
                if(reacting) Bubble(g,label,art);
                else if(Assigned>=0)Bubble(g,Signal.Titles[Assigned],art);
            }
        }
        void Bubble(Graphics g,string label,string state){
            float bw=Math.Min(w-8,g.MeasureString(label,bubble).Width+(int)(32*scale));
            float height=(float)(29*scale),left=(w-bw)/2f,top=gap-height-(float)(7*scale);
            if(state=="working"&&PetArt.Slots[who]==null)top+=side*.199f;
            float dx=(float)Clamp(x,zone.Left+bw/2+4,zone.Right-bw/2-4)-(float)x;
            left=(float)Clamp(left+dx,4,w-bw-4);
            var r=new RectangleF(left,top,bw,height);
            var tag=state=="attention"?Palette.Gold:state=="error"?Palette.Peach:Palette.Mint;
            using (var b=new SolidBrush(Color.FromArgb(245,25,26,40)))using(var p=new Pen(Color.FromArgb(178,tag),(float)scale))
            using (var path=Palette.Round(r,height/2)){
                g.FillPath(b,path);g.DrawPath(p,path);
                float mid=left+bw/2f;
                g.FillPolygon(b,new[]{new PointF(mid-6,top+height-2),new PointF(mid+6,top+height-2),new PointF(mid,top+height+6)});
                using(var ink=new SolidBrush(tag))g.FillEllipse(ink,left+(float)(9*scale),top+height*.4f,height*.2f,height*.2f);
                r.X+=(float)(6*scale);
                using(var f=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap,Trimming=StringTrimming.EllipsisCharacter})
                    g.DrawString(label,bubble,Brushes.White,r,f);
            }
        }
        void LandingDust(Graphics g,float at,float floor,float age,float impact){
            // Small, slightly mismatched arcs in screen space: the dust stays where she landed.
            for(int i=0;i<(impact>.55f?6:4);i++){
                int pair=i/2,dir=i%2==0?-1:1;
                float t=age/(.29f+.04f*pair+(dir>0?.025f:0));
                if(t>=1)continue;
                float spread=(.52f+.48f*impact)*(2-t)*t;
                // In the impact cels her boots extend to screen left, her
                // supporting hand to screen right. Spray just outside them.
                float origin=dir<0?88:48+21*Math.Min(1,age*10);
                float dx=origin+pair*3+(pair==0?20:pair==1?15:38)*spread;
                float rise=(pair==0?8:pair==1?18:12)+dir*(pair==1?2:-1);
                float dy=(dir<0?5:12)+rise*(.5f+.5f*impact)*4*t*(1-t);
                float radius=Math.Max(310f/side,2.4f-.35f*pair)*(1-.35f*t);
                int alpha=(int)((112+76*impact)*(1-t*t)*(1-.35f*t));
                Palette.Dot(g,Color.FromArgb(alpha,pair==1?Palette.Lilac:Palette.Ink),at+dir*dx,floor-dy,radius);
            }
        }
        internal static void Sparks(Graphics g,string s,double time,int who) {
            if(s=="done"||s=="surprised"){
                for(int i=0;i<32;i++){
                    double progress=(time*.53+i*.287)%1;
                    float x=17+(i*83%280)+(float)Math.Sin(time*4+i)*9;
                    float yy=(float)(10+progress*258);
                    if(x>95 && x<225 && yy>57)continue;
                    float dir=(float)Math.Sin(i+time*5);
                    using(var pen=new Pen(Color.FromArgb((int)(255*(1-progress*.78)),Palette.Accents[(i+who)%4]),5))
                        g.DrawLine(pen,x,yy,x+dir*6,yy+(float)Math.Cos(i+time*5)*8);
                }
            } else if(s=="thinking") {
                for(int i=0;i<3;i++){
                    float a=8+(float)Math.Sin(time*5-i*1.32)*3;
                    using(var b=new SolidBrush(Palette.Mint))g.FillEllipse(b,232+i*17-a/2,36-i*4-a/2,a,a);
                }
            } else if(s=="attention"||s=="attention_urgent"||s=="error") {
                float y=35+(float)Math.Sin(time*7)*4;
                using(var b=new SolidBrush(s=="error"?Palette.Peach:Palette.Gold)) {
                    g.FillEllipse(b,244,y-22,44,44);
                    using(var p=new Pen(Palette.Bg,5)){p.StartCap=p.EndCap=LineCap.Round;g.DrawLine(p,266,y-10,266,y+1);g.DrawLine(p,266,y+9,266,y+9.5f);}
                }
            } else if(s=="sleeping") {
                for(int i=0;i<3;i++){
                    float r=(float)((time*.4+i/3.0)%1),x=225+39*r,y=112-85*r,l=10+12*r;
                    using(var p=new Pen(Color.FromArgb(220-(int)(130*r),Palette.Lilac),4))g.DrawLines(p,new[]{new PointF(x,y),new PointF(x+l,y),new PointF(x,y+l),new PointF(x+l,y+l)});
                }
            } else if(s=="grateful"){
                using(var path=new GraphicsPath())using(var b=new SolidBrush(Palette.Peach)) {
                    float y=50+(float)Math.Sin(time*5)*5;
                    path.AddBezier(255,y,227,y-27,223,y+10,255,y+23);path.AddBezier(255,y+23,287,y+10,283,y-27,255,y);g.FillPath(b,path);
                }
            }
        }
        protected override void OnMouseDown(MouseEventArgs e){
            base.OnMouseDown(e);
            if(e.Button!=MouseButtons.Left)return;
            anchor=Cursor.Position;downAt=host.Now;
            held=true;Capture=true;Period=16;
        }
        void Track(Point p,double t){
            if(!Body.Dragging){
                if(Math.Abs(p.X-anchor.X)+Math.Abs(p.Y-anchor.Y)<5&&t-downAt<.28)return;
                host.CancelDemo();
                Body.Grab(anchor,downAt);
                Cursor=Cursors.SizeAll;
            }
            Body.Pull(p,t);
        }
        protected override void OnMouseMove(MouseEventArgs e){
            base.OnMouseMove(e);
            if(held)Track(Cursor.Position,host.Now);
        }
        protected override void OnMouseCaptureChanged(EventArgs e) {
            base.OnMouseCaptureChanged(e); if(held&&!Capture)Drop(false);
        }
        protected override void OnMouseUp(MouseEventArgs e){
            base.OnMouseUp(e);
            if(e.Button==MouseButtons.Right)host.Menu();
            if(e.Button==MouseButtons.Left&&held)Drop(true);
        }
        void Drop(bool clicked) {
            if(!held)return;
            var p=Cursor.Position;
            if(clicked)Track(p,host.Now);
            held=false;Capture=false;Cursor=Cursors.Hand;
            if(!Body.Dragging){if(clicked)host.PetClick(focus);return;}
            var monitor=Screen.FromPoint(p);
            int i=Array.IndexOf(Screen.AllScreens,monitor);
            if(i>=0&&Assigned<0&&clicked)host.Opt.Monitor=i;
            Body.Zone=WorkingArea();
            Body.Release(p,host.Now,host.Opt.Move,clicked);
            if(Assigned<0&&clicked){host.Opt.Home=Body.Home;host.Opt.Save();}
        }
    }
}
