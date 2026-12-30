using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Drawing.Imaging;
using System.IO;
using System.Collections.Generic;

namespace OpenPet
{
    internal static class Palette
    {
        internal static Color C(int rgb){return Color.FromArgb(255,(rgb>>16)&255,(rgb>>8)&255,rgb&255);}
        internal static readonly Color Bg=C(0x12141e), Surface=C(0x1d2030),Line=C(0x303447),Ink=C(0xf6f5ff),Soft=C(0xb4b8ce),Muted=C(0x999fb8);
        internal static readonly Color Mint=C(0x75edce),Lilac=C(0xc3acff),Peach=C(0xffad86),Blue=C(0x83c5ff),Gold=C(0xffd686);
        internal static readonly Color[] Accents={Mint,Lilac,Peach,Blue,C(0x9dabff)};
        internal static readonly Color[] Dark={C(0x214942),C(0x393059),C(0x513039),C(0x222f57),C(0x293775)};
        // Character colors follow the artwork, not the assigned agent slot.
        static readonly int[] CharacterThemes={1,3,2,4};
        internal static int Theme(int character){return CharacterThemes[character];}
        internal static GraphicsPath Round(RectangleF r,float radius) {
            var p=new GraphicsPath();
            float d=Math.Min(Math.Min(r.Width,r.Height),radius*2);
            if(d<1){p.AddRectangle(r);return p;}
            p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);
            p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);
            p.CloseFigure();return p;
        }
        internal static void Box(Graphics g,RectangleF r,Color color,float radius,Color border,float stroke){
            using(var path=Round(r,radius))using(var b=new SolidBrush(color)) {
                if(color.A>0)g.FillPath(b,path);
                if(stroke>0)using(var pen=new Pen(border,stroke))g.DrawPath(pen,path);
            }
        }
        internal static void Dot(Graphics g,Color c,float x,float y,float r){using(var b=new SolidBrush(c))g.FillEllipse(b,x-r,y-r,r*2,r*2);}
        internal static void Star(Graphics g,Color c,float x,float y,float r) {
            using(var b=new SolidBrush(c))g.FillPolygon(b,new[]{new PointF(x,y-r),new PointF(x+r*.26f,y-r*.27f),new PointF(x+r*.82f,y),new PointF(x+r*.26f,y+r*.25f),new PointF(x,y+r),new PointF(x-r*.26f,y+r*.25f),new PointF(x-r*.82f,y),new PointF(x-r*.26f,y-r*.27f)});
        }
        internal static void Mark(Graphics g,float x,float y,float size) {
            var old=g.Save(); g.TranslateTransform(x,y);g.ScaleTransform(size/64,size/64);
            Box(g,new RectangleF(0,0,64,64),Mint,20,Color.Transparent,0);
            using(var b=new SolidBrush(Bg))using(var p=new GraphicsPath()){
                p.AddBezier(9,35,8,7,10,7,26,19);p.AddLine(26,19,38,19);
                p.AddBezier(38,19,54,7,56,7,55,35);p.AddBezier(55,35,56,57,8,57,9,35);g.FillPath(b,p);
            }
            Box(g,new RectangleF(20,29,6,11),Mint,3,Color.Empty,0);Box(g,new RectangleF(38,29,6,11),Mint,3,Color.Empty,0);
            Star(g,Color.White,50,12,10);
            g.Restore(old);
        }
        internal static void Label(Graphics g,string value,float x,float y,float width,float height,float px,Color color,bool bold,bool center) {
            using(var fmt=new StringFormat{Alignment=center?StringAlignment.Center:StringAlignment.Near,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap,Trimming=StringTrimming.EllipsisCharacter})
            using(var font=new Font("Segoe UI",px,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
            using(var b=new SolidBrush(color))g.DrawString(value,font,b,new RectangleF(x,y,width,height),fmt);
        }
        internal static void Check(Graphics g,Color c,int x,int y){
            using(var p=new Pen(c,2.2f)){p.StartCap=p.EndCap=LineCap.Round;p.LineJoin=LineJoin.Round;
                g.DrawLines(p,new[]{new PointF(x-5,y),new PointF(x-1,y+4),new PointF(x+5,y-4)});}
        }
        internal static void Scenery(Graphics g,RectangleF r,int which) {
            Color accent=Accents[which]; var entry=g.Save();
            using(var shape=Round(r,17))using(var gradient=new LinearGradientBrush(r,Dark[which],C(0x1b1e2d),90f)) {
                g.FillPath(gradient,shape);g.SetClip(shape,CombineMode.Intersect);
            }
            float mid=r.X+r.Width/2f,cy=r.Y+r.Width*.55f, radius=r.Width*.37f;
            Dot(g,Color.FromArgb(15,accent),mid,cy,radius);
            using(var p=new Pen(Color.FromArgb(40,accent),1))g.DrawEllipse(p,mid-radius*1.12f,cy-radius*1.12f,radius*2.24f,radius*2.24f);
            for(int i=0;i<16;i++){
                float xx=r.X+r.Width*((17+i*37+which*23)%100)*.01f, yy=r.Y+r.Width*((i*43+which*16+12)%90+6)*.01f;
                if(i%5==1)Star(g,Color.FromArgb(175,accent),xx,yy,3+i%4);else Dot(g,Color.FromArgb(104,accent),xx,yy,i%3==0?1.6f:.9f);
            }
            g.Restore(entry);
        }
        internal static void Sprite(Graphics g,int id, string pose,double time,float x,float y,float wh,bool left,Headpat pats,double now,bool enabled){
            var save=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(wh/320f,wh/320f);
            using(var b=new SolidBrush(Color.FromArgb(70,6,8,19)))g.FillEllipse(b,68,294,184,15);
            float swing=SpriteSet.Carried(pose)?(float)(13*Math.Sin(5*time)*Math.Exp(-.5*time)):0;
            pats.Render(g,id,pose,time,left,swing,now,enabled);
            DesktopPet.Sparks(g,pose,time,id);
            pats.Effects(g,now);
            g.Restore(save);
        }
    }
}
