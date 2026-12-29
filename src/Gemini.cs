using System.Drawing;

namespace OpenPet
{
    internal sealed class Gemini : SpriteSet
    {
        internal Gemini():base("Gemini"){}
        static readonly int[] Greeting={8,9,12,10,12,9,12,9};
        static readonly int[] Victory={13,14,14,13,13,14,14,52,15,52};

        // An open-hand wave, a peace sign and a one-way arm fold distinguish
        // her timing from Astra's without changing the shared movement clock.
        internal override int Select(string state,double t,bool left){
            int k=Tick(t);
            if(state=="attention"||state=="attention_urgent")return Greeting[k%Greeting.Length];
            if(state=="done")return k<Victory.Length?Victory[k]:15;
            if(state=="surprised")return k%8<3?52:15;
            if(state=="idle"&&k%24>=19&&k%24<22)return 3;
            if(Carried(state)){
                if(k<3)return k==0?28:k==1?53:54;
                return k%15==10?30:k%15>10?31:29;
            }
            return FrameId(state,t,left);
        }

        protected override void Decode(int id){
            if(id<=7||id==11){
                Sheet("Idle",b=>{
                    Art[0]=new Cel(b,0,195,494,.592f);
                    var eyes=new Rectangle(162,81,73,30);
                    Art[1]=new Cel(Art[0],b,1,eyes);
                    Art[2]=new Cel(Art[0],b,2,eyes);
                    Art[3]=new Cel(Art[0],b,3,new Rectangle(183,109,32,17));
                    Art[5]=new Cel(b,4,195,495,.592f);
                    Art[6]=new Cel(Art[5],b,5,new Rectangle(156,51,83,79));
                    Art[7]=new Cel(b,6,196,495,.592f);
                    Art[11]=new Cel(b,7,196,494,.592f);
                });
            }else if(id<=15||id==52){
                Sheet("Cheer",b=>{
                    Art[8]=new Cel(b,0,204,477,.61f);
                    Art[9]=new Cel(b,1,192,477,.61f);
                    Art[10]=new Cel(b,2,178,477,.61f);
                    Art[12]=new Cel(b,3,165,477,.61f);
                    Art[13]=new Cel(b,4,210,494,.59f);
                    Art[14]=new Cel(b,5,193,495,.59f);
                    Art[15]=new Cel(b,7,166,497,.59f);
                    Art[52]=new Cel(b,6,179,496,.59f);
                });
            }else if(id<=20){
                Sheet("Keys",b=>{
                    Art[16]=new Cel(b,0,192,495,.437f);
                    for(int i=1;i<=3;i++)
                        Art[16+i]=new Cel(Art[16],b,i,new Rectangle(78,294,144,82));
                    Art[20]=new Cel(Art[16],b,4,new Rectangle(146,125,104,38));
                });
            }else if(id<=27){
                Sheet("Rest",b=>{
                    Art[21]=new Cel(b,1,195,499,.445f);
                    Art[23]=new Cel(b,0,195,499,.445f);
                    Art[24]=new Cel(b,2,193,463,.55f);
                    Art[25]=new Cel(b,3,193,463,.55f);
                    Art[26]=new Cel(b,4,194,500,.44f);
                    Art[27]=new Cel(b,5,194,500,.44f);
                });
            }else if(id<=31||id==53||id==54){
                Sheet("Carry",b=>{
                    const float scale=(305-PinY)/(490-127);
                    Art[28]=new Cel(b,0,195,127,scale);
                    Art[53]=new Cel(b,1,195,127,scale);
                    Art[54]=new Cel(b,2,195,127,scale);
                    Art[29]=new Cel(b,4,195,127,scale);
                    Art[30]=new Cel(Art[29],b,6,new Rectangle(155,76,80,40));
                    Art[31]=new Cel(Art[29],b,7,new Rectangle(155,76,80,40));
                });
            }else if(id<=39){
                Sheet("Walk",b=>{
                    int[] center={195,175,175,175,191,180,172,173};
                    int[] sole={482,486,482,486,483,483,483,487};
                    for(int i=0;i<8;i++)Art[32+i]=new Cel(b,i,center[i],sole[i],.592f);
                });
            }else if(id<=47){
                Sheet("Wall",b=>{
                    int[] center={192,192,160,160,192,185,167,169};
                    for(int i=0;i<8;i++)Art[40+i]=new Cel(b,i,center[i],503,.58f);
                });
            }else{
                Sheet("Grip",b=>{
                    int[] center={201,208,198,207};
                    for(int i=0;i<4;i++)Art[48+i]=new Cel(b,i,center[i],490,.59f);
                });
            }
        }
    }
}
