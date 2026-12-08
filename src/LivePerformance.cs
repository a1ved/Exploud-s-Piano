using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace ParsecPiano {
    // Original, dependency-free synthesized instrument bank (not sampled instruments).
    internal static class SoftwareTones {
        internal static readonly string[] Names={"Warm acoustic piano","Electric piano","Soft keys","Acoustic bass","Fingered electric bass","Synth bass","String ensemble","Violin / solo strings","Pipe organ","Jazz organ","Reed organ","Harpsichord","Vibraphone","Marimba","Nylon guitar","Steel guitar","Flute","Warm synth pad","Synth lead","Brass ensemble"};
        internal static readonly double[][] Harmonics={
            new double[]{1,.36,.15,.07,.036,.018,.009},new double[]{1,.07,.22,.025,.06,.012},new double[]{1,.18,.06,.02,.009},
            new double[]{1,.38,.13,.045},new double[]{1,.52,.26,.13,.05,.018},new double[]{1,.31,.65,.17,.23,.08,.1},
            new double[]{1,.72,.49,.32,.25,.16,.12,.08},new double[]{1,.58,.36,.25,.15,.11,.08},
            new double[]{1,.03,.48,.025,.22,.015,.08},new double[]{1,.52,.27,.42,.13,.07,.12},new double[]{1,.25,.6,.1,.32,.05,.16},
            new double[]{1,.65,.48,.36,.26,.18,.13,.09},new double[]{1,.02,.035,.15,.025,.025},new double[]{1,.01,.018,.08},
            new double[]{1,.43,.24,.11,.055},new double[]{1,.63,.39,.22,.13,.075,.04},new double[]{1,.07,.025,.018},
            new double[]{1,.25,.17,.07,.045},new double[]{1,.08,.5,.04,.3,.02,.17},new double[]{1,.62,.42,.29,.21,.16,.1}
        };
        internal static readonly double[] Decay={3.5,3,4.5,1.7,2.2,3.0,4.5,3.2,2.0,1.7,1.8,1.3,3.8,.95,2.0,2.8,2.4,5.0,2.4,2.5};
        internal static readonly double[] Attack={.008,.008,.014,.006,.005,.009,.12,.07,.018,.012,.025,.004,.008,.004,.005,.004,.035,.22,.012,.045};
        internal static readonly double[] Release={.42,.52,.65,.24,.23,.28,.85,.55,.20,.15,.22,.18,.75,.20,.34,.45,.26,1.1,.25,.35};
        internal static bool HeldTone(int n){return n==6||n==7||(n>=8&&n<=10)||n>=16;}
        internal static int FromProgram(int p){
            p=Math.Max(0,Math.Min(127,p));
            if(p<=3)return 0;if(p<=5)return 1;if(p==6||p==7)return 11;
            if(p<=15)return p==11?12:13;if(p<=23)return p==19?8:p==20||p>=21?10:9;
            if(p<=31)return p==24?14:15;if(p<=39)return p==32?3:p>=38?5:4;
            if(p<=47)return 7;if(p<=55)return 6;if(p<=63)return 19;
            if(p<=79)return 16;if(p<=87)return 18;if(p<=103)return 17;if(p<=111)return 15;if(p<=119)return 13;return 2;
        }
    }
    // Render thread owns voices. The UI posts compact commands without waiting for PCM mixing.
    internal sealed class LiveSynthCore {
        public const int SampleRate=48000;
        const int TableSize=2048, MaxVoices=80, MaxFading=16;
        static readonly float[][][] waves=MakeWaves();
        sealed class Voice {
            public int Channel, Pitch, Style, Band;
            public double Phase, Step, Level, Attack, Decay, Release, Bright, BrightDecay;
            public bool Held=true, Released, Stolen; public SampleBank.Region Sample; public double SamplePos, SampleStep;
        }
        struct Command {public int Type, Value; public uint Message;}
        readonly object gate=new object();
        List<Command> pending=new List<Command>(256), batch=new List<Command>(256);
        readonly List<Voice> voices=new List<Voice>(MaxVoices+MaxFading);
        readonly bool[] pedal=new bool[16];
        readonly double[] mix=new double[1024];
        bool forcePedal;
        int style;
        bool followPrograms;
        readonly int[] programs=new int[16];
        readonly double[] channelVolume=new double[16],expression=new double[16];
        readonly SampleBank samples;
        public LiveSynthCore():this(null){}
        public LiveSynthCore(SampleBank bank){samples=bank;for(int c=0;c<16;c++){channelVolume[c]=1;expression[c]=1;}}
        double volume=.65, smoothVolume=.65;
        int sustainProfile=1;
        static readonly double[] sustainScale={.60,1.0,1.65};
        const double Log60dB=6.907755278982137;
        // Time to -60 dB (amplitude 0.001), rather than an exponential time constant.
        internal static double NaturalDecaySeconds(int tone,int pitch){
            double middle=SoftwareTones.Decay[tone];
            return Math.Max(.75,Math.Min(10,middle*Math.Pow(2,(60-pitch)/36.0)));
        }
        static readonly double volumeStep=1-Math.Exp(-1/(SampleRate*.015));
        static readonly double stealDecay=Math.Exp(-1/(SampleRate*.004));
        static float[][][] MakeWaves() {
            // Mellow sustained partials plus a separately decaying hammer transient.
            double[][] harmonics=new double[SoftwareTones.Names.Length+1][];
            Array.Copy(SoftwareTones.Harmonics,harmonics,SoftwareTones.Names.Length);harmonics[harmonics.Length-1]=new double[]{0,.40,.36,.23,.15,.09,.05,.025};
            float[][][] result=new float[harmonics.Length][][];
            for(int s=0;s<harmonics.Length;s++) {
                result[s]=new float[11][];
                for(int b=0;b<11;b++) {
                    float[] t=new float[TableSize];result[s][b]=t;
                    double maxFreq=440*Math.Pow(2,(Math.Min(127,b*12+11)-69)/12.0);
                    int limit=Math.Max(1,Math.Min(harmonics[s].Length,(int)(SampleRate*.46/maxFreq)));
                    double norm=0;for(int h=0;h<limit;h++)norm+=Math.Abs(harmonics[s][h]);
                    for(int i=0;i<t.Length;i++){double a=i*2*Math.PI/TableSize,v=0;for(int h=0;h<limit;h++)v+=harmonics[s][h]*Math.Sin(a*(h+1));t[i]=(float)(v/Math.Max(1,norm));}
                }
            }
            return result;
        }
        void Post(int type,int value,uint msg){lock(gate)pending.Add(new Command{Type=type,Value=value,Message=msg});}
        public void SetStyle(int value){Post(1,Math.Max(0,Math.Min(SoftwareTones.Names.Length-1,value)),0);}
        public void FollowPrograms(bool value){Post(6,value?1:0,0);}
        public void SetVolume(int value){Post(2,Math.Max(0,Math.Min(100,value)),0);}
        public void ForcePedal(bool on){Post(3,on?1:0,0);}
        public void Message(uint msg){Post(0,0,msg);}
        public void Panic(){Post(4,0,0);}
        public void SetSustainProfile(int value){Post(5,Math.Max(0,Math.Min(2,value)),0);}
        void ReleaseUnheld(int c){if(forcePedal||pedal[c])return;foreach(Voice v in voices)if(v.Channel==c&&!v.Held)v.Released=true;}
        void Apply(uint msg) {
            int kind=(int)(msg&240),c=(int)(msg&15),p=(int)((msg>>8)&127),vel=(int)((msg>>16)&127);
            if(kind==0x90&&vel>0) {
                int active=0;Voice quiet=null;
                foreach(Voice v in voices){
                    if(v.Stolen)continue;
                    if(v.Channel==c&&v.Pitch==p&&v.Held){v.Held=false;v.Released=true;}
                    active++;if(quiet==null||v.Level*v.Attack<quiet.Level*quiet.Attack)quiet=v;
                }
                if(active>=MaxVoices&&quiet!=null){quiet.Stolen=true;quiet.Held=false;quiet.Released=true;quiet.Release=stealDecay;}
                if(voices.Count>=MaxVoices+MaxFading){int q=-1;for(int i=0;i<voices.Count;i++)if(voices[i].Stolen&&(q<0||voices[i].Level<voices[q].Level))q=i;if(q>=0)voices.RemoveAt(q);}
                int tone=followPrograms?SoftwareTones.FromProgram(programs[c]):style;
                double freq=440*Math.Pow(2,(p-69)/12.0),seconds=NaturalDecaySeconds(tone,p);
                double strength=Math.Pow(vel/127.0,1.4);
                int program=followPrograms?programs[c]:SampleBank.StylePrograms[tone];SampleBank.Region sample=samples==null||program<0?null:samples.Find(program,p,vel);
                voices.Add(new Voice{Sample=sample,SampleStep=sample==null?0:sample.Wave.Rate/(double)SampleRate*Math.Pow(2,(p-sample.Info.Root+sample.Info.Fine/100.0)/12.0),Channel=c,Pitch=p,Style=tone,Band=p/12,Step=freq*TableSize/SampleRate,Level=.155*strength,Decay=Math.Exp(-Log60dB/(SampleRate*seconds)),Release=Math.Exp(-Log60dB/(SampleRate*SoftwareTones.Release[tone])),Bright=(tone==0?.24:tone==1?.12:tone==11||tone==15?.20:.035)*strength,BrightDecay=Math.Exp(-1/(SampleRate*.10))});
            } else if(kind==0x80||(kind==0x90&&vel==0)) {
                foreach(Voice v in voices)if(v.Channel==c&&v.Pitch==p&&v.Held){v.Held=false;if(!forcePedal&&!pedal[c])v.Released=true;}
            } else if(kind==0xC0){programs[c]=p;} else if(kind==0xB0) {
                if(p==7)channelVolume[c]=vel/127.0;else if(p==11)expression[c]=vel/127.0;else if(p==64){pedal[c]=vel>=64;ReleaseUnheld(c);}
                else if(p==120){voices.RemoveAll(delegate(Voice v){return v.Channel==c;});}
                else if(p==121){pedal[c]=false;expression[c]=1;ReleaseUnheld(c);}
                else if(p>=123){foreach(Voice v in voices)if(v.Channel==c)v.Held=false;ReleaseUnheld(c);}
            }
        }
        void Drain(){
            lock(gate){List<Command> swap=batch;batch=pending;pending=swap;}
            foreach(Command c in batch){
                if(c.Type==0)Apply(c.Message);
                else if(c.Type==1)style=c.Value;
                else if(c.Type==2)volume=c.Value/100.0;
                else if(c.Type==3){forcePedal=c.Value!=0;for(int ch=0;ch<16;ch++)ReleaseUnheld(ch);}
                else if(c.Type==4){voices.Clear();Array.Clear(pedal,0,pedal.Length);forcePedal=false;Array.Clear(programs,0,16);for(int ch=0;ch<16;ch++){channelVolume[ch]=1;expression[ch]=1;}}
                else if(c.Type==5)sustainProfile=c.Value;
                else if(c.Type==6)followPrograms=c.Value!=0;
            }
            batch.Clear();
        }
        public void Render(short[] dest) {
            Drain();
            if(dest.Length>mix.Length)throw new ArgumentException("Audio block too large");
            Array.Clear(mix,0,dest.Length);
            // Mix by voice, keeping phase/envelopes in local variables. No per-sample allocations or locks.
            for(int j=0;j<voices.Count;j++){
                Voice v=voices[j];float[] t=waves[v.Style][v.Band],bright=waves[waves.Length-1][v.Band];
                double phase=v.Phase,level=v.Level,attack=v.Attack,br=v.Bright;
                double attackStep=1.0/(SampleRate*SoftwareTones.Attack[v.Style]),decay=(SoftwareTones.HeldTone(v.Style)&&v.Held?1:Math.Pow(v.Decay,1.0/sustainScale[sustainProfile]))*(v.Released?v.Release:1);
                double gain=channelVolume[v.Channel]*expression[v.Channel];
                if(v.Sample!=null){gain*=v.Sample.Info.Gain*1.6;attackStep=1.0/(SampleRate*.006);}
                double samplePos=v.SamplePos;
                for(int i=0;i<dest.Length;i++){
                    int k=(int)phase,next=(k+1)&(TableSize-1);double f=phase-k;
                    double sample=t[k]+(t[next]-t[k])*f+br*(bright[k]+(bright[next]-bright[k])*f);
                    if(v.Sample!=null){float[] pcm=v.Sample.Wave.Pcm;int ix=(int)samplePos;SampleBank.Info inf=v.Sample.Info;
                        if(ix>=pcm.Length-1){sample=0;level=0;}else{int nextSample=inf.End>inf.Start&&ix+1>=inf.End?inf.Start:ix+1;sample=pcm[ix]+(pcm[nextSample]-pcm[ix])*(samplePos-ix);samplePos+=v.SampleStep;if(inf.End>inf.Start&&samplePos>=inf.End)samplePos=inf.Start+(samplePos-inf.Start)%(inf.End-inf.Start);}}
                    if(attack<1)attack=Math.Min(1,attack+attackStep);
                    // Smoothstep attack has zero slope at both ends.
                    mix[i]+=sample*level*gain*attack*attack*(3-2*attack);
                    phase+=v.Step;if(phase>=TableSize)phase-=TableSize;
                    level*=decay;br*=v.BrightDecay;
                }
                v.SamplePos=samplePos;v.Phase=phase;v.Level=level;v.Attack=attack;v.Bright=br;
            }
            for(int i=0;i<dest.Length;i++){
                smoothVolume+=(volume-smoothVolume)*volumeStep;
                double x=mix[i]*smoothVolume,a=Math.Abs(x);
                // Leave quiet notes uncompressed; soft limit only dense/loud chords.
                if(a>.75)x=Math.Sign(x)*(.75+.25*(1-Math.Exp(-(a-.75)*4)));
                dest[i]=(short)(Math.Max(-1,Math.Min(1,x))*32767);
            }
            for(int i=voices.Count-1;i>=0;i--)if(voices[i].Level<.000025)voices.RemoveAt(i);
        }
        public static void SelfTest(){
            LiveSynthCore s=new LiveSynthCore();short[] a=new short[512];s.Render(a);foreach(short n in a)if(n!=0)throw new Exception("Live synth silence failed");
            s.Message(Midi.Pack(0x90,60,100));s.Render(a);bool found=false;foreach(short n in a)if(n!=0)found=true;if(!found||Math.Abs((int)a[0])>10)throw new Exception("Live synth attack failed");
            s.ForcePedal(true);s.Message(Midi.Pack(0x80,60,0));s.Render(a);if(s.voices[0].Released)throw new Exception("Live synth sustain failed");
            s.ForcePedal(false);s.Render(a);if(!s.voices[0].Released)throw new Exception("Live synth release failed");
            double last=s.voices[0].Level;for(int i=0;i<20;i++)s.Render(a);if(s.voices[0].Level>=last)throw new Exception("Live synth decay failed");
            s.Panic();s.Render(a);foreach(short n in a)if(n!=0)throw new Exception("Live synth panic failed");
            for(int i=0;i<110;i++)s.Message(Midi.Pack(0x90,i,127));s.Render(a);if(s.voices.Count>MaxVoices+MaxFading)throw new Exception("Voice limit failed");
            s.SetVolume(0);for(int i=0;i<40;i++)s.Render(a);if(s.smoothVolume>.001)throw new Exception("Volume smoothing failed");
            // Pedal-held notes fade naturally, even if the pedal never goes up.
            for(int profile=0;profile<3;profile++){
                LiveSynthCore t=new LiveSynthCore();t.SetSustainProfile(profile);t.ForcePedal(true);
                t.Message(Midi.Pack(0x90,60,100));t.Render(a);t.Message(Midi.Pack(0x80,60,0));t.Render(a);
                double start=t.voices[0].Level;
                int blocks= (int)(NaturalDecaySeconds(0,60)*sustainScale[profile]*SampleRate/a.Length);
                for(int i=0;i<blocks;i++)t.Render(a);
                if(t.voices.Count!=0&&t.voices[0].Level>start*.0011)throw new Exception("Natural sustain decay failed");
                for(int i=0;i<200;i++)t.Render(a);
                if(t.voices.Count!=0)throw new Exception("Sustained note did not expire");
            }
            LiveSynthCore r=new LiveSynthCore();r.ForcePedal(true);r.Message(Midi.Pack(0x90,48,100));r.Render(a);
            r.Message(Midi.Pack(0x80,48,0));r.Render(a);r.ForcePedal(false);
            for(int i=0;i<60;i++)r.Render(a);if(r.voices.Count!=0)throw new Exception("Damper release too long");
            if(SoftwareTones.Names.Length!=SoftwareTones.Harmonics.Length||SoftwareTones.Names.Length!=SoftwareTones.Attack.Length||SoftwareTones.Names.Length!=SoftwareTones.Release.Length||SoftwareTones.Names.Length!=SoftwareTones.Decay.Length)throw new Exception("Instrument catalog mismatch");
            for(int tone=0;tone<SoftwareTones.Names.Length;tone++){
                LiveSynthCore t=new LiveSynthCore();t.SetStyle(tone);t.Message(Midi.Pack(0x90,60,100));t.Render(a);
                if(t.voices.Count!=1||t.voices[0].Style!=tone)throw new Exception("Instrument selection failed");
                bool audible=false;for(int i=0;i<25;i++){t.Render(a);foreach(short n in a)if(n!=0)audible=true;}if(!audible)throw new Exception("Silent instrument");
                t.Message(Midi.Pack(0x80,60,0));for(int i=0;i<250;i++)t.Render(a);if(t.voices.Count!=0)throw new Exception("Instrument release failed");
            }
            LiveSynthCore gm=new LiveSynthCore();gm.FollowPrograms(true);gm.Message(Midi.Pack(0xC0,33,0));gm.Message(Midi.Pack(0xC1,48,0));gm.Message(Midi.Pack(0x90,48,100));gm.Message(Midi.Pack(0x91,60,100));gm.Render(a);
            if(gm.voices.Count!=2||gm.voices[0].Style!=4||gm.voices[1].Style!=6)throw new Exception("MIDI program mapping failed");
        }
    }
    internal sealed class LiveAudio : IDisposable {
        [StructLayout(LayoutKind.Sequential,Pack=2)] struct Format {public ushort tag,channels;public uint rate,bytesPerSecond;public ushort block,bits,extra;}
        [StructLayout(LayoutKind.Sequential)] struct Header {public IntPtr data;public uint length,recorded;public UIntPtr user;public uint flags,loops;public IntPtr next;public UIntPtr reserved;}
        [DllImport("winmm.dll")] static extern uint waveOutOpen(out IntPtr h,uint device,ref Format f,IntPtr cb,IntPtr instance,uint flags);
        [DllImport("winmm.dll")] static extern uint waveOutPrepareHeader(IntPtr h,IntPtr header,uint size);
        [DllImport("winmm.dll")] static extern uint waveOutUnprepareHeader(IntPtr h,IntPtr header,uint size);
        [DllImport("winmm.dll")] static extern uint waveOutWrite(IntPtr h,IntPtr header,uint size);
        [DllImport("winmm.dll")] static extern uint waveOutReset(IntPtr h);
        [DllImport("winmm.dll")] static extern uint waveOutClose(IntPtr h);
        [DllImport("avrt.dll",CharSet=CharSet.Unicode,ExactSpelling=true)] static extern IntPtr AvSetMmThreadCharacteristicsW(string task,ref uint index);
        [DllImport("avrt.dll")] static extern bool AvRevertMmThreadCharacteristics(IntPtr handle);
        sealed class Buffer {public IntPtr Header,Data;public bool Prepared;}
        readonly Buffer[] buffers;readonly short[] samples;
        readonly AutoResetEvent ready=new AutoResetEvent(false);
        readonly uint headerSize=(uint)Marshal.SizeOf(typeof(Header));
        static readonly int flagOffset=(int)Marshal.OffsetOf(typeof(Header),"flags");
        readonly LiveSynthCore core, songCore; readonly short[] songSamples; public LiveSynthCore SongCore{get{return songCore;}} public string BankStatus{get;private set;}IntPtr handle;Thread worker;volatile bool running;volatile string error;
        int underruns;
        public LiveSynthCore Core{get{return core;}}public string Error{get{return error;}}
        public int Underruns{get{return Interlocked.CompareExchange(ref underruns,0,0);}}
        public int QueueMilliseconds{get{return (int)Math.Round(1000.0*buffers.Length*samples.Length/LiveSynthCore.SampleRate);}}
        static void Check(uint code,string operation){if(code!=0)throw new InvalidOperationException(operation+" (Windows audio error "+code+")");}
        public LiveAudio(int profile){
            SampleBank bank=SampleBank.SystemBank();BankStatus=bank==null?"Synth fallback (Windows sample bank unavailable)":"Sample bank: "+bank.Count+" GM programs + synth pad";core=new LiveSynthCore(bank);songCore=new LiveSynthCore(bank);samples=new short[profile==0?256:profile==2?1024:512];songSamples=new short[samples.Length];buffers=new Buffer[profile==0?3:4];
            try{
                Format f=new Format{tag=1,channels=1,rate=LiveSynthCore.SampleRate,bytesPerSecond=LiveSynthCore.SampleRate*2,block=2,bits=16};
                // CALLBACK_EVENT: Windows wakes us when a buffer finishes instead of timer polling.
                Check(waveOutOpen(out handle,0xffffffff,ref f,ready.SafeWaitHandle.DangerousGetHandle(),IntPtr.Zero,0x50000),"Could not open default audio output");
                for(int i=0;i<buffers.Length;i++){
                    Buffer b=new Buffer();buffers[i]=b;b.Data=Marshal.AllocHGlobal(samples.Length*2);b.Header=Marshal.AllocHGlobal((int)headerSize);
                    Header h=new Header{data=b.Data,length=(uint)(samples.Length*2)};Marshal.StructureToPtr(h,b.Header,false);
                    Check(waveOutPrepareHeader(handle,b.Header,headerSize),"Could not prepare audio buffer");b.Prepared=true;
                }
                running=true;worker=new Thread(Pump);worker.IsBackground=true;worker.Priority=ThreadPriority.AboveNormal;worker.Start();
            }catch{Dispose();throw;}
        }
        bool Done(Buffer b){return (Marshal.ReadInt32(b.Header,flagOffset)&1)!=0;}
        void Submit(Buffer b){core.Render(samples);songCore.Render(songSamples);for(int i=0;i<samples.Length;i++){double x=(samples[i]+songSamples[i])/32768.0;double a=Math.Abs(x);if(a>.75)x=Math.Sign(x)*(.75+.25*(1-Math.Exp(-(a-.75)*4)));samples[i]=(short)(Math.Max(-1,Math.Min(1,x))*32767);}Marshal.Copy(samples,0,b.Data,samples.Length);Check(waveOutWrite(handle,b.Header,headerSize),"Audio playback stopped");}
        void Pump(){
            IntPtr mmcss=IntPtr.Zero;
            try{
                try{uint task=0;mmcss=AvSetMmThreadCharacteristicsW("Audio",ref task);}catch(DllNotFoundException){}catch(EntryPointNotFoundException){}
                foreach(Buffer b in buffers)if(running)Submit(b);
                int cursor=0;
                while(running){
                    ready.WaitOne(50);if(!running)break;
                    int complete=0;while(complete<buffers.Length&&Done(buffers[(cursor+complete)%buffers.Length]))complete++;
                    if(complete==buffers.Length)Interlocked.Increment(ref underruns);
                    // Refill in original playback order even after multiple completions.
                    for(int i=0;i<complete&&running;i++){Submit(buffers[cursor]);cursor=(cursor+1)%buffers.Length;}
                }
            }catch(Exception ex){error=ex.Message;running=false;}
            finally{if(mmcss!=IntPtr.Zero)AvRevertMmThreadCharacteristics(mmcss);}
        }
        public void Dispose(){running=false;ready.Set();if(worker!=null){worker.Join();worker=null;}if(handle!=IntPtr.Zero)waveOutReset(handle);
            foreach(Buffer b in buffers){if(b==null)continue;bool safe=!b.Prepared||waveOutUnprepareHeader(handle,b.Header,headerSize)==0;if(safe){if(b.Header!=IntPtr.Zero)Marshal.FreeHGlobal(b.Header);if(b.Data!=IntPtr.Zero)Marshal.FreeHGlobal(b.Data);b.Prepared=false;b.Header=b.Data=IntPtr.Zero;}}
            if(handle!=IntPtr.Zero){waveOutClose(handle);handle=IntPtr.Zero;}ready.Close();}
    }
    internal sealed class LiveKeys : Control {
        public readonly bool[] Pressed=new bool[128];public readonly int[] Velocity=new int[128];
        static bool Black(int n){int p=n%12;return p==1||p==3||p==6||p==8||p==10;}
        public LiveKeys(){DoubleBuffered=true;ResizeRedraw=true;BackColor=Color.FromArgb(22,30,44);}
        protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);Graphics g=e.Graphics;g.Clear(BackColor);float w=ClientSize.Width/52f;int h=Math.Max(1,ClientSize.Height-24),white=0;using(SolidBrush b=new SolidBrush(Color.White))using(Pen p=new Pen(Color.FromArgb(35,44,60)))using(Font f=new Font("Segoe UI",8)){
            for(int n=21;n<=108;n++)if(!Black(n)){float x=white++*w;b.Color=Pressed[n]?Color.FromArgb(95,170,245):Color.FromArgb(235,239,246);g.FillRectangle(b,x,0,w,h);g.DrawRectangle(p,x,0,w,h);if(n%12==0){b.Color=Color.LightSteelBlue;g.DrawString(RollData.Name(n),f,b,x, h+3);}}
            white=0;for(int n=21;n<=108;n++){if(!Black(n)){white++;continue;}float x=white*w-w*.3f;b.Color=Pressed[n]?Color.FromArgb(46,190,166):Color.FromArgb(25,32,44);g.FillRectangle(b,x,0,w*.6f,h*.63f);g.DrawRectangle(p,x,0,w*.6f,h*.63f);}
        }}
    }
    public sealed partial class MainForm {
        TabPage livePage;LiveKeys liveKeys;LiveAudio liveAudio;
        Button liveStart,liveTest;Label liveState,liveLast,liveVolumeLabel,liveStats,liveSongStatus;ComboBox liveStyle,liveBuffer,liveSustainProfile;TrackBar liveVolume,backingVolume;CheckBox livePedal;System.Windows.Forms.Timer liveUiTimer,liveTestTimer;
        readonly bool[,] liveHeld=new bool[16,128];long liveNotes;string liveLastPending="Waiting for notes...";
        Label LL(string t,int x,int y,int w,int h){Label l=new Label();l.Text=t;l.SetBounds(x,y,w,h);livePage.Controls.Add(l);return l;}
        Button LB(string t,int x,int y,int w){Button b=new SmashButton();b.Text=t;b.SetBounds(x,y,w,36);livePage.Controls.Add(b);return b;}
        void BuildLivePerformance(){
            livePage=new TabPage("Live performance");livePage.BackColor=BackColor;livePage.AutoScroll=true;livePage.AutoScrollMinSize=new Size(625,620);tabs.TabPages.Add(livePage);
            LL("Live performance",22,14,600,40).Font=new Font("Segoe UI",22,FontStyle.Bold);
            LL("Play your physical keys and hear software-generated piano audio through Windows. Share this application window with audio in Discord.",24,63,600,65).ForeColor=muted;
            liveStart=LB("Start laptop audio",24,133,275);liveTest=LB("Test audio",312,133,145);LB("Panic / silence",468,133,150).Click+=delegate{if(playing)StopSongOnly();LivePanic();};
            liveState=LL("Connect your Casio on the Sustain / Devices tab.",24,180,600,48);liveState.ForeColor=muted;
            LL("Software sound",24,235,280,23);liveStyle=new ComboBox();liveStyle.DropDownStyle=ComboBoxStyle.DropDownList;liveStyle.SetBounds(24,260,285,30);liveStyle.Items.AddRange(SoftwareTones.Names);liveStyle.DropDownHeight=360;liveStyle.SelectedIndex=0;livePage.Controls.Add(liveStyle);
            livePedal=new CheckBox();livePedal.Text="Virtual sustain (laptop audio)";livePedal.SetBounds(330,259,290,32);livePage.Controls.Add(livePedal);
            liveVolumeLabel=LL("Laptop volume: 65%",24,306,600,25);liveVolume=new TrackBar();liveVolume.SetBounds(24,332,596,40);liveVolume.Minimum=0;liveVolume.Maximum=100;liveVolume.Value=65;liveVolume.TickFrequency=10;livePage.Controls.Add(liveVolume);
            LL("LIVE KEYBOARD  |  A0 - C8",24,555,600,24).Font=new Font("Segoe UI",10,FontStyle.Bold);
            liveKeys=new LiveKeys();liveKeys.SetBounds(24,585,596,120);liveKeys.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;livePage.Controls.Add(liveKeys);
            liveLast=LL("Waiting for notes...",24,715,600,25);
            LL("For laptop-only listening: leave MIDI loopback off and lower the piano's own speaker volume. Headphones help prevent duplicate sound through your microphone.",24,750,600,68).ForeColor=muted;
            LL("Audio buffering (restart laptop audio to apply)",24,380,600,24);
            liveBuffer=new ComboBox();liveBuffer.DropDownStyle=ComboBoxStyle.DropDownList;liveBuffer.SetBounds(24,406,596,30);liveBuffer.Items.AddRange(new object[]{"Responsive - 16 ms queue","Balanced - 43 ms queue (recommended)","Stable - 85 ms queue (for crackling)"});liveBuffer.SelectedIndex=1;livePage.Controls.Add(liveBuffer);
            liveStats=LL("Audio buffer diagnostics: stopped",24,442,596,36);liveStats.ForeColor=muted;livePage.AutoScrollMinSize=new Size(625,1085);
            LL("Sustain decay (laptop audio only)",24,480,600,24);
            liveSustainProfile=new ComboBox();liveSustainProfile.DropDownStyle=ComboBoxStyle.DropDownList;liveSustainProfile.SetBounds(24,505,596,30);
            liveSustainProfile.Items.AddRange(new object[]{"Short - tight notes","Natural - acoustic-style decay (recommended)","Long - softer extended tail"});liveSustainProfile.SelectedIndex=1;livePage.Controls.Add(liveSustainProfile);
            liveSustainProfile.SelectedIndexChanged+=delegate{if(liveAudio!=null){liveAudio.Core.SetSustainProfile(liveSustainProfile.SelectedIndex);liveAudio.SongCore.SetSustainProfile(liveSustainProfile.SelectedIndex);}};
            LL("MIDI BACKING TRACK  |  Play along / stream",24,828,600,24).Font=new Font("Segoe UI",10,FontStyle.Bold);
            liveSongStatus=LL("Select or import a song on the Songs tab.",24,855,600,30);
            LB("Play / pause MIDI",24,890,190).Click+=delegate{if(playing){if(laptopSong)TogglePause();return;}songOutput.SelectedIndex=1;StartSong();};
            LB("Stop MIDI",224,890,145).Click+=delegate{if(playing)StopSongOnly();};
            LB("Choose MIDI",379,890,218).Click+=delegate{tabs.SelectedTab=songPage;};
            LL("Backing track volume (relative to laptop volume)",24,933,595,24);backingVolume=new TrackBar();backingVolume.SetBounds(24,958,596,38);backingVolume.Minimum=0;backingVolume.Maximum=100;backingVolume.Value=65;backingVolume.TickFrequency=10;livePage.Controls.Add(backingVolume);backingVolume.ValueChanged+=delegate{UpdateSongVolume();};
            LL("MIDI notes light up alongside your playing. Choose the song instrument on Songs; the live instrument remains independent.",24,1001,595,62).ForeColor=muted;
            liveStart.Click+=delegate{if(liveAudio!=null){if(playing&&laptopSong)StopSongOnly();StopLive();}else StartLive();};liveStyle.SelectedIndexChanged+=delegate{if(liveAudio!=null)liveAudio.Core.SetStyle(liveStyle.SelectedIndex);};
            liveVolume.ValueChanged+=delegate{liveVolumeLabel.Text="Laptop volume: "+liveVolume.Value+"%";if(liveAudio!=null){liveAudio.Core.SetVolume(liveVolume.Value);UpdateSongVolume();}};
            livePedal.CheckedChanged+=delegate{if(liveAudio!=null)liveAudio.Core.ForcePedal(livePedal.Checked);};
            liveTestTimer=new System.Windows.Forms.Timer();liveTestTimer.Interval=350;liveTestTimer.Tick+=delegate{liveTestTimer.Stop();if(liveAudio!=null)liveAudio.Core.Message(Midi.Pack(0x8F,60,0));};
            liveTest.Click+=delegate{if(liveAudio==null)StartLive();if(liveAudio!=null){liveAudio.Core.Message(Midi.Pack(0x8F,60,0));liveAudio.Core.Message(Midi.Pack(0x9F,60,95));liveTestTimer.Start();}};
            liveUiTimer=new System.Windows.Forms.Timer();liveUiTimer.Interval=40;liveUiTimer.Tick+=delegate{if(liveAudio!=null&&liveAudio.Error!=null){string e=liveAudio.Error;StopLive();liveState.Text=e;}else if(liveAudio!=null)liveState.Text=hin!=IntPtr.Zero?"Laptop audio ON | MIDI input connected | Windows default output":"Laptop audio ON | No MIDI input. Connect Casio on Sustain / Devices.";if(liveAudio!=null)liveStats.Text=liveAudio.BankStatus+" | Queue: "+liveAudio.QueueMilliseconds+" ms | Underruns: "+liveAudio.Underruns; if(liveSongStatus!=null)liveSongStatus.Text=loaded==null?"Select or import a song on Songs.":loaded.Name+" | "+(playing?(paused?"Paused":TimeText(PlaybackPosition)):"Ready"); if(tabs.SelectedTab==livePage){if(liveLast.Text!=liveLastPending)liveLast.Text=liveLastPending;liveKeys.Invalidate();}};liveUiTimer.Start();
        }
        void UpdateSongVolume(){if(liveAudio!=null)liveAudio.SongCore.SetVolume(liveVolume.Value*(backingVolume==null?65:backingVolume.Value)/100);}
        void StartLive(){try{liveAudio=new LiveAudio(liveBuffer.SelectedIndex);liveBuffer.Enabled=false;liveAudio.Core.SetStyle(liveStyle.SelectedIndex);liveAudio.Core.SetSustainProfile(liveSustainProfile.SelectedIndex);liveAudio.Core.SetVolume(liveVolume.Value);UpdateSongVolume();liveAudio.SongCore.SetSustainProfile(liveSustainProfile.SelectedIndex);liveAudio.Core.ForcePedal(livePedal.Checked);liveStart.Text="Stop laptop audio";liveState.Text="Laptop audio started.";}catch(Exception ex){liveAudio=null;liveState.Text=ex.Message;}}
        void StopLive(){if(playing&&laptopSong)StopSongOnly();if(liveAudio!=null){LiveAudio a=liveAudio;liveAudio=null;a.Dispose();}if(liveTestTimer!=null)liveTestTimer.Stop();if(liveStart!=null){liveStart.Text="Start laptop audio";liveState.Text="Laptop audio off.";liveBuffer.Enabled=true;liveStats.Text="Audio buffer diagnostics: stopped";}}
        void LivePanic(){if(liveAudio!=null)liveAudio.Core.Panic();if(livePedal!=null)livePedal.Checked=false;Array.Clear(liveHeld,0,liveHeld.Length);if(liveKeys!=null){Array.Clear(liveKeys.Pressed,0,128);liveKeys.Invalidate();}}
        void LiveInput(uint msg){if(liveKeys==null)return;int kind=(int)(msg&240),c=(int)(msg&15),n=(int)((msg>>8)&127),v=(int)((msg>>16)&127);
            if(liveAudio!=null&&(kind==0x90||kind==0x80||(kind==0xB0&&(n==64||n==120||n==121||n>=123))))liveAudio.Core.Message(msg);
            if(kind==0x90||kind==0x80){bool on=kind==0x90&&v>0;liveHeld[c,n]=on;bool any=false;for(int k=0;k<16;k++)any|=liveHeld[k,n]||songHeld[k,n];liveKeys.Pressed[n]=any;liveKeys.Velocity[n]=v;if(on){liveNotes++;liveLastPending="Last: "+RollData.Name(n)+"  |  Velocity: "+v+"  |  Notes received: "+liveNotes;}}
            else if(kind==0xB0&&(n==120||n>=123)){for(int p=0;p<128;p++){liveHeld[c,p]=false;bool any=false;for(int k=0;k<16;k++)any|=liveHeld[k,p]||songHeld[k,p];liveKeys.Pressed[p]=any;}}
        }
        readonly bool[,] songHeld=new bool[16,128];
        void SongVisual(uint msg){int kind=(int)(msg&240),c=(int)(msg&15),n=(int)((msg>>8)&127),v=(int)((msg>>16)&127);if(kind==0x90||kind==0x80){songHeld[c,n]=kind==0x90&&v>0;RefreshKey(n);}else if(kind==0xB0&&(n==120||n>=123)){for(int p=0;p<128;p++){songHeld[c,p]=false;RefreshKey(p);}}}
        void RefreshKey(int n){if(liveKeys==null)return;bool any=false;for(int c=0;c<16;c++)any|=liveHeld[c,n]||songHeld[c,n];liveKeys.Pressed[n]=any;}
        void ClearSongVisual(){Array.Clear(songHeld,0,songHeld.Length);for(int n=0;n<128;n++)RefreshKey(n);}
        void CloseLive(){if(liveUiTimer!=null)liveUiTimer.Stop();StopLive();LivePanic();}
    }
}
