using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace OpenPet
{
    // One finished cel per pose. Time selects a drawing, never interpolates pixels.
    // Motion and the pickup pivot are independent of this four-frame clock.
    internal static class Astra
    {
        internal const int Rate=4;
        internal const float PinX=160, PinY=83;
        internal const double LandingDuration=.75;
        static readonly Cel[] Art=new Cel[52];
        static readonly int[] Idle={0,0,0,0,0,0,0,1,0,0,0,0,0,0,0,0,2,2,2,2,2,2,1,0};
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
                case "grateful":return 11;
                case "done":case "surprised":return k>=10?15:k%4==0?13:14;
                case "sleeping":return 21;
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
        // Offsets are measured in the original 384 x 512 cels. Load only the
        // sheets a session actually needs, never a sheet per display frame.
        const int W=384, H=512;
        static readonly Rectangle Full=new Rectangle(0,0,W,H);
        sealed class Cel
        {
            internal readonly Bitmap Image;
            internal readonly int X, Y;
            internal bool Ready { get; private set; }
            internal readonly float Scale;
            internal Cel(Bitmap sheet,int tile,int x,int y,float scale,int shift=0){
                X=x-shift; Y=y; Scale=scale;
                var rect=new Rectangle(tile%4*W+shift,tile/4*H,W,H);
                Image=sheet.Clone(rect,PixelFormat.Format32bppPArgb);
            }
            // Freeze the unchanging pixels of registered loops when decoding.
            // Source pixels are copied 1:1, with no stretching or interpolation.
            internal Cel(Cel basis,Bitmap sheet,int tile,Rectangle area,int dx=0,int dy=0){
                X=basis.X; Y=basis.Y; Scale=basis.Scale;
                Image=(Bitmap)basis.Image.Clone();
                Rectangle from=area;
                from.Offset(tile%4*W+dx,tile/4*H+dy);
                using(var g=Graphics.FromImage(Image)){
                    g.CompositingMode=CompositingMode.SourceCopy;
                    g.DrawImage(sheet,area,from,GraphicsUnit.Pixel);
                }
            }
            internal void ClearGutter(int[] pixels){
                // Faint PNG specks must not intercept clicks on the desktop.
                var data=Image.LockBits(Full,ImageLockMode.ReadWrite,PixelFormat.Format32bppPArgb);
                try{
                    Marshal.Copy(data.Scan0,pixels,0,pixels.Length);
                    for(int i=0;i<pixels.Length;i++)
                        if(((uint)pixels[i]>>24)<20)pixels[i]=0;
                    Marshal.Copy(pixels,0,data.Scan0,pixels.Length);
                    Ready=true;
                }finally{Image.UnlockBits(data);}
            }
        }
        static void Sheet(string name,Action<Bitmap> decode){
            string file="Astra"+name+".png";
            using(var data=typeof(Astra).Assembly.GetManifestResourceStream(file)){
                if(data==null)throw new FileNotFoundException("Missing character sheet",file);
                using(var sheet=new Bitmap(data)){
                    if(sheet.Width!=W*4||sheet.Height!=H*2)
                        throw new InvalidDataException("Invalid dimensions for "+file);
                    decode(sheet);
                }
            }
        }
        static void Load(int id){
            if(Art[id]!=null)return;
            int first,last;
            if(id<=7||id==11||id==15||(id>=21&&id<=25)){
                first=0; last=25;
                Sheet("Extras",b=>{
                    Art[0]=new Cel(b,3,193,504,.575f);
                    Art[7]=new Cel(b,0,205,504,.575f);
                    Art[11]=new Cel(b,1,193,504,.575f);
                    Art[15]=new Cel(b,2,192,505,.575f);
                    Art[21]=new Cel(b,4,213,500,.58f);
                    Art[23]=new Cel(b,5,205,500,.58f);
                    Art[24]=new Cel(b,6,183,464,.56f);
                    Art[25]=new Cel(b,7,185,463,.56f);
                });
                Sheet("Idle",b=>{
                    var eyes=new Rectangle(163,79,59,18);
                    Art[1]=new Cel(Art[0],b,2,eyes,-33,-3);
                    Art[2]=new Cel(Art[0],b,3,eyes,-42,-3);
                    Art[5]=new Cel(b,5,190,501,.575f);
                    Art[6]=new Cel(b,6,171,501,.575f);
                });
            }else if(id<=15){
                first=8; last=14;
                Sheet("Cheer",b=>{
                    Art[8]=new Cel(b,0,213,495,.58f);
                    Art[9]=new Cel(b,1,213,495,.58f);
                    Art[10]=new Cel(b,2,181,495,.58f);
                    Art[13]=new Cel(b,4,213,499,.575f);
                    Art[14]=new Cel(b,6,162,498,.575f);
                });
            }else if(id<=20){
                first=16; last=20;
                Sheet("Keys",b=>{
                    Art[16]=new Cel(b,0,196,486,.445f);
                    for(int i=1;i<=3;i++)
                        Art[16+i]=new Cel(Art[16],b,i,new Rectangle(84,286,134,79));
                    Art[20]=new Cel(Art[16],b,4,new Rectangle(155,122,92,32));
                });
            }else if(id<=27){
                first=26; last=27;
                Sheet("Land",b=>{
                    Art[26]=new Cel(b,0,199,496,.58f);
                    Art[27]=new Cel(b,1,196,496,.58f);
                });
            }else if(id<=31){
                first=28; last=31;
                Sheet("Carry",b=>{
                    const float scale=(305-PinY)/(496-123);
                    Art[28]=new Cel(b,0,199,123,scale);
                    Art[29]=new Cel(b,4,199,123,scale);
                    Art[30]=new Cel(b,6,167,123,scale);
                    Art[31]=new Cel(b,7,167,123,scale);
                });
            }else if(id<=39){
                first=32; last=39;
                Sheet("Walk",b=>{
                    int[] center={195,163,163,163,191,159,159,159};
                    for(int i=0;i<8;i++)
                        Art[32+i]=new Cel(b,i,center[i],490,.59f,i%4==0?0:-16);
                });
            }else if(id<=47){
                first=40; last=47;
                Sheet("Wall",b=>{
                    for(int i=0;i<8;i++)Art[40+i]=new Cel(b,i,192,504,.58f);
                });
            }else{
                first=48; last=51;
                Sheet("Grip",b=>{
                    int[] center={196,195,163,164};
                    for(int i=0;i<4;i++)Art[48+i]=new Cel(b,i+4,center[i],504,.573f);
                });
            }
            var scratch=new int[W*H];
            for(int i=first;i<=last;i++){
                if(Art[i]!=null&&!Art[i].Ready)Art[i].ClearGutter(scratch);
            }
        }
        internal static void Close(){
            foreach(var cel in Art)if(cel!=null)cel.Image.Dispose();
            Array.Clear(Art,0,Art.Length);
        }
        internal static void Draw(Graphics g,string state,double t,bool left,float swing=0){
            int id=FrameId(state,t,left);
            Load(id);
            Cel frame=Art[id];
            var save=g.Save();
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode=PixelOffsetMode.HighQuality;
            if(Carried(state)){
                g.TranslateTransform(PinX,PinY);
                g.RotateTransform(swing);
            }else{
                g.TranslateTransform(160,305-Hop(state,t));
            }
            g.ScaleTransform(frame.Scale,frame.Scale);
            g.DrawImage(frame.Image,new Rectangle(-frame.X,-frame.Y,W,H));
            g.Restore(save);
        }
    }
}
