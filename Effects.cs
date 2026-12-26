using NAudio.Wave;
using NAudio.Dsp;
namespace Bdm;
sealed class ChannelEffects(ISampleProvider source):ISampleProvider {
 public WaveFormat WaveFormat=>source.WaveFormat;
 public static readonly float[] Frequencies={31,62,125,250,500,1000,2000,4000,8000,16000};
 volatile float[] bands=new float[10]; float[]? applied; BiQuadFilter[,]? filters;
 public volatile bool Enabled, Compressor, Gate;
 public void SetBands(float[] values)=>bands=values.Select(x=>Math.Clamp(x,-12,12)).ToArray();
 public int Read(float[] buffer,int offset,int count){int n=source.Read(buffer,offset,count);if(!Enabled)return n;var b=bands;if(!ReferenceEquals(b,applied)){filters=new BiQuadFilter[2,10];for(int c=0;c<2;c++)for(int j=0;j<10;j++)filters[c,j]=BiQuadFilter.PeakingEQ(WaveFormat.SampleRate,Frequencies[j],1.4f,b[j]);applied=b;}
 for(int i=offset;i<offset+n;i++){float x=buffer[i];if(!float.IsFinite(x))continue;for(int j=0;j<10;j++)x=filters![(i-offset)%2,j].Transform(x);float a=Math.Abs(x);if(Gate&&a<0.003f)x*=a/0.003f;if(Compressor&&a>0.25f)x=MathF.CopySign(0.25f+(a-0.25f)/4,x);buffer[i]=x;}return n;}
}
