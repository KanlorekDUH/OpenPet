using System.Drawing;

namespace OpenPet
{
    internal sealed class Astra : SpriteSet
    {
        internal Astra():base("Astra"){}
        protected override void Decode(int id){
            if(id<=7||id==11||id==15||(id>=21&&id<=25)){
                Sheet("Extras",b=>{
                    Art[0]=new Cel(b,3,193,504,.575f);
                    Art[7]=new Cel(b,0,205,504,.575f);
                    Art[11]=new Cel(b,1,193,504,.575f);
                    Art[15]=new Cel(b,2,192,505,.575f);
                    Art[21]=new Cel(b,4,213,500,.58f);
                    Art[23]=new Cel(b,5,205,500,.58f);
                    Art[24]=new Cel(b,6,183,464,.56f);
                    Art[25]=new Cel(b,7,185,463,.56f);
                });
                Sheet("Idle",b=>{
                    var eyes=new Rectangle(163,79,59,18);
                    Art[1]=new Cel(Art[0],b,2,eyes,-33,-3);
                    Art[2]=new Cel(Art[0],b,3,eyes,-42,-3);
                    Art[5]=new Cel(b,5,190,501,.575f);
                    Art[6]=new Cel(b,6,171,501,.575f);
                });
            }else if(id<=15){
                Sheet("Cheer",b=>{
                    Art[8]=new Cel(b,0,213,495,.58f);
                    Art[9]=new Cel(b,1,213,495,.58f);
                    Art[10]=new Cel(b,2,181,495,.58f);
                    Art[13]=new Cel(b,4,213,499,.575f);
                    Art[14]=new Cel(b,6,162,498,.575f);
                });
            }else if(id<=20){
                Sheet("Keys",b=>{
                    Art[16]=new Cel(b,0,196,486,.445f);
                    for(int i=1;i<=3;i++)
                        Art[16+i]=new Cel(Art[16],b,i,new Rectangle(84,286,134,79));
                    Art[20]=new Cel(Art[16],b,4,new Rectangle(155,122,92,32));
                });
            }else if(id<=27){
                Sheet("Land",b=>{
                    Art[26]=new Cel(b,0,199,496,.58f);
                    Art[27]=new Cel(b,1,196,496,.58f);
                });
            }else if(id<=31){
                Sheet("Carry",b=>{
                    const float scale=(305-PinY)/(496-123);
                    Art[28]=new Cel(b,0,199,123,scale);
                    Art[29]=new Cel(b,4,199,123,scale);
                    Art[30]=new Cel(b,6,167,123,scale);
                    Art[31]=new Cel(b,7,167,123,scale);
                });
            }else if(id<=39){
                Sheet("Walk",b=>{
                    int[] center={195,163,163,163,191,159,159,159};
                    for(int i=0;i<8;i++)
                        Art[32+i]=new Cel(b,i,center[i],490,.59f,i%4==0?0:-16);
                });
            }else if(id<=47){
                Sheet("Wall",b=>{
                    for(int i=0;i<8;i++)Art[40+i]=new Cel(b,i,192,504,.58f);
                });
            }else{
                Sheet("Grip",b=>{
                    int[] center={196,195,163,164};
                    for(int i=0;i<4;i++)Art[48+i]=new Cel(b,i+4,center[i],504,.573f);
                });
            }
        }
    }
}
