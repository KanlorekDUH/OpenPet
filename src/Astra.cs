using System.Drawing;

namespace OpenPet
{
    internal sealed class Astra : SpriteSet
    {
        internal Astra():base("Astra"){}

        protected override void DecodePat(){
            Sheet("Pat",b=>{
                int[] x={212,204,197,190,212,204,197,190};
                for(int i=0;i<8;i++)
                    Art[PatBase+i]=new Cel(b,i,x[i],i<4?496:492,.59f);
            });
        }
        protected override void Decode(int id){
            if(id<=7||id==11){
                Sheet("Idle",b=>{
                    Art[0]=new Cel(b,0,196,496,.59f);
                    var eyes=new Rectangle(161,88,69,26);
                    Art[1]=new Cel(Art[0],b,1,eyes);
                    Art[2]=new Cel(Art[0],b,2,eyes);
                    Art[3]=new Cel(Art[0],b,3,new Rectangle(183,112,26,17));
                    Art[5]=new Cel(b,4,196,496,.59f);
                    Art[6]=new Cel(Art[5],b,5,new Rectangle(157,84,72,32));
                    Art[7]=new Cel(b,6,196,496,.59f);
                    Art[11]=new Cel(b,7,196,496,.59f);
                });
            }else if(id<=15||id==52){
                Sheet("Cheer",b=>{
                    // Raised paw, beckon, hop, and the final hand-on-hip pose.
                    for(int i=0;i<3;i++)Art[8+i]=new Cel(b,i,197,501,.588f);
                    Art[12]=new Cel(b,3,197,501,.588f);
                    Art[13]=new Cel(b,4,205,502,.588f);
                    Art[14]=new Cel(b,5,199,478,.588f);
                    Art[52]=new Cel(b,6,199,478,.588f);
                    Art[15]=new Cel(b,7,206,502,.588f);
                });
            }else if(id<=20){
                Sheet("Keys",b=>{
                    Art[16]=new Cel(b,0,192,500,.435f);
                    for(int i=1;i<=3;i++)
                        Art[16+i]=new Cel(Art[16],b,i,new Rectangle(88,307,119,72));
                    Art[20]=new Cel(Art[16],b,4,new Rectangle(143,136,114,42));
                });
            }else if(id<=27){
                Sheet("Rest",b=>{
                    // The falling boot crosses the nominal tile boundary by 5px.
                    Art[21]=new Cel(b,1,195,503,.44f,-11);
                    Art[23]=new Cel(b,0,195,503,.44f);
                    Art[24]=new Cel(b,2,181,468,.55f,-11);
                    Art[25]=new Cel(b,3,181,468,.55f,-11);
                    Art[26]=new Cel(b,4,190,501,.44f);
                    Art[27]=new Cel(b,5,190,501,.44f);
                });
            }else if(id<=31||id==53||id==54){
                Sheet("Carry",b=>{
                    const float scale=(305-PinY)/(494-128);
                    Art[28]=new Cel(b,0,194,128,scale);
                    Art[53]=new Cel(b,1,194,128,scale);
                    Art[54]=new Cel(b,2,194,128,scale);
                    Art[29]=new Cel(b,4,194,128,scale);
                    var eyes=new Rectangle(158,90,74,31);
                    Art[30]=new Cel(Art[29],b,6,eyes);
                    Art[31]=new Cel(Art[29],b,0,eyes);
                });
            }else if(id<=39){
                Sheet("Walk",b=>{
                    for(int i=0;i<8;i++)Art[32+i]=new Cel(b,i,192,498,.585f);
                });
            }else if(id<=47){
                Sheet("Wall",b=>{
                    for(int i=0;i<8;i++)Art[40+i]=new Cel(b,i,192,500,.585f);
                });
            }else{
                Sheet("Grip",b=>{
                    int[] center={193,196,192,196};
                    for(int i=0;i<4;i++)Art[48+i]=new Cel(b,i,center[i],491,.59f);
                });
            }
        }
    }
}
