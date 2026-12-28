namespace OpenPet
{
    internal sealed partial class AstraArt
    {
        // Hand model: palm at the origin, four fingers towards -Y, thumb on +X.
        // Mirroring changes handedness; no text is reflected with the hand.
        void Hand(string pose,float x,float y,float angle,bool flip=false,float size=1){
            var hand=Local(x,y,angle,flip?-size:size,size);
            switch(pose){
                case "open":
                    P(Skin,"M-8 3 Q-15 -6 -15 -14 L-21 -23 Q-21 -28 -17 -26 L-10 -18 L-14 -32 Q-13 -37 -9 -34 L-4 -21 L-4 -37 Q-1 -42 2 -37 L3 -21 L7 -34 Q11 -38 13 -33 L10 -15 L17 -20 Q24 -21 19 -15 L12 -6 L8 3 Z",1.9f);
                    L("M10 -15 Q5 -11 5 -7 M-8 -14 L-3 -13",1.25f,0xcb8d86);
                    break;
                case "loose":
                    P(Skin,"M-7 3 Q-10 -5 -10 -12 L-12 -22 Q-11 -27 -8 -23 L-5 -16 L-7 -29 Q-6 -33 -3 -30 L0 -18 L-1 -32 Q1 -36 4 -32 L5 -18 L6 -29 Q9 -33 11 -28 L11 -13 Q13 -20 17 -17 Q19 -15 15 -7 L8 3 Z",1.8f);
                    break;
                case "peace":
                    P(Skin,"M-8 4 Q-16 -5 -13 -14 Q-13 -19 -7 -18 L-12 -34 Q-12 -39 -7 -37 L1 -21 L8 -38 Q13 -40 13 -34 L8 -14 Q17 -13 13 -5 L8 4 Z",1.9f);
                    L("M-12 -13 Q-9 -19 -6 -11 Q-4 -6 -9 -7 M-7 -17 Q-4 -20 -1 -14 L0 -10 L-5 -10 M11 -12 L2 -14 Q-3 -12 3 -8 L6 -7",1.5f);
                    break;
                case "point":
                    P(Skin,"M-8 3 Q-16 -5 -12 -15 Q-11 -19 -7 -17 Q-4 -22 1 -18 L3 -33 Q6 -39 10 -34 L9 -13 Q16 -13 13 -6 L7 4 Z",1.9f);
                    L("M-7 -17 L-5 -10 M-2 -18 L0 -11 M11 -12 Q7 -14 2 -13 Q0 -10 6 -7",1.5f);
                    break;
                default:
                    P(Skin,"M-9 4 Q-16 -7 -14 -16 Q-13 -21 -9 -20 Q-7 -27 -2 -24 Q1 -30 6 -25 Q13 -26 13 -17 Q19 -17 15 -8 L8 4 Z",2);
                    L("M-9 -20 Q-3 -14 -7 -11 Q-11 -9 -12 -15 M-2 -24 Q5 -14 -1 -13 Q-4 -13 -6 -17 M6 -25 Q11 -16 7 -15 Q3 -14 2 -17 M13 -17 L8 -13 Q2 -12 3 -8 Q7 -5 11 -8",1.55f);
                    break;
            }
            // Join the hand to the wrist without an interior outline.
            E(Skin,0,2,6.65f,3.8f);
            g.Restore(hand);
        }
        void LowArm(bool left){
            var a=Local(left?272:0,0,0,left?-1:1,1);
            P(Skin,"M178 192 L197 185 Q201 215 210 231 Q218 250 237 310 L220 315 Q198 276 185 242 L172 209 Z");
            F(Shade,"M177 209 L198 192 L201 205 L182 219 Z M187 239 Q196 256 210 282 L193 258 Z");
            Hand("loose",229,312,166,false,.96f);
            g.Restore(a);
        }
        void PawArm(bool up,bool peace=false){
            if(up){
                P(Skin,"M79 205 L89 211 Q79 242 54 238 Q40 235 47 217 L77 165 L94 175 Z");
                L("M79 205 L74 216",1.9f);
                Hand("paw",85,169,20);
            }else{
                P(Skin,"M71 193 L87 211 Q85 235 72 244 Q63 251 54 238 Q48 225 51 206 L49 178 L65 175 Q73 194 74 212 Z");
                F(Shade,"M73 221 Q72 194 62 184 Q72 192 76 209 Z");
                Hand(peace?"peace":"paw",57,179,peace?3:12);
            }
        }
        void HipArm(){
            P(Skin,"M183 187 L196 182 Q231 209 235 224 Q236 237 190 259 L177 246 Q189 233 207 224 L179 207 Z");
            F(Shade,"M200 220 L211 224 L198 232 L206 224 Z");
        }
        void WaveArm(int phase){
            P(Skin,"M78 187 L87 210 Q58 240 44 227 Q35 215 33 155 L51 153 L60 199 Z");
            Hand("open",42,154,phase==0?-20:phase==1?0:24);
        }
        void Hug(){
            P(Skin,"M74 193 L89 197 L100 220 Q126 207 163 215 L166 229 Q98 253 83 234 Q74 225 74 193 Z");
            Hand("paw",163,221,69,false,.92f);
            P(Skin,"M181 198 L198 193 Q201 224 188 235 Q177 248 110 221 L115 204 L168 212 Z");
            Hand("paw",111,213,-69,true,.97f);
        }
        void BothUp(bool high,bool closed){
            for(int i=0;i<2;i++){
                var a=Local(i==0?0:272,0,0,i==0?1:-1,1);
                if(high){
                    P(Skin,"M84 174 L69 195 Q42 183 15 105 L33 99 Q54 141 84 174 Z");
                    Hand(closed?"paw":"open",24,102,-22);
                }else{
                    P(Skin,"M83 171 L72 195 Q29 189 5 163 L14 147 Q48 159 83 171 Z");
                    Hand(closed?"paw":"open",10,155,-57);
                }
                g.Restore(a);
            }
        }
        void Thanks(){
            for(int i=0;i<2;i++){
                var a=Local(i==0?0:272,0,0,i==0?1:-1,1);
                P(Skin,"M76 192 Q68 213 72 229 Q79 246 100 225 L130 187 L114 177 L92 198 L86 190 Z");
                Hand("paw",121,181,31,i==1,.88f);
                g.Restore(a);
            }
        }
        void Ponder(){
            P(Skin,"M179 196 L194 188 Q205 227 187 237 Q175 244 112 232 L115 215 L171 213 Z");
            Hand("paw",113,224,-78,true,.93f);
            P(Skin,"M73 195 L84 193 L95 200 L127 152 L140 164 Q107 234 88 232 Q76 230 73 195 Z");
            Hand("point",133,158,10,false,.94f);
        }
        void BootShape(float x,float y,float tilt,bool right){
            var a=Local(x,y,tilt,right?-1:1,1);
            P(Boot,"M-17 0 L16 0 Q20 9 15 16 L19 35 L21 54 Q6 66 -21 57 Q-29 54 -26 43 L-19 25 L-20 14 Z",2.5f);
            F(0x463952,"M-18 17 L3 18 L-4 28 L4 29 L-6 34 L7 40 Q-12 36 -21 44 Z");
            P(0x211c2b,"M-26 48 Q-12 57 20 48 L21 56 Q6 65 -21 58 Q-27 56 -26 48 Z",1.95f);
            P(Boot,"M-18 -6 Q-3 0 17 -3 L17 11 Q9 18 -19 11 L-22 8 Z",2.2f);
            L("M-17 21 L-7 24 M-20 30 Q-14 32 -9 31",1.6f,0x231d2e);
            g.Restore(a);
        }
        void Stance(){
            P(Skin,"M67 277 Q50 319 78 362 L135 385 L197 363 Q216 322 203 281 Z");
            F(Shade,"M64 292 L201 302 L205 326 Q117 323 63 306 Z");
            L("M139 310 L141 369",2);
            P(Sock,"M78 351 Q103 321 141 344 Q176 359 204 341 Q200 374 180 401 Q172 409 178 426 Q183 446 160 500 L128 500 Q126 468 132 445 L132 416 Q123 445 103 493 L72 487 Q68 446 92 414 Q100 403 91 387 Z",2.7f);
            F(0x352e39,"M90 350 Q105 342 118 347 Q125 370 123 387 Q115 357 90 350 Z M150 357 L160 362 Q153 393 146 404 Z M92 426 Q81 465 84 479 Q76 462 92 426 Z M142 415 Q148 436 141 474 Q139 443 142 415 Z");
            L("M140 344 Q146 378 132 416 M132 417 L127 409 M141 415 Q149 406 155 407 M101 410 L108 404",1.8f,0x1c1822);
            BootShape(89,490,-8,false);BootShape(144,496,3,true);
        }
        void Legs(int step,bool wall){
            // Two different silhouettes per stride and two passing poses.
            for(int i=0;i<2;i++){
                var a=Local(i==0?0:272,0,0,i==0?1:-1,1);
                int phase=(step+2*i)%4;
                P(Skin,"M67 276 Q55 320 79 365 L133 370 Q150 306 132 279 Z");
                if(phase==0||wall&&phase==1){
                    if(wall){
                        P(Sock,"M75 340 Q103 310 135 346 Q120 391 84 418 Q60 439 48 480 L12 466 Q13 414 51 382 Z");
                        F(0x3e3548,"M31 423 Q29 436 26 453 Q18 439 31 423 Z");
                        BootShape(30,472,27,false);
                    }else{
                        P(Sock,"M70 340 Q101 310 135 346 Q126 406 84 451 L52 493 L22 479 Q29 434 63 412 Q71 407 70 396 L61 367 Q56 349 70 340 Z");
                        BootShape(34,480,16,false);
                    }
                }else if(phase==1){
                    P(Sock,"M73 344 Q106 318 139 346 L129 391 Q118 441 113 493 L78 493 Q67 456 84 415 Q91 405 85 389 Z");
                    BootShape(96,494,0,false);
                }else if(phase==2||wall){
                    P(Sock,"M74 347 Q101 319 138 343 Q141 390 121 411 L111 445 L77 439 Q71 408 88 387 Z");
                    BootShape(94,439,-18,false);
                }else{
                    P(Sock,"M73 345 Q98 317 138 341 L122 401 Q125 450 95 473 L64 456 Q68 416 86 402 Z");
                    BootShape(81,463,8,false);
                }
                g.Restore(a);
            }
        }
    }
}
