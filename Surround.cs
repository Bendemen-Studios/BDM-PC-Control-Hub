using NAudio.Wave;
namespace Bdm;
// WAVEFORMATEXTENSIBLE speaker mask order, not a measured HRTF.
sealed class SurroundStereo : ISampleProvider {
 readonly ISampleProvider source; readonly int channels; readonly uint[] speakers; readonly float[] frame; readonly float[] delay; readonly float[] shadow; int cursor; readonly int stride;
 public volatile float Strength=0.5f; float blend; public volatile bool Binaural; public volatile bool Measured; readonly HrtfFir?[] fir; readonly bool completeMeasured; public bool HasMeasured => completeMeasured;
 public WaveFormat WaveFormat {get;}
 public SurroundStereo(ISampleProvider source,uint mask,HrtfBank.Dataset? bank=null){this.source=source;channels=source.WaveFormat.Channels; if(mask==0)throw new InvalidOperationException("Multichannel input has no speaker mask; configure 5.1/7.1 in Windows.");speakers=Enumerable.Range(0,32).Select(i=>1u<<i).Where(b=>(mask&b)!=0).ToArray();if(speakers.Length!=channels)throw new InvalidOperationException("Invalid speaker mask.");fir=speakers.Select(b=>b!=8 && bank!=null && bank.SampleRate==source.WaveFormat.SampleRate && bank.Speakers.TryGetValue(b,out var pair)?new HrtfFir(pair):null).ToArray();completeMeasured=speakers.Select((b,i)=>b==8||fir[i]!=null).All(x=>x);frame=new float[channels];stride=Math.Max(2,(int)(source.WaveFormat.SampleRate*.0007)+2);delay=new float[channels*stride];shadow=new float[channels];WaveFormat=WaveFormat.CreateIeeeFloatWaveFormat(source.WaveFormat.SampleRate,2);}
 public int Read(float[] buffer,int offset,int count){
  int done=0; while(done+1<count){
   int n=source.Read(frame,0,channels); if(n==0)break; if(n!=channels)throw new InvalidOperationException("Incomplete audio frame");
   bool measured=Measured&&HasMeasured; float target=(Binaural||Measured)?Math.Clamp(Strength,0,1):0; blend+=(target-blend)*0.002f;
   float dryL=0,dryR=0,wetL=0,wetR=0;
   for(int c=0;c<channels;c++){
    float x=float.IsFinite(frame[c])?frame[c]:0; uint s=speakers[c];
    float pan=s switch{1=>-.5f,2=>.5f,16=>-.75f,32=>.75f,64=>-.25f,128=>.25f,512=>-1f,1024=>1f,_=>0};
    float gain=s==8?.25f:s==4?.707f:1f;
    float a=MathF.Sqrt((1-pan)*.5f),b=MathF.Sqrt((1+pan)*.5f);
    dryL+=gain*a*x; dryR+=gain*b*x;
    delay[c*stride+cursor]=x; int d=(int)(Math.Abs(pan)*(stride-2)); float far=delay[c*stride+(cursor-d+stride)%stride]; shadow[c]+=.15f*(far-shadow[c]);
    float filtered=.35f*far+.65f*shadow[c];
    var h=fir[c]?.Process(x);
    if(measured&&h.HasValue){wetL+=h.Value.Item1;wetR+=h.Value.Item2;}
    else{wetL+=gain*a*(pan>0?filtered:x);wetR+=gain*b*(pan<0?filtered:x);}
   }
   cursor=(cursor+1)%stride; buffer[offset+done++]=(dryL+(wetL-dryL)*blend)/channels; buffer[offset+done++]=(dryR+(wetR-dryR)*blend)/channels;
  }return done;
 }
}
