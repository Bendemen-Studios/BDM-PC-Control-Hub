using NAudio.Wave;
using System.Diagnostics;
namespace Bdm;
// Stereo linked peak limiter and sustained overload latch. Not a hearing safety device.
sealed class AudioProtection(ISampleProvider source, Action<string> trip):ISampleProvider {
 public WaveFormat WaveFormat=>source.WaveFormat;
 float gain=1, fade=0; int overload; bool latched;
 public int Read(float[] buffer,int offset,int count){
  int n=source.Read(buffer,offset,count);
  for(int i=offset;i<offset+n;i+=2){
   if(i+1>=offset+n){buffer[i]=0;break;}
   float l=buffer[i],r=buffer[i+1];
   bool invalid=!float.IsFinite(l)||!float.IsFinite(r);
   float peak=invalid?float.PositiveInfinity:Math.Max(Math.Abs(l),Math.Abs(r));
   overload=peak>=0.95f?Math.Min(WaveFormat.SampleRate,overload+1):Math.Max(0,overload-2);
   if(!latched&&(invalid||overload>=WaveFormat.SampleRate/2)){latched=true;trip(invalid?"Invalid audio samples":"Sustained overload detected");}
   if(latched){buffer[i]=buffer[i+1]=0;continue;}
   float target=peak>0.5f?0.5f/peak:1;
   gain=target<gain?target:gain+(target-gain)*(0.0002f*48000/WaveFormat.SampleRate);
   fade=Math.Min(1,fade+4f/WaveFormat.SampleRate);
   buffer[i]=l*gain*fade;buffer[i+1]=r*gain*fade;
  }
  return n;
 }
}
sealed class SmoothGain(ISampleProvider source):ISampleProvider {
 public WaveFormat WaveFormat=>source.WaveFormat;
 volatile float target; float current;
 public float Volume {get=>target;set=>target=float.IsFinite(value)?Math.Clamp(value,0,1):0;}
 public int Read(float[] buffer,int offset,int count){int n=source.Read(buffer,offset,count);for(int i=offset;i<offset+n;i++){if((i-offset)%WaveFormat.Channels==0)current+=(target-current)*(0.002f*48000/WaveFormat.SampleRate);buffer[i]*=current;}return n;}
}
