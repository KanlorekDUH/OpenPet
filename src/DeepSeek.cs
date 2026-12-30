using System.Drawing;

namespace OpenPet
{
    internal sealed class DeepSeek : SpriteSet
    {
        internal DeepSeek():base("DeepSeek"){}
        static readonly int[] Greeting={8,9,10,9,8,12,8,12};
        static readonly int[] Victory={13,14,14,13,14,14,52,15,52,15};

        internal override int Select(string state,double t,bool left){
            int k=Tick(t);
            if(state=="attention"||state=="attention_urgent")return Greeting[k%Greeting.Length];
            // Hold the raised finger once the two little hops have finished.
            if(state=="done")return k<Victory.Length?Victory[k]:15;
            if(state=="surprised")return k==0?13:k<3?14:k==3?52:15;
            return FrameId(state,t,left);
        }

        protected override void DecodePat(){
            Sheet("Pat",b=>{
                for(int i=0;i<8;i++)Art[PatBase+i]=new Cel(b,i,196,496,.59f);
            });
        }
        protected override void Decode(int id){
            if(id<=7||id==11){
                Sheet("Idle",b=>{
                    // Register the blink and sideways glance to the first face.
                    Art[0]=new Cel(b,0,202,501,.58f);
                    var eyes=new Rectangle(162,70,78,23);
                    Art[1]=new Cel(Art[0],b,1,eyes,-12);
                    Art[2]=new Cel(Art[0],b,2,eyes,-11);
                    Art[3]=new Cel(Art[2],b,3,new Rectangle(189,95,24,16),-11);
                    Art[5]=new Cel(b,4,202,501,.58f);
                    Art[6]=new Cel(Art[5],b,5,new Rectangle(159,71,78,23),-8);
                    Art[7]=new Cel(b,6,190,501,.58f);
                    Art[11]=new Cel(b,7,190,501,.58f);
                });
            }else if(id<=15||id==52){
                Sheet("Cheer",b=>{
                    for(int i=0;i<3;i++)Art[8+i]=new Cel(b,i,199,498,.585f);
                    Art[12]=new Cel(b,3,199,498,.585f);
                    Art[13]=new Cel(b,4,200,500,.58f);
                    Art[14]=new Cel(b,5,200,500,.58f);
                    Art[52]=new Cel(b,6,200,500,.58f);
                    Art[15]=new Cel(b,7,200,500,.58f);
                });
            }else if(id<=20){
                Sheet("Keys",b=>{
                    Art[16]=new Cel(b,0,192,497,.455f);
                    // The typing arm moves all the way up to the sleeve.
                    for(int i=1;i<=3;i++)
                        Art[16+i]=new Cel(Art[16],b,i,new Rectangle(72,251,133,115));
                    Art[20]=new Cel(Art[16],b,4,new Rectangle(136,120,110,35));
                });
            }else if(id<=27){
                Sheet("Rest",b=>{
                    Art[21]=new Cel(b,1,192,494,.455f);
                    Art[23]=new Cel(b,0,192,494,.455f);
                    Art[24]=new Cel(b,2,186,463,.55f);
                    Art[25]=new Cel(b,3,186,463,.55f);
                    Art[26]=new Cel(b,6,185,499,.45f,-5);
                    Art[27]=new Cel(b,5,185,499,.45f,-5);
                });
            }else if(id<=31||id==53||id==54){
                Sheet("Carry",b=>{
                    const float scale=(305-PinY)/(494-129);
                    Art[28]=new Cel(b,0,193,129,scale);
                    Art[53]=new Cel(b,1,193,129,scale);
                    Art[54]=new Cel(b,2,193,129,scale);
                    Art[29]=new Cel(b,4,193,129,scale);
                    var eyes=new Rectangle(154,77,76,25);
                    Art[30]=new Cel(Art[29],b,5,eyes);
                    Art[31]=new Cel(Art[29],b,0,eyes);
                });
            }else if(id<=39){
                Sheet("Walk",b=>{
                    // Align on the torso, not on the offset tail or leading shoe.
                    int[] shift={0,-32,-32,-32,0,-16,-32,-32};
                    for(int i=0;i<8;i++)
                        Art[32+i]=new Cel(b,i,i%4==0?192:160,494,.60f,shift[i]);
                });
            }else if(id<=47){
                Sheet("Wall",b=>{
                    int[] center={192,190,170,157,192,176,160,139};
                    for(int i=0;i<8;i++)Art[40+i]=new Cel(b,i,center[i],496,.60f);
                });
            }else{
                Sheet("Grip",b=>{
                    for(int i=0;i<4;i++)Art[48+i]=new Cel(b,i,192,488,.595f);
                });
            }
        }
    }
}
