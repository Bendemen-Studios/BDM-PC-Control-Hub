using NAudio.Wave;
namespace Bdm;
// Synthetic binaural stereo renderer, not measured HRTF or object audio.
sealed class SpatialAudio(ISampleProvider source): ISampleProvider {
 public WaveFormat WaveFormat => source.WaveFormat;
 public volatile int Mode;
 public volatile float Strength=0.5f;
 public volatile float Angle=45;
 float blend,width,virtualMix,lowL,lowR,shadowL,shadowR,angle=45;
 readonly float[] left=new float[128],right=new float[128]; int pos;
 float Tap(float[] ring,float delay){int k=(int)delay;float f=delay-k;return ring[(pos-k+128)%128]*(1-f)+ring[(pos-k-1+128)%128]*f;}
 public int Read(float[] buffer,int offset,int count){
  int n=source.Read(buffer,offset,count);int mode=Mode;float s=Math.Clamp(Strength,0,1),targetAngle=Math.Clamp(Angle,15,90);
  for(int i=offset;i+1<offset+n;i+=2){
   float l=float.IsFinite(buffer[i])?buffer[i]:0,r=float.IsFinite(buffer[i+1])?buffer[i+1]:0;
   blend+=((mode==1?s:0)-blend)*0.002f;width+=((mode==2?s:0)-width)*0.002f;virtualMix+=((mode==3?s:0)-virtualMix)*0.002f;angle+=(targetAngle-angle)*0.002f;
   lowL+=0.085f*(l-lowL);lowR+=0.085f*(r-lowR);float cross=0.25f*blend;
   float a=l*(1-cross)+lowR*cross,b=r*(1-cross)+lowL*cross;float mid=(a+b)*0.5f,side=(a-b)*0.5f,w=1+0.35f*width;
   left[pos]=l;right[pos]=r;
   // Fractional interaural delay, angle-dependent head shadow and quiet early reflection.
   float lateral=angle/90f,delay=WaveFormat.SampleRate*0.00065f*lateral;
   float dl=Tap(left,delay),dr=Tap(right,delay);float alpha=0.35f-0.25f*lateral;
   shadowL+=alpha*(dl-shadowL);shadowR+=alpha*(dr-shadowR);
   float c=0.12f+0.18f*lateral;
   float vl=(1-c-0.035f)*l+c*(0.25f*dr+0.75f*shadowR)+0.035f*Tap(left,Math.Min(120,WaveFormat.SampleRate*0.002f));
   float vr=(1-c-0.035f)*r+c*(0.25f*dl+0.75f*shadowL)+0.035f*Tap(right,Math.Min(120,WaveFormat.SampleRate*0.002f));
   buffer[i]=(mid+side*w)/w*(1-virtualMix)+vl*virtualMix;buffer[i+1]=(mid-side*w)/w*(1-virtualMix)+vr*virtualMix;pos=(pos+1)%128;
  }return n;
 }
}
