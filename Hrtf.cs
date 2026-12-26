using System.IO;
using System.Text.Json;
namespace Bdm;
// User-supplied measured HRIRs, indexed by Windows speaker bit.
sealed class HrtfBank {
 public record Pair(float[] Left,float[] Right);
 public record Dataset(int SampleRate,Dictionary<uint,Pair> Speakers);
 public static Dataset? Load(string path){if(!File.Exists(path))return null;if(new FileInfo(path).Length>1024*1024)throw new InvalidDataException("HRIR dataset exceeds 1 MiB");var d=JsonSerializer.Deserialize<Dataset>(File.ReadAllText(path))??throw new InvalidDataException("Empty HRIR dataset");if(d.SampleRate!=48000||d.Speakers==null)throw new InvalidDataException("HRIR must be 48 kHz");if(d.Speakers.Count>32)throw new InvalidDataException("Too many HRIR speakers");foreach(var p in d.Speakers.Values){if(p==null||p.Left==null||p.Right==null)throw new InvalidDataException("Missing HRIR coefficients");if(p.Left.Length is <1 or >512||p.Right.Length is <1 or >512||p.Left.Concat(p.Right).Any(x=>!float.IsFinite(x)||Math.Abs(x)>4)||p.Left.Sum(x=>Math.Abs(x))>16||p.Right.Sum(x=>Math.Abs(x))>16)throw new InvalidDataException("Invalid HRIR coefficients");}return d;}
}
sealed class HrtfFir(HrtfBank.Pair pair){readonly float[] history=new float[512];int pos;public (float,float) Process(float x){history[pos]=x;float l=0,r=0;for(int i=0;i<pair.Left.Length;i++)l+=pair.Left[i]*history[(pos-i)&511];for(int i=0;i<pair.Right.Length;i++)r+=pair.Right[i]*history[(pos-i)&511];pos=(pos+1)&511;return(l,r);}}
