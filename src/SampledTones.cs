using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace ParsecPiano {
    // Small DLS PCM reader. Uses only the user's installed Windows bank; no sample assets distributed.
    // Supports basic key/velocity splits, tuning and forward loops. Existing synth supplies envelopes.
    internal sealed class SampleBank {
        internal sealed class Wave {public float[] Pcm;public int Rate;public Info Sample;}
        internal sealed class Info {public int Root=60, Fine, Start, End;public double Gain=1;}
        internal sealed class Region {public int Low,High,VLow,VHigh;public Wave Wave;public Info Info;}
        sealed class Chunk {public string Id,Type;public int Offset,Data,End;}
        readonly List<Region>[] programs=new List<Region>[128];
        internal int Count {get {int n=0;foreach(List<Region> r in programs)if(r!=null&&r.Count>0)n++;return n;}}
        static readonly object gate=new object();static bool tried;static SampleBank bank;
        internal static SampleBank SystemBank(){lock(gate){if(!tried){tried=true;try{string win=Environment.GetFolderPath(Environment.SpecialFolder.Windows);string p=Path.Combine(win,"System32","drivers","gm.dls");if(!File.Exists(p))p=Path.Combine(win,"Sysnative","drivers","gm.dls");FileInfo f=new FileInfo(p);if(f.Exists&&f.Length<64*1024*1024)bank=Read(File.ReadAllBytes(p));}catch(Exception){bank=null;}}return bank;}}
        internal Region Find(int program,int pitch,int vel){if(program<0||program>127||programs[program]==null)return null;foreach(Region r in programs[program])if(pitch>=r.Low&&pitch<=r.High&&vel>=r.VLow&&vel<=r.VHigh)return r;return null;}
        static int I(byte[] b,int i){return BitConverter.ToInt32(b,i);}static int U(byte[] b,int i){return BitConverter.ToUInt16(b,i);}static string S(byte[] b,int i){return Encoding.ASCII.GetString(b,i,4);}
        static List<Chunk> Chunks(byte[] b,int start,int end){List<Chunk> result=new List<Chunk>();for(int p=start;p<=end-8;){int size=I(b,p+4);if(size<0||size>end-p-8)throw new InvalidDataException("Invalid DLS chunk");Chunk c=new Chunk{Id=S(b,p),Offset=p,Data=p+8,End=p+8+size};if((c.Id=="LIST"||c.Id=="RIFF")&&size>=4){c.Type=S(b,c.Data);c.Data+=4;}result.Add(c);p=c.End+(size&1);}return result;}
        static Chunk Get(List<Chunk> c,string id){foreach(Chunk x in c)if(x.Id==id||x.Type==id)return x;return null;}
        static bool Has(Chunk c,int n){return c!=null&&c.End-c.Data>=n;}
        static Info SampleInfo(byte[] b,Chunk c,Info fallback,int frames){if(!Has(c,20))return fallback??new Info();int p=c.Data;Info i=new Info{Root=Math.Min(127,U(b,p+4)),Fine=BitConverter.ToInt16(b,p+6),Gain=Math.Max(.02,Math.Min(2,Math.Pow(10,I(b,p+8)/65536.0/200.0)))};int offset=I(b,p);if(I(b,p+16)>0&&offset>=20&&offset<=c.End-p-16){int q=p+offset,st=I(b,q+8),len=I(b,q+12);if(st>=0&&len>2&&st<frames&&len<=frames-st){i.Start=st;i.End=st+len;}}return i;}
        internal static SampleBank Read(byte[] b){if(b.Length<12||S(b,0)!="RIFF"||S(b,8)!="DLS ")throw new InvalidDataException("Not a DLS bank");int size=I(b,4);if(size<4||size>b.Length-8)throw new InvalidDataException("Invalid DLS size");List<Chunk> root=Chunks(b,12,8+size);Chunk pool=Get(root,"wvpl"),pt=Get(root,"ptbl"),ins=Get(root,"lins");if(pool==null||!Has(pt,8)||ins==null)throw new InvalidDataException("DLS bank is missing required tables");Dictionary<int,Wave> waves=new Dictionary<int,Wave>();
            foreach(Chunk w in Chunks(b,pool.Data,pool.End)){if(w.Type!="wave")continue;List<Chunk> sub=Chunks(b,w.Data,w.End);Chunk fmt=Get(sub,"fmt "),data=Get(sub,"data");if(!Has(fmt,16)||data==null||U(b,fmt.Data)!=1)continue;int channels=U(b,fmt.Data+2),rate=I(b,fmt.Data+4),bits=U(b,fmt.Data+14);if(channels<1||channels>2||rate<4000||rate>192000||(bits!=8&&bits!=16))continue;int bytes=bits/8,frames=(data.End-data.Data)/(channels*bytes);if(frames<2)continue;float[] pcm=new float[frames];int p=data.Data;for(int j=0;j<frames;j++){double x=0;for(int k=0;k<channels;k++){x+=bits==16?BitConverter.ToInt16(b,p)/32768.0:(b[p]-128)/128.0;p+=bytes;}pcm[j]=(float)(x/channels);}waves[w.Offset-pool.Data]=new Wave{Pcm=pcm,Rate=rate,Sample=SampleInfo(b,Get(sub,"wsmp"),null,frames)};}
            int cb=I(b,pt.Data),count=I(b,pt.Data+4);if(cb<8||cb>pt.End-pt.Data||count<0||count>(pt.End-pt.Data-cb)/4)throw new InvalidDataException("Invalid DLS pool table");Wave[] cues=new Wave[count];for(int j=0;j<count;j++)waves.TryGetValue(I(b,pt.Data+cb+j*4),out cues[j]);SampleBank result=new SampleBank();
            foreach(Chunk instrument in Chunks(b,ins.Data,ins.End)){if(instrument.Type!="ins ")continue;List<Chunk> sub=Chunks(b,instrument.Data,instrument.End);Chunk h=Get(sub,"insh"),regions=Get(sub,"lrgn");if(!Has(h,12)||regions==null||I(b,h.Data+4)!=0)continue;int program=I(b,h.Data+8);if(program<0||program>127)continue;List<Region> list=new List<Region>();foreach(Chunk r in Chunks(b,regions.Data,regions.End)){if(r.Type!="rgn "&&r.Type!="rgn2")continue;List<Chunk> rc=Chunks(b,r.Data,r.End);Chunk rh=Get(rc,"rgnh"),link=Get(rc,"wlnk");if(!Has(rh,12)||!Has(link,12))continue;int idx=I(b,link.Data+8);if(idx<0||idx>=count||cues[idx]==null)continue;Wave w=cues[idx];list.Add(new Region{Low=U(b,rh.Data),High=U(b,rh.Data+2),VLow=U(b,rh.Data+4),VHigh=U(b,rh.Data+6),Wave=w,Info=SampleInfo(b,Get(rc,"wsmp"),w.Sample,w.Pcm.Length)});}if(list.Count>0)result.programs[program]=list;}
            return result.Count>0?result:null;
        }
        static byte[] Join(params byte[][] parts){using(MemoryStream m=new MemoryStream()){foreach(byte[] p in parts)m.Write(p,0,p.Length);return m.ToArray();}}
        static byte[] Four(string s){return Encoding.ASCII.GetBytes(s);}
        static byte[] Ints(params int[] nums){using(MemoryStream m=new MemoryStream())using(BinaryWriter w=new BinaryWriter(m)){foreach(int n in nums)w.Write(n);return m.ToArray();}}
        static byte[] Shorts(params short[] nums){using(MemoryStream m=new MemoryStream())using(BinaryWriter w=new BinaryWriter(m)){foreach(short n in nums)w.Write(n);return m.ToArray();}}
        static byte[] ChunkBytes(string id,params byte[][] items){byte[] d=Join(items);return Join(Four(id),Ints(d.Length),d,new byte[d.Length&1]);}
        static byte[] ListBytes(string type,params byte[][] items){return ChunkBytes("LIST",Four(type),Join(items));}
        internal static void SelfTest(){
            byte[] ws=Join(Ints(20),Shorts(60,0),Ints(0,0,1,16,0,1,4));
            byte[] wave=ListBytes("wave",ChunkBytes("fmt ",Shorts(1,1),Ints(24000,48000),Shorts(2,16)),ChunkBytes("data",Shorts(0,9000,15000,0,-15000,-9000,0)),ChunkBytes("wsmp",ws));
            byte[] rgn=ListBytes("rgn ",ChunkBytes("rgnh",Shorts(0,127,0,127,0,0)),ChunkBytes("wlnk",Ints(0,1,0)));
            byte[] ins=ListBytes("ins ",ChunkBytes("insh",Ints(1,0,40)),ListBytes("lrgn",rgn));
            SampleBank b=Read(ChunkBytes("RIFF",Four("DLS "),ChunkBytes("ptbl",Ints(8,1,0)),ListBytes("wvpl",wave),ListBytes("lins",ins)));
            if(b==null||b.Count!=1)throw new Exception("DLS bank count failed");Region r=b.Find(40,60,100);if(r==null||r.Info.Start!=1||r.Info.End!=5||r.Info.Root!=60||r.Wave.Rate!=24000||b.Find(33,60,100)!=null)throw new Exception("DLS region/loop lookup failed");
            LiveSynthCore synth=new LiveSynthCore(b);synth.SetStyle(7);synth.Message(Midi.Pack(0x90,60,100));short[] pcm=new short[512];synth.Render(pcm);bool audible=false;foreach(short n in pcm)if(n!=0)audible=true;if(!audible)throw new Exception("Sample playback failed");
        }
        // Match the existing style order. Keep the much-liked Warm Synth Pad synthesized.
        internal static readonly int[] StylePrograms={0,4,-1,32,33,38,48,40,19,17,20,6,11,12,24,25,73,-1,81,61};
    }
}
