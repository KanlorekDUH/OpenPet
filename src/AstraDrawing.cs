using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Text.RegularExpressions;

namespace OpenPet
{
    // Character model coordinates: center 136, sole line 555, neck 137.
    // Flat fills and stars have no clock, noise source or per-frame palette.
    internal sealed partial class AstraArt
    {
        readonly Graphics g;
        const int Ink=0x17121e, Skin=0xffeadc, Shade=0xf5cabb, Light=0xfff6ef;
        const int Hair=0x211c29, Deep=0x110e18, Strand=0x302937;
        const int Shirt=0xfffeff, Fold=0xe6e1ef, Sock=0x2a242f, Boot=0x382e44;
        const int None=-1;
        internal AstraArt(Graphics graphics){g=graphics;}
        static Color C(int rgb){return Palette.C(rgb);}
        static readonly Regex Tokens=new Regex(@"[MLCQZ]|-?\d+(?:\.\d+)?",RegexOptions.CultureInvariant);
        // Absolute paths, in the same units as the model sheet. Q is a quadratic.
        static GraphicsPath Path(string data){
            var t=Tokens.Matches(data);int i=0;
            Func<float> n=()=>float.Parse(t[i++].Value,CultureInfo.InvariantCulture);
            var p=new GraphicsPath(FillMode.Winding);
            float x=0,y=0;
            while(i<t.Count){
                string op=t[i++].Value;
                if(op=="M"){x=n();y=n();p.StartFigure();continue;}
                if(op=="Z"){p.CloseFigure();continue;}
                float a=n(),b=n(),u,v;
                if(op=="L"){p.AddLine(x,y,a,b);x=a;y=b;continue;}
                if(op=="Q"){
                    u=n();v=n();
                    p.AddBezier(x,y,(x+2*a)/3,(y+2*b)/3,(u+2*a)/3,(v+2*b)/3,u,v);
                }else if(op=="C"){
                    float c=n(),d=n();u=n();v=n();p.AddBezier(x,y,a,b,c,d,u,v);
                }else throw new FormatException("Invalid path: "+data);
                x=u;y=v;
            }
            return p;
        }
        void Outline(GraphicsPath p,float width,int color){
            if(width<=0)return;
            using(var pen=new Pen(C(color),width)){
                pen.LineJoin=LineJoin.Round;pen.StartCap=pen.EndCap=LineCap.Round;
                g.DrawPath(pen,p);
            }
        }
        void P(int fill,string data,float stroke=2.3f,int edge=Ink){
            using(var p=Path(data)){
                if(fill!=None)using(var b=new SolidBrush(C(fill)))g.FillPath(b,p);
                Outline(p,stroke,edge);
            }
        }
        void F(int color,string d){P(color,d,0);}
        void L(string d,float width=1.6f,int color=Ink){P(None,d,width,color);}
        void E(int color,float x,float y,float rx,float ry,int alpha=255){
            using(var b=new SolidBrush(Color.FromArgb(alpha,C(color))))g.FillEllipse(b,x-rx,y-ry,rx*2,ry*2);
        }
        void Gradient(string d,int top,int bottom,float y0,float y1,float stroke=2.3f){
            using(var p=Path(d))
            using(var b=new LinearGradientBrush(new PointF(0,y0),new PointF(0,y1),C(top),C(bottom))){
                g.FillPath(b,p);Outline(p,stroke,Ink);
            }
        }
        GraphicsState Local(float x,float y,float rotate=0,float sx=1,float sy=1){
            var save=g.Save();g.TranslateTransform(x,y);
            if(rotate!=0)g.RotateTransform(rotate);
            g.ScaleTransform(sx,sy);return save;
        }
        void Glow(float x,float y,float rx,float ry,int color,int opacity){
            using(var p=new GraphicsPath()){
                p.AddEllipse(x-rx,y-ry,rx*2,ry*2);
                using(var b=new PathGradientBrush(p)){
                    b.CenterPoint=new PointF(x,y);b.CenterColor=Color.FromArgb(opacity,C(color));
                    b.SurroundColors=new[]{Color.FromArgb(0,C(color))};g.FillPath(b,p);
                }
            }
        }
        // Every skirt uses the same star map, even in the seated poses.
        void Skirt(){
            const string hem="M92 246 Q135 260 178 246 Q206 266 220 301 Q195 319 145 321 Q96 318 51 292 Q70 260 92 246 Z";
            using(var shape=Path(hem)){
                var keep=g.Save();
                g.SetClip(shape,CombineMode.Intersect);
                using(var b=new LinearGradientBrush(new PointF(0,245),new PointF(0,325),C(0x171633),C(0x514092)))g.FillPath(b,shape);
                Glow(86,287,40,47,0x5357c9,204);Glow(189,301,37,48,0x445fc6,200);
                Glow(126,312,51,23,0xb656d6,160);Glow(157,295,41,20,0xce64de,150);
                Glow(173,279,28,21,0xc45eda,164);Glow(98,297,28,16,0xa94ed0,132);
                Glow(168,287,21,14,0xff91d6,132);Glow(148,305,13,28,0xee86f6,115);
                Glow(109,285,23,11,0x8564cf,155);Glow(211,300,17,45,0x171d55,195);
                for(int i=1;i<138;i++){
                    int x=52+(i*79+i*i*23)%169,y=252+(i*43+i*i*5)%71;
                    float r=i%12==1?1.12f:i%3==0?.77f:.49f;
                    E(0xffeeff,x,y,r,r,66+i*59%152);
                }
                Star(80,285,2);Star(109,302,2.4f);Star(165,286,2.6f);
                Star(191,294,1.9f);Star(148,311,1.7f);Star(133,276,1.7f);
                F(0x201c46,"M89 248 Q129 277 194 255 L188 245 Z");
                L("M97 255 Q75 275 66 302 M112 260 Q96 282 92 312 M129 264 Q122 290 122 320 M142 266 L146 322 M154 264 Q164 283 166 321 M169 260 Q186 283 190 317 M182 255 Q206 277 210 310",1.9f,0x17142c);
                g.Restore(keep);
                Outline(shape,2.6f,Ink);
            }
        }
        void Star(float x,float y,float r){
            var save=Local(x,y,0,r,r);
            F(0xfff5ff,"M0 -1.65 L0.23 -0.22 L1.13 0 L0.23 0.22 L0 1.65 L-0.23 0.22 L-1.13 0 L-0.23 -0.22 Z");
            g.Restore(save);
        }
        void Top(bool mirror=false){
            P(Skin,"M122 126 L151 126 L154 150 L173 158 Q145 193 100 160 L120 150 Z");
            F(Shade,"M122 127 L151 127 L153 145 Q133 158 120 148 Z");
            P(Shirt,"M103 153 Q111 151 115 152 Q132 171 157 152 Q176 151 186 163 Q197 177 205 198 L190 211 L183 206 Q183 219 174 225 L172 232 L178 239 L174 241 L185 254 Q143 281 89 254 L99 241 L95 235 L100 233 Q90 227 85 217 L81 205 L66 200 Q73 172 88 159 Z");
            F(Fold,"M82 201 Q87 219 108 218 Q136 221 159 217 Q180 214 183 197 Q187 221 169 225 L174 230 Q152 224 136 229 Q112 222 101 229 Q81 221 82 201 Z");
            F(0xf1eff6,"M85 201 Q94 209 115 209 Q101 212 91 210 Z M133 208 Q166 212 182 199 Q170 216 133 208 Z");
            F(Fold,"M98 234 Q125 248 147 242 L132 249 Z M172 235 L158 245 L176 239 Z M102 248 Q113 258 135 261 Q110 262 96 254 Z M71 199 L81 184 L79 201 Z M189 175 L202 198 L191 205 Z");
            L("M113 153 Q134 176 160 153 M92 177 Q74 195 87 218 M179 174 Q192 191 181 213",1.8f);
            var text=Local(137,190,0,mirror?-1:1,1);
            using(var p=new GraphicsPath())
            using(var family=new FontFamily("Arial"))
            using(var fill=new SolidBrush(C(0x18131c))){
                p.AddString("ASTRA 6",family,(int)FontStyle.Bold,14.4f,PointF.Empty,StringFormat.GenericTypographic);
                var r=p.GetBounds();g.TranslateTransform(-r.X-r.Width*.5f,-r.Y-r.Height*.5f);
                g.FillPath(fill,p);
            }
            g.Restore(text);
        }
    }
}
