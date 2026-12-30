using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace OpenPet
{
    // Geometry belongs to the displayed cel, not the desktop window. All
    // coordinates below are in the same 320-unit canvas as the sprite.
    internal struct HeadArea
    {
        internal readonly float X,Y;
        readonly float rx,ry;
        HeadArea(float x,float y,float width,float height){
            X=x;Y=y;rx=width;ry=height;
        }
        internal bool Contains(float x,float y){
            if(rx==0||ry==0)return false;
            float dx=(x-X)/rx,dy=(y-Y+4)/ry;
            return dx*dx+dy*dy<=1;
        }
        internal static HeadArea For(int slot,string pose,double time,bool left,float swing){
            if(PetArt.Slots[slot]!=null)return new HeadArea();
            bool gem=PetArt.BuiltIn(slot)==1;
            int id=PetArt.Character(slot).Select(pose,time,left);
            if(PetArt.Character(slot) is DeepSeek)return DeepSeekHead(id,pose,time,left,swing);
            if(PetArt.Character(slot) is Claude)return ClaudeHead(id,pose,time,left,swing);
            float x=160,y=gem?61:62,w=37,h=36;
            if(id>=SpriteSet.PatBase){
                int f=id-SpriteSet.PatBase;
                if(gem){
                    x=f==4?150:f==5?169:161;
                    y=f==2?69:f==3?57:62;
                }else{
                    x=f==4?154:f==5?165:159;
                    y=f==2||f==3?66:62;
                }
            }else if(id>=16&&id<=20){
                x=gem?160:162;y=gem?137:140;w=41;h=40;
            }else if(id==21||id==23){
                x=gem?165:162;y=gem?133:137;w=40;h=39;
            }else if(id==24||id==25){
                x=gem?174:168;y=gem?107:103;w=42;h=38;
            }else if(id==26||id==27){
                x=gem?169:168;y=gem?132:138;w=34;h=33;
            }else if(SpriteSet.Carried(pose)){
                double angle=swing*Math.PI/180,offset=(gem?52:57)-SpriteSet.PinY;
                x=SpriteSet.PinX-(float)(offset*Math.Sin(angle));
                y=SpriteSet.PinY+(float)(offset*Math.Cos(angle));
            }else if(id>=32&&id<48){
                x=160+(left?-1:1)*(gem?5:13);y=gem?59:61;
                // Astra leans back to reach up on the right wall.
                if(!gem&&id>=44)x=id==46?158:id==44?170:166;
            }else if(id>=48&&id<=51){
                x=gem?153:160;y=gem?72:67;w=30;h=32;
            }else{
                if(id==5||id==6)x=gem?161:157;
                if(!gem&&(id==8||id==9||id==10||id==12))x=169;
                if(!gem&&(id==14||id==52))y=73;
                if(id==7)y=65;
                if(gem&&(id==13||id==52||id==15))y=66;
            }
            return new HeadArea(x,y-SpriteSet.Hop(pose,time),w,h);
        }
        static HeadArea DeepSeekHead(int id,string pose,double time,bool left,float swing){
            if(id>=SpriteSet.PatBase){
                int f=id-SpriteSet.PatBase;
                return new HeadArea(159,f==2||f==5?61:53,34,32);
            }
            if(id>=16&&id<=20)return new HeadArea(160,129,37,35);
            if(id==21||id==23)return new HeadArea(160,131,37,35);
            if(id==24||id==25)return new HeadArea(161,110,39,37);
            if(id==26||id==27)return new HeadArea(163,130,37,35);
            if(SpriteSet.Carried(pose)){
                double a=swing*Math.PI/180;
                return new HeadArea(SpriteSet.PinX+(float)(33*Math.Sin(a)),
                    SpriteSet.PinY-(float)(33*Math.Cos(a)),35,33);
            }
            if(id>=32&&id<=39)return new HeadArea(left?148:172,53,33,32);
            if(id>=40&&id<=47)return new HeadArea(160,57,33,32);
            if(id>=48&&id<=51)return new HeadArea(160,66,33,32);
            return new HeadArea(159,53-SpriteSet.Hop(pose,time),35,33);
        }
        static HeadArea ClaudeHead(int id,string pose,double time,bool left,float swing){
            // Follow the face rather than the much wider, off-center ponytail.
            if(id>=SpriteSet.PatBase){
                int f=id-SpriteSet.PatBase;
                return new HeadArea(f==5?166:161,f==3?77:f==2?68:61,36,35);
            }
            if(id>=16&&id<=20)return new HeadArea(162,141,41,40);
            if(id==21||id==23)return new HeadArea(162,135,40,39);
            if(id==24||id==25)return new HeadArea(168,107,42,38);
            if(id==26||id==27)return new HeadArea(168,136,35,34);
            if(SpriteSet.Carried(pose)){
                double a=swing*Math.PI/180;
                return new HeadArea(SpriteSet.PinX+(float)(4*Math.Cos(a)+26*Math.Sin(a)),
                    SpriteSet.PinY+(float)(4*Math.Sin(a)-26*Math.Cos(a)),37,35);
            }
            if(id>=32&&id<=39)return new HeadArea(left?141:179,63,34,35);
            if(id>=40&&id<=47)return new HeadArea(left?149:168,61,34,35);
            if(id>=48&&id<=51)return new HeadArea(160,65,30,32);
            float y=id==15||id==52||id==14?66:60;
            return new HeadArea(163,y-SpriteSet.Hop(pose,time),36,35);
        }
    }

    // One instance per pet, plus a separate one for the panel preview.
    // Pats never write to the agent feed, move the body or restart its clock.
    internal sealed class Headpat
    {
        internal const double Duration=2;
        double start,last=double.NegativeInfinity;
        int slot=-1,character=-1;
        internal HeadArea Head { get; private set; }
        internal bool Active(double now){return now>=start&&now-last<Duration;}
        internal void Cancel(){last=double.NegativeInfinity;}
        internal void Sync(int id,bool enabled){
            int selected=PetArt.BuiltIn(id);
            if(!enabled||slot!=id||character!=selected||PetArt.Slots[id]!=null)Cancel();
            slot=id;character=selected;
        }
        internal void Touch(int id,double now){
            if(PetArt.Slots[id]!=null)return;
            Sync(id,true);
            if(!Active(now))start=now;
            last=now;
        }
        internal int CelAt(double now){
            // Repeated clicks extend the snuggle instead of replaying surprise.
            int tick=(int)((now-start)*SpriteSet.Rate+.000001);
            double age=now-last;
            if(age>=1.75)return 7;
            if(age>=1.5)return 6;
            return tick<6?tick:2+(tick-2)%4;
        }
        internal void Render(Graphics g,int id,string pose,double time,bool left,float swing,double now,bool enabled){
            Sync(id,enabled);
            if(Active(now)){
                if(pose=="idle"||pose=="walking"||pose=="thinking"){
                    pose="headpat";time=CelAt(now)/(double)SpriteSet.Rate;
                }else if(pose=="working"&&now-last>=.2&&now-last<.7){
                    // The typing sheet already has a closed-eye cel. Keep the
                    // laptop in place, and leave the underlying typing loop alone.
                    time=11.0/SpriteSet.Rate;
                }else if(pose=="sitting"&&now-last<1.6){
                    pose="sleeping";time=0;
                }
            }
            PetArt.Draw(g,id,pose,time,left,swing);
            Head=HeadArea.For(id,pose,time,left,swing);
        }

        static float Unit(double t){return (float)Math.Max(0,Math.Min(1,t));}
        static void Heart(Graphics g,float x,float y,float size,Color color,int opacity,float angle){
            var save=g.Save();g.TranslateTransform(x,y);g.RotateTransform(angle);g.ScaleTransform(size/20,size/20);
            using(var path=new GraphicsPath())
            using(var b=new SolidBrush(Color.FromArgb(opacity,color)))
            using(var p=new Pen(Color.FromArgb(opacity,76,37,77),1.65f)){
                path.AddBezier(0,-5,-5,-14,-16,-4,0,9);
                path.AddBezier(0,9,16,-4,5,-14,0,-5);
                path.CloseFigure();g.FillPath(b,path);g.DrawPath(p,path);
                Palette.Dot(g,Color.FromArgb(opacity,255,244,249),-4,-4,1.55f);
            }
            g.Restore(save);
        }
        static void Mitt(Graphics g,float x,float y,float angle,float opacity,Color cuff){
            if(opacity<=0)return;
            int a=(int)(255*opacity);
            var save=g.Save();g.TranslateTransform(x,y);g.RotateTransform(angle);
            Color line=Color.FromArgb(a,46,32,63);
            using(var path=new GraphicsPath())
            using(var b=new SolidBrush(Color.FromArgb(a,255,250,247)))
            using(var pen=new Pen(line,1.9f){LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round}){
                // Soft white game-cursor glove, seen from the side.
                path.AddBezier(15,-13,5,-21,-4,-21,-12,-18);
                path.AddBezier(-12,-18,-16,-17,-17,-16,-16,-15);
                path.AddBezier(-16,-15,-21,-14,-21,-11,-19,-10);
                path.AddBezier(-19,-10,-24,-8,-21,-4,-17,-5);
                path.AddBezier(-17,-5,-19,-1,-15,0,-12,-1);
                path.AddBezier(-12,-1,-7,-3,-5,-4,0,-3);
                path.AddBezier(0,-3,-6,0,-4,5,1,3);
                path.AddBezier(1,3,7,0,14,0,16,-3);
                path.CloseFigure();g.FillPath(b,path);g.DrawPath(pen,path);
                pen.Width=1.25f;
                g.DrawBezier(pen,-16,-15,-11,-16,-8,-17,-4,-17);
                g.DrawBezier(pen,-19,-10,-14,-12,-11,-13,-6,-13);
                g.DrawBezier(pen,-17,-5,-13,-7,-11,-8,-6,-8);
                g.DrawBezier(pen,0,-3,3,-4,4,-6,6,-6);
                Palette.Box(g,new RectangleF(13,-16,10,16),Color.FromArgb(a,cuff),3,line,1.8f);
                Palette.Dot(g,Color.FromArgb(a,255,255,255),18,-11,1.6f);
            }
            g.Restore(save);
        }
        internal void Effects(Graphics g,double now){
            if(!Active(now))return;
            double elapsed=now-start,age=now-last;
            Color accent=Palette.Accents[Palette.Theme(character)];
            float x=Head.X,y=Head.Y;
            // Small independent arcs; the last heart vanishes before the pose ends.
            for(int i=0;i<3;i++){
                // The cadence stays continuous even on repeated rapid clicks.
                double offset=elapsed-.08-i*.33;
                if(offset<0)continue;
                double travel=offset%1.35;
                if(age-travel>.76)continue;
                float t=Unit(travel/1.12);
                if(t<=0||t>=1)continue;
                int dir=i==1?1:-1;
                float px=x+dir*(36+21*t+(i==2?12:0)+4*(float)Math.Sin(t*5));
                float py=y+10+i*3-50*t;
                int alpha=(int)(255*Unit(t*6)*Unit((1-t)*3));
                Heart(g,px,py,(i==0?22:17)*(.65f+.35f*Unit(7*t)),i==1?accent:Palette.C(0xff83ac),alpha,dir*(13-19*t));
            }
            double phase=2*Math.PI*elapsed/.58;
            float lift=(float)(.5+.5*Math.Cos(phase));
            float fade=Unit(elapsed*8)*Unit((1.68-age)*5);
            float top=Math.Max(24,y-18-lift*10);
            Mitt(g,x+3+(float)Math.Sin(phase)*7,top,-5+lift*9,fade,accent);
        }
    }
}
