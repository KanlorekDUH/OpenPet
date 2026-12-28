using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Reflection;

namespace OpenPet
{
    // One whole cel every 100 ms. The animator never resamples separate body parts,
    // alters the print on the shirt, bends the drawing, or blends different poses.
    internal static class Astra
    {
        const int W=384,H=512;
        static readonly string[] Sheets={"Astra","AstraMotion","AstraGrip","AstraKeys","AstraIdle","AstraCheer","AstraWalk","AstraWall","AstraCarry","AstraLand"};
        static readonly Cel[] Art=new Cel[Sheets.Length*8];
        internal const float PinX=160, PinY=83;
        internal const int Rate=10;
        sealed class Cel {
            internal Bitmap Sprite;
            internal int First=W,Last,Top=H,Bottom;
            internal Cel(Bitmap atlas,int tile,int[] pixels,bool landing){
                var r=new Rectangle(tile%4*W,tile/4*H,W,H);
                // In the last column the standing cel's hair starts above the grid line.
                if(landing&&tile==3)r.Height-=8;
                if(landing&&tile==7)r.Y-=8;
                Sprite=new Bitmap(W,H,PixelFormat.Format32bppPArgb);
                using(var g=Graphics.FromImage(Sprite)){
                    g.CompositingMode=CompositingMode.SourceCopy;
                    g.DrawImage(atlas,new Rectangle(0,0,W,r.Height),r,GraphicsUnit.Pixel);
                }
                var data=Sprite.LockBits(new Rectangle(0,0,W,H),ImageLockMode.ReadWrite,PixelFormat.Format32bppPArgb);
                try {
                    Marshal.Copy(data.Scan0,pixels,0,pixels.Length);
                    for(int i=0;i<pixels.Length;i++){
                        uint alpha=(uint)pixels[i]>>24;
                        if(alpha<20)pixels[i]=0; // transparent gutter must not catch the mouse
                        if(alpha<128)continue;
                        int y=i/W,x=i%W;
                        if(x<First)First=x;if(x>Last)Last=x;
                        if(y<Top)Top=y;if(y>Bottom)Bottom=y;
                    }
                    Marshal.Copy(pixels,0,data.Scan0,pixels.Length);
                } finally {Sprite.UnlockBits(data);}
            }
        }
        internal static void Init(){
            if(Art[Art.Length-1]!=null)return;
            var scratch=new int[W*H];
            for(int j=0;j<Sheets.Length;j++) {
                using(var data=Assembly.GetExecutingAssembly().GetManifestResourceStream(Sheets[j]+".png"))
                using(var img=new Bitmap(data)) {
                    if(img.Width!=W*4||img.Height!=H*2)throw new InvalidDataException("Astra: nieprawidłowy arkusz "+Sheets[j]);
                    for(int i=0;i<8;i++)Art[i+8*j]=new Cel(img,i,scratch,Sheets[j]=="AstraLand");
                }
            }
        }
        internal static void Close(){foreach(var a in Art)if(a!=null)a.Sprite.Dispose();Array.Clear(Art,0,Art.Length);}
        internal static string Bounds(int id){Cel a=Art[id];return a.First+","+a.Top+" .. "+a.Last+","+a.Bottom;}
        static readonly int[] Keys={0,1,2,3,5,6,7,0,1,5,2,3,4,0,1,2,3,5,6,7,0,1,2,3,5,6,7,5};
        static readonly int[] Wave={0,1,2,2,3,2,1,0,0,1,2,3,2,1};
        static readonly int[] Win={0,0,1,2,2,2,3,3,1,0};
        static readonly int[] Step={0,1,1,2,3,3};
        static readonly int[] Climb={0,0,1,1,2,2,3,3};
        // Both hands -> one -> both -> the other. The leading arm depends on travel.
        static readonly int[] Traverse={0,1,1,1,2,3,3,3};
        static readonly int[] Palm={196,195,195,196};
        static readonly int[] WaveCenter={214,214,214,196};
        static readonly int[] SmileCenter={214,214,194,196};
        static readonly int[] IdleCenter={209,177,177,177,209,177,178,178};
        static readonly int[] WalkCenter={195,195,195,195,191,191,191,191};
        // The burst has finished before she starts to tuck her legs in.
        static readonly int[] Landing={0,1,1,2,2,3,4,5,6,7,7};
        static readonly int[] LandCenter={199,196,192,190,201,196,194,184};
        internal static double LandingDuration{get{return Landing.Length/(double)Rate;}}
        static readonly float[] Jump={0,0,4,13,20,20,13,4,0,0};
        static int CarryFrame(int tick){
            // Fold the arms just once. Hold the sidelong look, blink and glance back.
            if(tick<4)return 64;
            if(tick<7)return 65+tick-4;
            int hold=(tick-7)%52;
            if(hold==13)return 69;
            if(hold==14)return 70;
            return hold>=15&&hold<26?71:68;
        }
        internal static int FrameId(string state,double seconds,bool left){
            int tick=(int)(Math.Max(0,seconds)*Rate+.000001);
            switch(state){
                case "idle":
                    int blink=tick%42;
                    if(tick%190>=175)return 15;
                    return blink==22?33:blink==23?34:blink==24?33:blink>=25&&blink<36?35:32;
                case "thinking":
                    int look=tick%33;
                    return look<9?36:look<14?37:look<16?38:look<27?39:37;
                case "working":return 24+Keys[tick%Keys.Length];
                case "attention":case "attention_urgent":return 40+Wave[tick%Wave.Length];
                case "grateful":return 14;
                case "done":case "surprised":return tick<30?44+Win[tick%10]:15;
                case "error":return 5;
                case "walking":return (left?48:52)+Step[tick%Step.Length];
                case "climbing":return (left?56:60)+Climb[tick%Climb.Length];
                case "ceiling":return 20+Traverse[(left?8-tick%8:tick)%8];
                case "sleeping":case "sitting":return 7;
                case "land_flop":return 72+Landing[Math.Min(tick,Landing.Length-1)];
                case "dragged":case "drag_left":case "drag_right":
                    return CarryFrame(tick);
                case "jumping":case "falling":return 13;
                case "land_good":case "land_hard":return 32;
                default:return 32;
            }
        }
        internal static bool Carried(string state){return state=="dragged"||state=="drag_left"||state=="drag_right";}
        internal static float Hop(string state,double t){
            return (state=="done"||state=="surprised")&&t<3?Jump[(int)(t*10+.000001)%10]:0;
        }
        internal static void Draw(Graphics g,string state,double t,bool left,float swing=0){
            Init();
            int id=FrameId(state,t,left);
            var frame=Art[id];
            int center=(frame.First+frame.Last)/2;
            float scale=.58f;
            if(id>=24&&id<32){scale=.464f; center=196;}
            if(id>=32&&id<40)center=IdleCenter[id-32];
            if(id>=40&&id<44)center=WaveCenter[id-40];
            if(id>=44&&id<48)center=SmileCenter[id-44];
            if(id>=48&&id<56){center=WalkCenter[id-48];scale=.59f;}
            if(id>=56&&id<64){center=192;scale=.58f;}
            if(id>=72&&id<80)center=LandCenter[id-72];
            if(id>=20&&id<24){center=Palm[id-20];scale=.573f;}
            if(id==13)scale=.616f;
            var p=g.Save();
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode=PixelOffsetMode.HighQuality;
            if(Carried(state)){
                // One rigid rotation around the back of the collar. No visible hook.
                g.TranslateTransform(PinX,PinY);
                g.RotateTransform(swing);
                const float carryScale=(305-PinY)/(496-123);
                g.ScaleTransform(carryScale,carryScale);
                g.DrawImage(frame.Sprite,new Rectangle(-199,-123,W,H));
            } else {
                float lift=Hop(state,t);
                if(id==13)lift=20;
                g.TranslateTransform(160,305-lift);
                g.ScaleTransform(scale,scale);
                g.DrawImage(frame.Sprite,new Rectangle(-center,id>=56&&id<64?-504:-frame.Bottom,W,H));
            }
            g.Restore(p);
        }
    }
}
