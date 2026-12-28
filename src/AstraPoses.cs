namespace OpenPet
{
    internal sealed partial class AstraArt
    {
        void CrossedLegs(){
            P(Skin,"M73 287 Q50 267 22 291 Q9 318 39 333 L126 371 L226 330 Q271 323 251 288 L202 278 L143 326 Z");
            P(Sock,"M132 354 C153 309 214 270 241 282 Q280 294 255 334 Q213 382 87 385 L78 351 Z",2.7f);
            F(0x3c3341,"M181 310 Q229 269 248 295 Q229 282 181 310 Z");
            BootShape(84,367,90,false);
            P(Sock,"M99 313 Q132 343 192 350 L186 384 Q110 394 38 354 Q-6 332 7 299 Q27 254 99 313 Z",2.7f);
            F(0x3a323e,"M12 312 Q26 268 88 313 Q30 288 12 312 Z");
            L("M61 299 Q73 315 75 331 M111 371 Q94 353 63 351",1.3f,0x211c28);
            BootShape(191,366,-90,true);
        }
        void Laptop(int frame){
            P(0x55546b,"M62 301 L176 284 L266 311 L140 332 L64 311 Z",2.5f);
            P(0x242638,"M66 303 L146 322 L263 302 L266 311 L140 333 L64 311 Z",2);
            L("M95 301 L155 308 M102 296 L169 304 M109 292 L174 300",2.3f,0x292739);
            // The screen, face, skirt, knees and light sources never change
            // while typing. The four key poses have distinct fingertip contours.
            P(Skin,"M184 201 L199 195 Q232 233 237 267 L209 273 L185 236 Z");
            bool down=frame==0||frame==2||frame==4;
            int y=down?0:-6;
            P(Skin,"M73 195 L90 203 Q77 234 68 255 L119 "+(280+y)+" L111 "+(297+y)+" Q61 282 42 264 Q37 252 54 223 Z");
            F(Shade,"M63 212 L70 199 L87 204 L84 214 Z M43 259 Q54 265 76 274 L58 271 Z");
            var a=Local(109,285+y,frame==2?-6:frame==3?6:0);
            P(Skin,"M-5 -9 L8 -7 Q17 -11 24 -8 L31 -6 Q34 -2 29 -1 L22 -2 L34 3 Q36 8 31 8 L23 4 L30 10 Q31 15 26 15 L17 9 L24 16 Q24 21 19 20 L11 13 L16 18 Q16 22 11 22 L1 13 L-5 12 L-12 8 Z",1.85f);
            F(Skin,"M-15 4 L-5 -7 L2 -5 L-3 10 Z");
            L("M7 2 L13 3 M1 5 L5 7",1.15f,0xd18c84);
            g.Restore(a);
            Gradient("M140 326 L168 235 Q170 228 179 226 L272 216 Q283 215 281 226 L256 306 Z",0x46465a,0x252535,211,329,2.95f);
            L("M145 318 L172 237 Q174 232 181 231 L272 221",1.6f,0x696982);
            F(0xc8bcff,"M210 257 L213 267 L222 270 L212 272 L208 282 L206 272 L196 270 L206 267 Z");
            E(0xeee7ff,219,259,1.8f,1.8f);
        }
        void Rest(int id){
            Mane(false);
            Skirt();Top();
            if(id<=20){
                CrossedLegs();
                Head(id==20?"blink":"smile",3,5);
                Laptop(id-16);
            }else{
                CrossedLegs();
                P(Skin,"M73 194 L92 204 Q87 235 74 257 Q90 271 131 282 L125 300 Q62 295 49 266 Q44 244 73 194 Z");
                P(Skin,"M183 198 L199 194 Q225 242 219 268 Q199 291 141 300 L137 282 Q181 263 194 255 Z");
                Hand("paw",121,290,87,true,.94f);
                Hand("paw",146,290,-87,false,.94f);
                var a=Local(0,id==21?9:5);
                Head(id==23?"smile":"sleep",0,id==23?0:12);
                g.Restore(a);
            }
        }
        void Tumble(int id){
            bool falling=id<26;
            Mane(falling);
            if(id==27){
                P(Skin,"M187 192 Q225 250 251 333 L238 345 Q202 294 181 216 Z");
                Hand("loose",245,338,123);
            }
            Skirt();Top();
            P(Skin,"M63 290 L175 289 Q217 310 187 344 Q147 369 99 345 L58 322 Z");
            F(Shade,"M97 340 Q152 366 193 329 Q169 364 106 348 Z");
            P(Sock,"M101 326 Q68 302 56 280 Q43 300 18 309 L-17 292 Q7 247 37 232 Q76 223 122 287 Z",2.6f);
            BootShape(0,296,49,false);
            P(Sock,"M124 341 Q95 329 89 289 Q87 305 59 321 L27 301 Q43 230 86 237 Q118 238 150 295 Q167 330 124 341 Z",2.6f);
            F(0x3a3242,"M57 287 Q79 216 122 268 Q83 241 57 287 Z");
            L("M89 289 Q90 277 87 269",1.6f);
            BootShape(43,305,47,true);
            if(falling||id==26)BothUp(id!=26,false);
            Head(id==26?"ouch":id==27?"pout":"shock",id==27?-2:0,id==25?-6:0);
        }
        void RailArm(bool right,bool hanging,int offset){
            var a=Local(right?272:0,0,0,right?-1:1,1);
            if(hanging){
                P(Skin,"M81 169 L68 195 Q40 142 44 85 L"+(46+offset)+" -33 L"+(66+offset)+" -33 L69 83 Q67 121 81 169 Z");
                Hand("paw",56+offset,-33,0);
            }else{
                P(Skin,"M77 172 L68 195 Q38 188 13 145 Q10 131 18 66 L37 64 L40 123 Z");
                Hand("paw",27,65,-10);
            }
            g.Restore(a);
        }
        void WallArms(int phase){
            int high=phase==0?40:phase==1?63:phase==2?94:64;
            int low=phase==0?175:phase==1?152:phase==2?161:187;
            P(Skin,"M80 167 L68 195 Q23 172 -8 "+(high+27)+" L-15 "+high+" L4 "+high+" Q38 134 80 167 Z");
            Hand("open",-5,high,-19,false,.96f);
            P(Skin,"M181 202 L194 203 Q168 243 133 232 L-14 "+(low+11)+" L-6 "+(low-9)+" L127 208 Q155 215 181 202 Z");
            Hand("open",-10,low,-5,false,.95f);
        }
        void PaintStanding(int id,bool mirrored){
            Mane(false);
            if(id>=32&&id<48)Legs(id%4,id>=40);
            else Stance();
            if(id<=3||id>=8&&id<=10||id==15||id>=32&&id<40||id==28)LowArm(false);
            if(id==3||id==28||id>=32&&id<40)LowArm(true);
            if(id==4)HipArm();
            Skirt();Top(mirrored);
            string mood="smile";int look=0,tilt=0;
            if(id<=4){
                if(id!=3&&id!=4)PawArm(false);
                mood=id==1?"blink":id==3||id==2?"smile":"tongue";
                look=id==3||id==2?0:4;tilt=id==4?5:-3;
                if(id==4)Hand("paw",185,251,-121,true,.95f);
            }else if(id==5||id==6){
                Ponder();mood=id==6?"blink":"think";look=-4;tilt=-8;
            }else if(id==7){
                BothUp(false,true);mood="ouch";tilt=6;
            }else if(id<=10){
                mood=id==10?"wink":"tongue";tilt=-4;
            }else if(id<=12){
                Thanks();mood=id==11?"happy":"smile";
            }else if(id<=14){
                BothUp(id==14,true);mood="happy";
            }else if(id==15){
                mood="wink";
            }else if(id>=28&&id<=31){
                if(id!=28)Hug();
                mood=id==30?"sulk":"pout";look=id==31?0:4;tilt=2;
            }else if(id<40){
                mood=id%4==2?"tongue":"smile";look=-4;
            }else if(id<48){
                WallArms(id%4);look=-4;mood="think";tilt=-6;
            }else{
                int phase=id-48;
                RailArm(false,phase!=3,phase==2?22:-7);
                RailArm(true,phase!=1,phase==0?21:-5);
                mood=phase==0||phase==2?"smile":"think";look=phase==3?3:-3;
            }
            Head(mood,look,tilt,id>=28&&id<=31);
            if(id==4)PawArm(true);
            if(id==15)PawArm(false,true);
            if(id>=8&&id<=10)WaveArm(id-8);
        }
        internal void Paint(int id){
            bool mirror=id>=44&&id<48||id>=36&&id<40;
            float size=id>=48?.475f:.53f;
            int baseline=id>=16&&id<=23?389:id>=24&&id<=27?367:555;
            g.TranslateTransform(160,305);
            g.ScaleTransform(mirror?-size:size,size);
            g.TranslateTransform(-136,-baseline);
            if(id>=16&&id<=23)Rest(id);
            else if(id>=24&&id<=27)Tumble(id);
            else PaintStanding(id,mirror);
        }
    }
}
