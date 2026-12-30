using System;
using System.IO;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Web.Script.Serialization;
using System.Text;
using System.Text.RegularExpressions;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace OpenPet
{
    // Apart from the built-in sheets, a source is either a selected PNG or
    // an ordinary, local, image-only manifest. No scripts, shell or web resources.
    internal static class PetArt
    {
        // Profiles are agent slots, not character IDs. Store stable IDs so new
        // characters can be added without invalidating older preferences.
        internal static readonly string[] Ids={"astra6","gemini4","claude5","deepseek41"};
        internal static readonly string[] Titles={"Astra 6","Gemini 4","Claude 5","DeepSeek V4.1"};
        static readonly SpriteSet[] Cast={new Astra(),new Gemini(),new Claude(),new DeepSeek()};
        static readonly int[] Chosen=new int[4];
        internal static readonly string[] Names={"Astra 6","Astra 6","Astra 6","Astra 6"};
        internal static readonly Pack[] Slots=new Pack[4];
        internal static readonly string[] Errors=new string[4];
        internal static void Load(Options settings) {
            if(settings.Packs==null||settings.Packs.Length!=4)settings.Packs=new string[4];
            if(settings.BuiltIns==null||settings.BuiltIns.Length!=4)settings.BuiltIns=Options.DefaultCast();
            for(int i=0;i<4;i++){
                int id=Array.IndexOf(Ids,settings.BuiltIns[i]);
                Chosen[i]=Math.Max(id,0);
                settings.BuiltIns[i]=Ids[Chosen[i]];
                Replace(i,null);
                if(!String.IsNullOrEmpty(settings.Packs[i])){
                    try{Replace(i,settings.Packs[i]);}catch(Exception e){Errors[i]=e.Message;}
                }
            }
        }
        internal static int BuiltIn(int slot){return Chosen[slot];}
        internal static SpriteSet Character(int slot){return Cast[Chosen[slot]];}
        internal static void Select(Options settings,int slot,int id){
            if(id<0||id>=Cast.Length)throw new ArgumentOutOfRangeException("id");
            Chosen[slot]=id;
            settings.BuiltIns[slot]=Ids[id];
            settings.Packs[slot]=null;
            Replace(slot,null);
        }
        internal static void Portrait(Graphics g,int id){
            Cast[id].Draw(g,"idle",0,false);
        }
        internal static void Replace(int slot,string file) {
            var next=String.IsNullOrEmpty(file)?null:Pack.Read(file);
            if(Slots[slot]!=null)Slots[slot].Dispose();
            Slots[slot]=next;Names[slot]=next==null?Titles[Chosen[slot]]:next.Name;Errors[slot]=null;
        }
        internal static void Free(){
            for(int i=0;i<4;i++){Chosen[i]=0;Replace(i,null);}
            foreach(var character in Cast)character.Close();
        }
        internal static void Draw(Graphics g,int id,string state,double seconds,bool faceLeft,float swing=0) {
            var keep=g.Save();
            if(Slots[id]!=null) Slots[id].Paint(g,state,seconds,faceLeft);
            else Character(id).Draw(g,state,seconds,faceLeft,swing);
            g.Restore(keep);
        }
    }

    internal sealed class Pack:IDisposable
    {
        internal sealed class Pose {
            internal Bitmap Picture;internal string Anchor;internal bool Mirror;
        }
        internal sealed class Clip {
            internal List<Pose> Images=new List<Pose>();internal List<int> Times=new List<int>();
            internal string[] Fx=new string[0],Particles=new string[0];
            internal int Total,Repeat,Fade,Start;
            internal bool Loop,Mirror;
            internal string Next;
        }
        internal string Name;
        internal bool IsPng;
        internal int PoseCount{get{return poses.Count;}}
        internal int AnimationCount{get{return clips.Count;}}
        readonly Dictionary<string,Pose> poses=new Dictionary<string,Pose>();
        readonly Dictionary<string,Clip> clips=new Dictionary<string,Clip>();
        readonly Dictionary<string,Bitmap> images=new Dictionary<string,Bitmap>(StringComparer.OrdinalIgnoreCase);
        float floor=.965f;
        int canvas;
        long cost;
        static readonly Random dice=new Random();
        internal static Pack Read(string file){
            var p=new Pack();
            try {p.Open(file);return p;} catch{p.Dispose();throw;}
        }
        internal void DisposeImages(){foreach(var image in images.Values)image.Dispose();images.Clear();}
        public void Dispose(){DisposeImages();poses.Clear();clips.Clear();}
        static Exception Bad(string note){return new InvalidDataException("Could not load the pack. "+note);}
        static object Get(Map m,string key){object o;return m!=null&&m.TryGetValue(key,out o)?o:null;}
        static string Str(Map m,string key,string def){return Get(m,key) as string??def;}
        static bool Yes(Map m,string key){return true.Equals(Get(m,key));}
        static string[] List(Map m,string key){
            var array=Get(m,key) as object[];if(array==null)return new string[0];
            if(array.Length>32)throw Bad("Too many effects.");
            return Array.ConvertAll(array,x=>x as string??"");
        }
        static int Num(object o,int def,int min,int max) {
            if(o==null)return def;
            if(!(o is int)|| (int)o<min ||(int)o>max)throw Bad("Value out of range: "+min+"–"+max+".");
            return (int)o;
        }
        static void Local(string file){
            if(!Regex.IsMatch(file,@"^[A-Za-z]:[\\/]")||file.IndexOf(':',2)>=0) throw Bad("Choose a file on a local drive.");
            if(new DriveInfo(Path.GetPathRoot(file)).DriveType==DriveType.Network)throw Bad("Use a local copy.");
            if(!File.Exists(file))throw Bad("File not found: "+Path.GetFileName(file));
            if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)throw Bad("File and folder links are not allowed.");
        }
        void Open(string file){
            Local(file);
            file=Path.GetFullPath(file);
            Name=Path.GetFileNameWithoutExtension(file);
            if(file.EndsWith(".png",StringComparison.OrdinalIgnoreCase)) {
                IsPng=true;
                var pose=new Pose {Picture=Picture(file),Anchor="feet"};
                poses.Add("idle_stand",pose);
                clips.Add("idle",Simple(pose));
                return;
            }
            if(!file.EndsWith(".json",StringComparison.OrdinalIgnoreCase)||new FileInfo(file).Length>1048576)throw Bad("Choose a PNG or a JSON manifest up to 1 MiB.");
            string root=Path.GetDirectoryName(file)+Path.DirectorySeparatorChar;
            var obj=new JavaScriptSerializer {MaxJsonLength=1048576,RecursionLimit=48}.DeserializeObject(File.ReadAllText(file,Encoding.UTF8)) as Map;
            string format=Str(obj,"format","");
            if(format!="thatpet-pack/1" && format!="openpet-pack/1")throw Bad("Unknown manifest format.");
            var pictures=Get(obj,"poses") as Map;var animations=Get(obj,"animations") as Map;
            if(pictures==null||pictures.Count<1||pictures.Count>192 || animations==null || !animations.ContainsKey("idle") || animations.Count>160)throw Bad("The pack must include poses and an idle animation.");
            var title=Str(obj,"name",Str(obj,"id",Name)).Trim();
            if(title.Length>0)Name=Regex.Replace(title,@"[\p{C}\r\n]"," ").Substring(0,Math.Min(64,title.Length));
            canvas=Num(Get(obj,"canvas"),0,16,4096); if(canvas==0)throw Bad("Missing canvas field.");
            floor=Convert.ToSingle(Get(obj,"floor")??.965);
            if(!(floor>.5f&&floor<=1f))throw Bad("Invalid floor position.");
            foreach(var pair in pictures) {
                var info=pair.Value as Map;
                string path=Str(info,"file","").Replace('/','\\');
                if(path.Length==0 || path.Contains(":")||Path.IsPathRooted(path)||!path.EndsWith(".png",StringComparison.OrdinalIgnoreCase))throw Bad("Each pose must reference a PNG inside the pack folder.");
                string full=Path.GetFullPath(Path.Combine(root,path));
                if(!full.StartsWith(root,StringComparison.OrdinalIgnoreCase))throw Bad("The image is outside the pack folder.");
                var dir=new DirectoryInfo(Path.GetDirectoryName(full));
                while(dir!=null && dir.FullName.Length>=root.Length-1){
                    if((dir.Attributes&FileAttributes.ReparsePoint)!=0)throw Bad("File and folder links are not allowed.");
                    dir=dir.Parent;
                }
                var pose=new Pose {Picture=Picture(full),Anchor=Str(info,"anchor","feet"),Mirror=Yes(info,"mirror")};
                poses.Add(pair.Key,pose);
            }
            foreach(var a in animations){
                if(a.Key.StartsWith("_"))continue;
                Map desc=a.Value as Map;
                var arr=Get(desc,"frames") as object[];
                if(arr==null||arr.Length<1||arr.Length>512)throw Bad("Invalid frames: "+a.Key);
                var c=new Clip{ Loop=Yes(desc,"loop"),Next=Str(desc,"next","idle"),Mirror=Yes(desc,"mirror_on_right_wall"),
                    Repeat=Num(Get(desc,"repeat"),1,1,10000),Fade=Num(Get(desc,"xfade"),0,0,60000),Fx=List(desc,"fx"),Particles=List(desc,"particles")};
                foreach(object item in arr) {
                    var row=item as object[];Pose frame;
                    if(row==null||row.Length!=2||!(row[0] is string)||!poses.TryGetValue((string)row[0],out frame)||row[1]==null)throw Bad("Missing pose in "+a.Key);
                    int ms=Num(row[1],0,1,3600000);
                    c.Images.Add(frame);c.Times.Add(ms);c.Total+=ms;
                }
                if(Yes(desc,"hold"))c.Start=dice.Next(c.Images.Count);
                clips.Add(a.Key,c);
            }
            foreach(Clip c in clips.Values)if(!c.Loop&&!clips.ContainsKey(c.Next))throw Bad("Unknown next animation: "+c.Next);
        }
        static Clip Simple(Pose p){var c=new Clip{Loop=true,Repeat=1,Total=1000};c.Times.Add(1000);c.Images.Add(p);return c;}
        Bitmap Picture(string file){
            Bitmap value;
            if(images.TryGetValue(file,out value))return value;
            Local(file);
            using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read)){
                if(stream.Length>16777216)throw Bad("PNG files must not exceed 16 MiB.");
                byte[] h=new byte[24];
                if(stream.Read(h,0,24)!=24 || BitConverter.ToUInt64(h,0)!=0x0a1a0a0d474e5089UL || Encoding.ASCII.GetString(h,12,4)!="IHDR")throw Bad("The file is not a PNG.");
                int w=System.Net.IPAddress.NetworkToHostOrder(BitConverter.ToInt32(h,16));
                int height=System.Net.IPAddress.NetworkToHostOrder(BitConverter.ToInt32(h,20));
                if(w<1||height<1||w>4096||height>4096 || (canvas>0&&(w!=canvas||height!=canvas))) throw Bad("Invalid image dimensions: "+Path.GetFileName(file));
                stream.Position=0;
                int edge=Math.Min(512,Math.Max(w,height));
                cost+=(long)edge*edge*4;
                if(cost>72*1024*1024)throw Bad("The pack exceeds the 72 MiB memory limit.");
                using(var img=Image.FromStream(stream,false,true)) {
                    if(img.Width!=w||img.Height!=height)throw Bad("Image dimensions do not match.");
                    value=new Bitmap(edge,edge,PixelFormat.Format32bppPArgb);
                    images.Add(file,value);
                    using(var g=Graphics.FromImage(value)){
                        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                        float ratio=(IsPng?.83f:1)*edge/Math.Max(w,height);
                        g.DrawImage(img,(edge-w*ratio)*.5f,(IsPng?.959f:1)*edge-height*ratio,w*ratio,height*ratio);
                    }
                }
            }
            return value;
        }
        static string Id(string state,bool left) {
            switch(state){
                case "walking":return left?"walk_left":"walk_right";
                case "climbing":return "climb";
                case "jumping":return "jump_air";
                case "sleeping":return "sleep";
                case "sitting":return "sit";
                case "dragged":return "drag";
                case "falling":return "fall";
                case "done":return "celebrating";
                case "surprised":return "rare_surprise";
                default:return state;
            }
        }
        static float Sin(double t){return (float)Math.Sin(t);}
        internal void Paint(Graphics g,string state,double t,bool left) {
            string key=Id(state,left);
            Clip c;
            bool exists=clips.TryGetValue(key,out c);
            if(!exists&&key=="land_flop")exists=clips.TryGetValue("sit",out c)||clips.TryGetValue("land_hard",out c);
            if(!exists&&key=="attention_urgent")exists=clips.TryGetValue("attention",out c);
            if(!exists&&(key=="drag_left"||key=="drag_right"))exists=clips.TryGetValue("drag",out c);
            if(!exists&&key=="rare_surprise")exists=clips.TryGetValue("celebrating",out c);
            if(!exists)c=clips["idle"];
            double at=t*1000;
            for(int k=0;k<16&&!c.Loop&&at>=c.Total*(double)c.Repeat;k++){
                at-=c.Total*(double)c.Repeat;
                var next=clips[c.Next];if(next==c){at%=c.Total;break;}c=next;
            }
            at%=c.Total;int index=c.Start;
            for(int k=0;k<c.Images.Count;k++){
                if(at<c.Times[index])break;
                at-=c.Times[index];index=(index+1)%c.Images.Count;
            }
            Pose pose=c.Images[index];
            float phase=(float)(at/c.Times[index]);
            float dx=0,dy=0,sx=1,sy=1,rot=0,opacity=1f;
            float foot=320*floor;
            float anchor=pose.Anchor=="top"?0:pose.Anchor=="center"||pose.Anchor=="wall"?160:foot;
            float hop=Math.Abs(Sin(phase*Math.PI));
            if(!exists || IsPng){
                sy+=Sin(t*2.7)*.012f;
                switch(state){
                    case "thinking":rot=Sin(t*2.5)*3;break;
                    case "working":dy=-Math.Abs(Sin(t*12))*5;break;
                    case "walking":rot=Sin(t*8)*3;dy=-Math.Abs(Sin(t*8))*9;break;
                    case "climbing":dx=Sin(t*7)*4;break;
                    case "attention": case "attention_urgent":case "done":case "surprised":dy=-Math.Abs(Sin(t*7))*22;rot=Sin(t*7)*4;break;
                    case "error":dx=Sin(t*33)*(float)Math.Exp(-2*t)*19;break;
                    case "sleeping":sy=.9f+Sin(t*2)*.018f;rot=-6;break;
                    case "sitting":sy=.84f;break;
                    case "grateful":sy-=.085f*Math.Abs(Sin(t*4));break;
                    case "dragged":case "drag_left":case "drag_right":anchor=30;rot=Sin(t*6)*8;break;
                }
            }
            foreach(string effect in c.Fx) {
                switch(effect){
                    case "breathe":case "breathe_slow":
                        float b=.01f*Sin(t*(effect=="breathe"?1.745:1.047));sx-=b*.5f;sy+=b;break;
                    case "sway":rot+=1.2f*Sin(t*2);break;
                    case "walk_bob":dy-=5*hop;break;
                    case "type_bob":dy-=3*Math.Abs(Sin(t*10));break;
                    case "climb_bob":dy-=4*hop;break;
                    case "hop":dy-=17*hop;break;
                    case "pendulum":rot+=(state=="drag_left"?-8:state=="drag_right"?8:0)+4*Sin(t*6);break;
                    case "squash":sx+=phase*.12f;sy-=phase*.14f;break;
                    case "stretch":sx*=.92f;sy*=1.1f;break;
                    case "fall_stretch":sy+=.12f*(float)Math.Min(1,t*1.9);break;
                    case "land_squash":float a=Sin(t*23+1.57)*(float)Math.Exp(-8*t);sx+=a*.18f;sy-=a*.2f;break;
                    case "shake_once":dx+=Sin(t*37)*14*(float)Math.Max(0,1-t*2);break;
                    case "poof":float f=Sin(Math.Min(1,t/.4)*Math.PI);sx-=f*.4f;sy-=f*.4f;opacity-=.6f*f;break;
                    case "spin_hop":dy-=24*Sin(Math.Min(1,t/.7)*Math.PI);break;
                }
            }
            var sp=g.Save();
            g.InterpolationMode=InterpolationMode.HighQualityBilinear;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
            g.TranslateTransform(160+dx,anchor+dy+(pose.Anchor=="feet"?305-foot:0));
            g.RotateTransform(rot);g.ScaleTransform(!left&&c.Mirror&&pose.Mirror?-sx:sx,sy);g.TranslateTransform(-160,-anchor);
            double fade=c.Fade>0?Math.Min(1,at/Math.Min(c.Fade,c.Times[index])):1;
            if(fade<1 && c.Images.Count>1 && (index!=c.Start || t*1000>=c.Total)){
                Blit(g,c.Images[(index-1+c.Images.Count)%c.Images.Count].Picture,(float)(1-fade)*opacity);
                opacity*=(float)fade;
            }
            Blit(g,pose.Picture,opacity);
            g.Restore(sp);
            foreach(string effect in c.Particles) {
                string kind="";
                switch(effect){
                    case "hearts":kind="grateful";break;
                    case "zzz":kind="sleeping";break;
                    case "confetti":kind="done";break;
                    case "exclaim":kind="attention";break;
                    case "thought_dots":kind="thinking";break;
                    case "sparkle":case "sparkle_small":
                        for(int i=0;i<5;i++)Palette.Star(g,Palette.Gold,i%2==0?60:260,52+i*45,(effect=="sparkle"?10:6)+4*Sin(t*6+i));break;
                    case "sweat":Palette.Dot(g,Palette.Blue,247,60+(float)(t%1)*24,8);break;
                    case "dust":case "poof":
                        for(int i=0;i<9;i++)Palette.Dot(g,Color.FromArgb(90,238,235,255),160+120*Sin(i*3.1+t*.6),effect=="dust"?290-10*Sin(i):146+99*Sin(i+1.3),7+3*Sin(i*4+t*8));break;
                }
                if(kind!=""&&kind!=state)DesktopPet.Sparks(g,kind,t,0);
            }
        }
        static void Blit(Graphics g,Bitmap b,float alpha){
            if(alpha>=.998f)g.DrawImage(b,new Rectangle(0,0,320,320));
            else if(alpha>.001f)using(var attr=new ImageAttributes()){
                var matrix=new ColorMatrix {Matrix33=alpha};attr.SetColorMatrix(matrix);
                g.DrawImage(b,new Rectangle(0,0,320,320),0,0,b.Width,b.Height,GraphicsUnit.Pixel,attr);
            }
        }
    }
}
