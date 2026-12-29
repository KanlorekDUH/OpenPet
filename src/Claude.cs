using System.Drawing;

namespace OpenPet
{
    internal sealed class Claude : SpriteSet
    {
        internal Claude():base("Claude"){}
        static readonly int[] Greeting={8,9,10,9,12,8,12,8};
        static readonly int[] Victory={13,14,14,13,13,14,52,15,52,15};

        internal override int Select(string state,double t,bool left){
            int k=Tick(t);
            if(state=="attention"||state=="attention_urgent")return Greeting[k%Greeting.Length];
            // Claude finishes by adjusting the corner of her glasses.
            if(state=="done")return k<Victory.Length?Victory[k]:15;
            if(state=="surprised")return k==0?13:k<3?14:k%8<4?52:15;
            return FrameId(state,t,left);
        }

        protected override void DecodePat(){
            Sheet("Pat",b=>{
                for(int i=0;i<8;i++)Art[PatBase+i]=new Cel(b,i,208,500,.59f);
            });
        }
        protected override void Decode(int id){
            if(id<=7||id==11){
                Sheet("Idle",b=>{
                    Art[0]=new Cel(b,0,208,499,.588f);
                    var eyes=new Rectangle(178,76,69,27);
                    Art[1]=new Cel(Art[0],b,1,eyes);
                    Art[2]=new Cel(Art[0],b,2,eyes);
                    Art[3]=new Cel(Art[0],b,3,new Rectangle(202,103,24,15));
                    Art[5]=new Cel(b,4,208,499,.588f);
                    Art[6]=new Cel(Art[5],b,5,new Rectangle(178,70,69,31));
                    Art[7]=new Cel(b,6,208,499,.588f);
                    Art[11]=new Cel(b,7,208,499,.588f);
                });
            }else if(id<=15||id==52){
                Sheet("Cheer",b=>{
                    for(int i=0;i<3;i++)Art[8+i]=new Cel(b,i,208,502,.585f);
                    Art[12]=new Cel(b,3,208,502,.585f);
                    Art[13]=new Cel(b,4,208,502,.58f);
                    Art[14]=new Cel(b,5,208,502,.577f);
                    Art[52]=new Cel(b,6,208,502,.577f);
                    Art[15]=new Cel(b,7,208,502,.577f);
                });
            }else if(id<=20){
                Sheet("Keys",b=>{
                    Art[16]=new Cel(b,0,192,497,.435f);
                    for(int i=1;i<=3;i++)
                        Art[16+i]=new Cel(Art[16],b,i,new Rectangle(80,299,124,71));
                    Art[20]=new Cel(Art[16],b,4,new Rectangle(143,123,110,43),0,1);
                });
            }else if(id<=27){
                Sheet("Rest",b=>{
                    // Offset the tile boundaries to include the outstretched sneakers.
                    Art[21]=new Cel(b,1,197,501,.44f,-15);
                    Art[23]=new Cel(b,0,197,501,.44f);
                    Art[24]=new Cel(b,2,186,465,.55f,-15);
                    Art[25]=new Cel(b,3,186,465,.55f,-15);
                    Art[26]=new Cel(b,6,187,500,.44f,-9);
                    Art[27]=new Cel(b,5,187,500,.44f,-9);
                });
            }else if(id<=31||id==53||id==54){
                Sheet("Carry",b=>{
                    const float scale=(305-PinY)/(495-130);
                    Art[28]=new Cel(b,0,197,130,scale);
                    Art[53]=new Cel(b,1,197,130,scale);
                    Art[54]=new Cel(b,2,197,130,scale);
                    Art[29]=new Cel(b,4,197,130,scale);
                    var eyes=new Rectangle(164,89,79,29);
                    Art[30]=new Cel(Art[29],b,5,eyes);
                    Art[31]=new Cel(Art[29],b,0,eyes);
                });
            }else if(id<=39){
                Sheet("Walk",b=>{
                    // The middle stride crosses the grid line with its leading shoe.
                    for(int i=0;i<8;i++)
                        Art[32+i]=new Cel(b,i,i%4==0?192:160,495,.597f,i%4==0?0:-24);
                });
            }else if(id<=47){
                Sheet("Wall",b=>{
                    for(int i=0;i<8;i++){
                        int shift=i%4==3?-32:0;
                        Art[40+i]=new Cel(b,i,192+shift,500,.59f,shift);
                    }
                });
            }else{
                Sheet("Grip",b=>{
                    int[] center={192,179,174,181};
                    for(int i=0;i<4;i++)Art[48+i]=new Cel(b,i,center[i],486,.595f);
                });
            }
        }
    }
}
