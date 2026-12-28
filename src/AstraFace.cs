namespace OpenPet
{
    internal sealed partial class AstraArt
    {
        void Mane(bool tossed){
            // Main silhouette and two outer ringlets, behind the shoulders.
            Gradient("M131 58 C78 55 78 96 53 116 C20 141 35 159 14 178 C-4 201 20 227 24 238 C-11 275 21 304 43 294 Q30 328 57 341 Q47 325 80 314 Q58 349 89 347 L165 340 Q218 355 227 314 Q223 299 246 304 Q243 292 238 285 C268 297 271 266 250 245 C275 220 257 185 231 167 Q258 174 258 201 C279 155 221 135 205 119 Q186 57 131 58 Z",Deep,0x62162e,121,348,2.9f);
            for(int side=0;side<2;side++){
                var a=Local(side==0?0:272,side==0?0:-7,0,side==0?1:-1,1);
                Gradient("M98 82 C89 144 -8 129 16 214 C17 160 69 162 89 122 C63 187 -14 200 26 265 Q22 233 55 215 C27 247 22 281 50 296 C43 273 68 249 71 247 Q54 301 88 313 Q74 257 110 221 L116 109 Z",0x211c29,0x751e37,105,300,1.8f);
                Gradient("M92 106 C87 155 24 153 38 209 Q40 176 77 165 C59 188 52 214 61 235 C60 209 87 198 92 174 Q73 222 89 265 L121 217 L108 105 Z",Hair,0x312040,128,255,1.6f);
                L("M86 89 C62 133 6 132 18 179 M62 221 Q27 248 38 270 M55 280 Q48 307 74 320",2,Deep);
                L("M63 192 Q43 212 36 228 M75 171 L70 181",2.4f,0x573453);
                F(0x80213d,"M26 256 Q21 274 34 281 Q27 273 26 256 Z M47 281 Q50 269 58 263 Q52 275 52 287 Z");
                if(tossed){
                    Gradient("M90 105 C41 159 0 69 -40 128 C-10 98 -34 192 -54 161 C-48 200 -9 182 -7 148 C-6 233 -48 189 -42 171 C-64 226 3 234 28 168 Q55 163 88 135 Z",Hair,0x702137,95,220);
                    L("M79 133 C20 159 -11 81 -44 148 M-29 199 Q4 208 9 146 M65 138 C30 162 25 126 7 131",2,Deep);
                }
                g.Restore(a);
            }
        }
        // Expressions: smile, tongue, blink, wink, ponder, sleep, pout, shock,
        // delight and dismay. Faces share a single hairline and eye baseline.
        void Head(string mood,int look=0,float tilt=0,bool tucked=false){
            var rot=Local(136,128,tilt);g.TranslateTransform(-136,-128);
            for(int k=0;k<2;k++){
                var a=Local(k==0?0:272,0,0,k==0?1:-1,1);
                if(tucked){g.TranslateTransform(98,66);g.RotateTransform(-40);g.TranslateTransform(-98,-66);}
                P(Hair,"M83 86 Q75 65 80 32 Q100 33 126 52 L112 70 Z",2.7f);
                P(0x815799,"M86 78 Q81 60 84 39 L109 61 L107 69 Z",1.3f);
                F(0xa672bb,"M85 42 L91 71 L95 62 L98 64 Z");
                g.Restore(a);
            }
            P(Hair,"M71 130 Q51 133 47 123 Q64 118 72 92 C83 43 122 39 134 44 Q146 37 159 45 Q185 51 203 93 Q209 115 227 118 Q222 127 202 124 Q206 149 219 153 Q205 160 185 142 L163 138 L133 127 L91 145 L62 159 Q75 142 71 130 Z",2.5f);
            P(Skin,"M96 80 Q126 53 172 72 Q190 119 161 135 Q144 143 136 144 Q113 139 103 129 Q86 116 96 80 Z",2.1f);
            F(Shade,"M97 107 Q94 95 104 84 L175 76 L178 103 Q167 92 154 87 Q139 102 140 116 Q130 108 123 95 L95 116 Z");
            Glow(113,122,13,6,0xff8d96,123);Glow(162,122,13,6,0xff8d96,123);
            L("M108 121 L106 124 M113 121 L111 124 M158 121 L156 124 M163 121 L161 124",1,0xe68c97);
            bool pout=mood=="pout";
            bool happy=mood=="happy";
            bool upset=mood=="ouch";
            bool blink=mood=="blink"||mood=="sleep"||mood=="sulk";
            for(int k=0;k<2;k++){
                var eye=Local(k==0?116:158,109,0,k==0?1:-1,1);
                if(upset)L("M-8 -7 L6 2 L-9 7",3.1f);
                else if(happy||(k==1&&mood=="wink"))L("M-10 5 Q0 -7 10 4",3.1f);
                else if(blink){
                    L("M-12 1 Q0 8 10 3",2.8f);L("M-8 3 L-13 5",1.6f);
                }else if(mood=="shock"){
                    E(Ink,0,0,9,10);E(0xffffff,0,0,7.4f,8.5f);E(Hair,1,1,3.8f,5.1f);
                }else{
                    float shift=look*(k==0?1:-1);
                    var e=Local(0,0,pout?11:mood=="think"?-13:-6);
                    F(0xfffdfd,"M-12 -4 L10 -3 Q12 11 2 11 Q-11 11 -12 -4 Z");
                    var iris=Local(shift,0);
                    Gradient("M-5 -4 L6 -4 Q8 5 5 10 Q1 11 -4 10 Q-7 6 -5 -4 Z",0x120f18,0x594457,-5,12,0);
                    E(0x1e1724,1,2,2.7f,5);E(0xffffff,-3,-1,1.5f,1.5f);
                    E(0xbea9c5,3.6f,7,1.2f,.85f);
                    g.Restore(iris);
                    F(Ink,"M-16 -7 L-11 -5 Q-3 -8 11 -4 L11 -1 Q1 -4 -10 -1 L-9 4 L-14 -1 L-17 -2 L-13 -3 Z");
                    L("M-8 9 L-3 10",1.1f,0x774e5a);
                    g.Restore(e);
                }
                if(mood=="shock")L("M-9 -15 Q-4 -21 7 -18",1.7f);
                else if(pout||mood=="sulk")L("M-11 -16 L9 -10",1.9f);
                else L("M-9 -14 Q-3 -18 6 -14",1.55f,0x503240);
                g.Restore(eye);
            }
            var lips=Local(137+look*.9f,128);
            if(mood=="tongue"||mood=="wink"||happy){
                P(0xff9297,"M-2 -1 Q-2 10 3 9 Q8 8 7 -2 Z",1.15f,0x6d3e51);
                L("M-8 -3 Q-5 0 0 -3 Q3 0 8 -3",1.85f);
            }else if(mood=="shock")P(0xd86f85,"M-4 -2 Q0 -9 5 -2 Q5 5 0 5 Q-5 5 -4 -2 Z",1.5f);
            else if(pout||upset||mood=="sulk")L("M-5 1 Q-2 -2 1 0 L5 -1",1.8f);
            else if(mood=="think"||mood=="sleep")E(0x87465a,0,0,2.8f,1.8f);
            else L("M-7 -2 Q-4 2 0 -1 Q4 2 7 -2",1.9f);
            g.Restore(lips);
            // Side locks and an asymmetric fringe stay sharp at 112 px.
            P(Hair,"M145 48 C172 44 188 64 193 87 Q197 109 211 116 Q189 119 176 92 Q191 122 177 146 C175 164 190 170 200 174 Q181 177 168 160 Q165 172 181 189 C155 181 152 151 166 128 Q175 106 156 78 Q146 93 141 115 Q129 110 125 86 L118 101 L119 87 Q102 97 98 114 C114 130 111 146 99 163 Q107 161 115 154 Q107 178 76 185 Q100 166 94 144 Q84 128 83 116 L71 134 Q61 125 71 105 Q52 120 46 112 Q62 106 74 83 Q94 37 133 46 Z",2.2f);
            F(Strand,"M80 91 Q88 63 120 53 Q98 64 86 96 L88 77 Z M121 76 L129 54 L126 71 L135 58 L137 78 L141 66 L142 93 Q134 85 132 75 L128 86 L126 76 Z M149 52 Q180 62 187 93 L168 75 L173 87 Z");
            F(0x443946,"M95 77 L104 69 L102 75 L115 70 L107 79 L105 77 L97 83 Z M133 71 L137 67 L138 73 L134 77 Z M158 70 L170 78 L167 78 L160 75 Z");
            L("M119 56 Q95 68 89 106 M132 49 Q121 63 125 86 M149 59 Q143 90 141 109 M154 68 Q171 81 177 96 M93 113 Q87 133 98 144 M184 97 Q187 119 174 139 M102 128 Q107 138 101 153 M168 121 Q159 138 161 155",1.55f,Deep);
            P(Hair,"M132 50 C107 32 118 9 138 9 C164 7 166 32 144 33 C159 27 154 12 138 15 C120 17 121 35 135 44 Q144 36 156 49 Q144 42 134 56 Z",2);
            L("M124 20 Q129 13 140 12",1.3f,0x52445d);
            g.Restore(rot);
        }
    }
}
