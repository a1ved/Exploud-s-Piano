using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace ParsecPiano {
    public sealed class SongEvent {
        public long Tick, Order; public int Tempo; public uint Message; public double Ms;
    }
    public sealed class Song {
        public string Name; public int Division; public double Duration; public int NoteCount;
        public List<SongEvent> Events = new List<SongEvent>();
        public static Song Load(string path) {
            FileInfo info=new FileInfo(path); if(info.Length>16000000) throw new FormatException("MIDI file exceeds 16 MB.");
            byte[] bytes=File.ReadAllBytes(path); Reader r=new Reader(bytes,0,bytes.Length);
            if(r.Tag()!="MThd") throw new FormatException("Not a Standard MIDI file.");
            long header=r.U32(); if(header<6 || header>r.Remaining) throw new FormatException("Invalid MIDI header.");
            int end=r.Pos+(int)header; int format=r.U16(), tracks=r.U16(), division=r.U16(); r.Pos=end;
            if(format>1 || tracks<1 || (format==0 && tracks!=1)) throw new FormatException("Only MIDI formats 0 and 1 are supported.");
            if(division<1 || (division&0x8000)!=0) throw new FormatException("SMPTE timing is not supported.");
            Song song=new Song(); song.Name=Path.GetFileNameWithoutExtension(path); song.Division=division;
            long order=0, lastTick=0;
            for(int t=0;t<tracks;t++) {
                if(r.Tag()!="MTrk") throw new FormatException("Missing MIDI track.");
                long length=r.U32(); if(length>r.Remaining) throw new FormatException("Truncated MIDI track.");
                Reader tr=new Reader(bytes,r.Pos,r.Pos+(int)length); r.Pos+=(int)length;
                long tick=0; int running=0;
                while(tr.Remaining>0) {
                    tick+=tr.VLQ(); if(tick>1000000000L) throw new FormatException("MIDI timing exceeds supported range.");
                    int s=tr.Byte(); int first=-1;
                    if(s<128) { if(running==0) throw new FormatException("Invalid running status."); first=s; s=running; }
                    if(s==255) {
                        running=0; int meta=tr.Byte(); int n=tr.VLQ();
                        if(meta==0x51 && n==3) { int tempo=(tr.Byte()<<16)|(tr.Byte()<<8)|tr.Byte(); if(tempo>0) song.Events.Add(new SongEvent{Tick=tick,Order=order++,Tempo=tempo}); }
                        else tr.Skip(n);
                        if(meta==0x2F) break;
                    } else if(s==0xF0 || s==0xF7) { running=0; tr.Skip(tr.VLQ()); }
                    else if(s>=0x80 && s<0xF0) {
                        running=s; int kind=s&0xF0; int a=first>=0?first:tr.Byte(); int b=(kind==0xC0 || kind==0xD0)?0:tr.Byte();
                        if(a>127 || b>127) throw new FormatException("Invalid MIDI data byte.");
                        song.Events.Add(new SongEvent{Tick=tick,Order=order++,Message=Midi.Pack(s,a,b)});
                        if(kind==0x90 && b>0) song.NoteCount++;
                    } else throw new FormatException("Unsupported MIDI event.");
                    if(song.Events.Count>300000) throw new FormatException("Too many MIDI events.");
                }
                lastTick=Math.Max(lastTick,tick);
            }
            song.Events.Sort(delegate(SongEvent a,SongEvent b) { int c=a.Tick.CompareTo(b.Tick); return c!=0?c:a.Order.CompareTo(b.Order); });
            int tempoNow=500000; long prev=0; double ms=0;
            foreach(SongEvent e in song.Events) { ms+=(e.Tick-prev)*(tempoNow/1000.0)/division; e.Ms=ms; prev=e.Tick; if(e.Tempo>0) tempoNow=e.Tempo; }
            song.Duration=ms+(lastTick-prev)*(tempoNow/1000.0)/division;
            if(song.Duration>14400000) throw new FormatException("Songs over four hours are not supported.");
            return song;
        }
        public static void SelfTest(string example) {
            string temp=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString()+".mid");
            try {
                Compose(temp,"C4:1 E4+G4:2 R:0.5 A4:0.5",120);
                Song s=Load(temp);
                if(s.NoteCount!=4 || Math.Abs(s.Duration-2000)>0.01 || Pitch("C4")!=60 || Pitch("Bb3")!=58) throw new Exception("Composer/reader roundtrip failed.");
                Song demo=Load(example);
                if(demo.NoteCount!=10 || Math.Abs(demo.Duration-4000)>0.01) throw new Exception("Format 1 / tempo-map fixture failed.");
                bool rejected=false; try { Compose(temp,"Q4:1",120); } catch(FormatException) { rejected=true; }
                if(!rejected)throw new Exception("Invalid note validation failed.");
            } finally { if(File.Exists(temp))File.Delete(temp); }
        }
        public static void Compose(string path,string text,int bpm) {
            // Each whitespace-separated token is NOTES:BEATS. + joins chord pitches; R means rest.
            if(bpm<30 || bpm>300) throw new FormatException("Tempo must be 30-300 BPM.");
            List<byte> track=new List<byte>(); WriteVLQ(track,0); track.AddRange(new byte[]{255,81,3,(byte)((60000000/bpm)>>16),(byte)((60000000/bpm)>>8),(byte)(60000000/bpm)});
            string[] tokens=text.Split((char[])null,StringSplitOptions.RemoveEmptyEntries); if(tokens.Length==0 || tokens.Length>10000) throw new FormatException("Enter 1 to 10,000 note/chord/rest tokens.");
            int gap=0;
            foreach(string token in tokens) {
                string[] parts=token.Split(':'); double beats;
                if(parts.Length!=2 || !double.TryParse(parts[1],NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out beats) || beats<0.03125 || beats>64) throw new FormatException("Invalid duration in '"+token+"'. Use C4:1 or C4:0.5.");
                int ticks=(int)Math.Round(beats*480); if(parts[0].Equals("R",StringComparison.OrdinalIgnoreCase)) { gap=checked(gap+ticks); continue; }
                string[] names=parts[0].Split('+'); List<int> notes=new List<int>();
                foreach(string name in names) { int n=Pitch(name); if(!notes.Contains(n)) notes.Add(n); }
                foreach(int n in notes) { WriteVLQ(track,gap); gap=0; track.AddRange(new byte[]{0x90,(byte)n,80}); }
                gap=ticks; foreach(int n in notes) { WriteVLQ(track,gap); gap=0; track.AddRange(new byte[]{0x80,(byte)n,0}); }
            }
            WriteVLQ(track,gap); track.AddRange(new byte[]{255,47,0});
            using(BinaryWriter w=new BinaryWriter(File.Create(path))) {
                w.Write(Encoding.ASCII.GetBytes("MThd")); Big(w,6,4); Big(w,0,2); Big(w,1,2); Big(w,480,2);
                w.Write(Encoding.ASCII.GetBytes("MTrk")); Big(w,track.Count,4); w.Write(track.ToArray());
            }
        }
        public static int Pitch(string s) {
            if(s.Length<2) throw new FormatException("Invalid note: "+s);
            int sem; switch(char.ToUpperInvariant(s[0])) { case 'C':sem=0;break; case 'D':sem=2;break; case 'E':sem=4;break; case 'F':sem=5;break; case 'G':sem=7;break; case 'A':sem=9;break; case 'B':sem=11;break; default:throw new FormatException("Invalid note: "+s); }
            int p=1; if(s[p]=='#'||s[p]=='b') { sem+=s[p]=='#'?1:-1; p++; }
            int octave; if(!int.TryParse(s.Substring(p),out octave) || octave< -1 || octave>9) throw new FormatException("Invalid octave: "+s);
            int n=(octave+1)*12+sem; if(n<0||n>127) throw new FormatException("Out of MIDI range: "+s); return n;
        }
        static void Big(BinaryWriter w,int n,int bytes) { for(int i=bytes-1;i>=0;i--) w.Write((byte)(n>>(i*8))); }
        static void WriteVLQ(List<byte> dest,int n) { if(n<0 || n>0x0FFFFFFF) throw new FormatException("Duration too long."); int shift=0; for(int x=n;x>127;x>>=7) shift+=7; for(;shift>0;shift-=7) dest.Add((byte)(((n>>shift)&127)|128)); dest.Add((byte)(n&127)); }
        sealed class Reader {
            readonly byte[] bytes; readonly int end; public int Pos;
            public Reader(byte[] b,int start,int limit) { bytes=b;Pos=start;end=limit; }
            public int Remaining { get { return end-Pos; } }
            public int Byte() { if(Pos>=end) throw new FormatException("Unexpected end of MIDI file."); return bytes[Pos++]; }
            public void Skip(int n) { if(n<0||n>Remaining) throw new FormatException("Truncated MIDI data."); Pos+=n; }
            public string Tag() { if(Remaining<4) throw new FormatException("Missing MIDI chunk."); string s=Encoding.ASCII.GetString(bytes,Pos,4);Pos+=4;return s; }
            public int U16() { return (Byte()<<8)|Byte(); }
            public long U32() { return ((long)Byte()<<24)|((long)Byte()<<16)|((long)Byte()<<8)|Byte(); }
            public int VLQ() { int n=0; for(int i=0;i<4;i++) { int b=Byte(); n=(n<<7)|(b&127); if(b<128)return n; } throw new FormatException("Invalid MIDI variable length number."); }
        }
    }
}
