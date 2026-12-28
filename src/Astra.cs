using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace OpenPet
{
    // One finished cel per pose. Time selects a drawing, never interpolates pixels.
    // Motion and the pickup pivot are independent of this four-frame clock.
    internal static class Astra
    {
        internal const int Rate=4;
        internal const float PinX=160, PinY=83;
        internal const double LandingDuration=.75;
        static readonly Bitmap[] Art=new Bitmap[52];
        static readonly int[] Idle={0,0,0,0,0,0,0,1,2,2,2,2,0,0,0,0,3,3,4,4,4,4,4,4};
        static readonly int[] Keys={16,17,18,19,17,16,19,18,16,17,18,20,16,19,18,17};
        static readonly int[] Wave={8,9,10,9};
        static readonly int[] Swing={0,1,1,2,3,3};
        static readonly float[] Jump={0,18,5,0};
        static int Tick(double seconds){return (int)(Math.Max(0,seconds)*Rate+.000001);}
        internal static bool Carried(string state){return state=="dragged"||state=="drag_left"||state=="drag_right";}
        internal static int FrameId(string state,double seconds,bool left){
            int k=Tick(seconds);
            switch(state){
                case "idle":return Idle[k%Idle.Length];
                case "thinking":return k%8==6?6:5;
                case "working":return Keys[k%Keys.Length];
                case "error":return 7;
                case "attention":case "attention_urgent":return Wave[k%4];
                case "grateful":return k%5==1?12:11;
                case "done":case "surprised":return k>=10?15:k%4==0?13:14;
                case "sleeping":return k%6<3?21:22;
                case "sitting":return 23;
                case "jumping":case "falling":return k%2==0?24:25;
                case "land_flop":return k==0?26:27;
                case "dragged":case "drag_left":case "drag_right":
                    if(k<2)return 28;
                    return k%13==9?30:k%13>=10?31:29;
                case "walking":return (left?32:36)+k%4;
                case "climbing":return (left?40:44)+k%4;
                case "ceiling":return 48+Swing[left?5-k%6:k%6];
                default:return 0;
            }
        }
        internal static float Hop(string state,double t){
            int k=Tick(t);
            return (state=="done"||state=="surprised")&&k<10?Jump[k%4]:0;
        }
        static Bitmap Cel(int id){
            if(Art[id]!=null)return Art[id];
            var bitmap=new Bitmap(640,640,PixelFormat.Format32bppPArgb);
            using(var g=Graphics.FromImage(bitmap)){
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                g.ScaleTransform(2,2);
                new AstraArt(g).Paint(id);
            }
            return Art[id]=bitmap;
        }
        internal static void Close(){
            foreach(var b in Art)if(b!=null)b.Dispose();
            Array.Clear(Art,0,Art.Length);
        }
        internal static void Draw(Graphics g,string state,double t,bool left,float swing=0){
            var b=Cel(FrameId(state,t,left));
            var save=g.Save();
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode=PixelOffsetMode.HighQuality;
            if(Carried(state)){
                g.TranslateTransform(PinX,PinY);
                g.RotateTransform(swing);
                g.TranslateTransform(-PinX,-PinY);
            }else{
                g.TranslateTransform(0,-Hop(state,t));
            }
            g.DrawImage(b,new Rectangle(0,0,320,320));
            g.Restore(save);
        }
    }
}
