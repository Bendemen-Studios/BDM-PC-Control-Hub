using NAudio.Wave;
namespace Bdm;
sealed class PeakMeter(ISampleProvider source):ISampleProvider {
 public WaveFormat WaveFormat=>source.WaveFormat;
 public volatile float Peak, Bass;
 float lowL,lowR;
 public int Read(float[] buffer,int offset,int count){int n=source.Read(buffer,offset,count);float peak=0,bass=0;float alpha=1-MathF.Exp(-2*MathF.PI*150/WaveFormat.SampleRate);for(int i=offset;i<offset+n;i++){float x=buffer[i];if(!float.IsFinite(x))x=0;peak=Math.Max(peak,Math.Abs(x));if((i-offset)%2==0){lowL+=alpha*(x-lowL);bass=Math.Max(bass,Math.Abs(lowL));}else{lowR+=alpha*(x-lowR);bass=Math.Max(bass,Math.Abs(lowR));}}Peak=Math.Max(peak,Peak*0.85f);Bass=Math.Max(bass,Bass*0.85f);return n;}
}
