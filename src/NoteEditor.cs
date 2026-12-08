using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace ParsecPiano {
    internal static class NoteEditing {
        public static Song Copy(Song source) {
            Song s=new Song{Name=source.Name,Division=source.Division,Duration=source.Duration,NoteCount=source.NoteCount};
            foreach(SongEvent e in source.Events)s.Events.Add(new SongEvent{Tick=e.Tick,Order=e.Order,Tempo=e.Tempo,Message=e.Message,Ms=e.Ms});return s;
        }
        public static long TickAt(Song s,double ms){
            double last=0;long tick=0;int tempo=500000;
            foreach(SongEvent e in s.Events){if(e.Tempo<=0)continue;if(e.Ms>ms)break;last=e.Ms;tick=e.Tick;tempo=e.Tempo;}
            return Math.Max(0,tick+(long)Math.Round((ms-last)*s.Division*1000/tempo));
        }
        public static void Recalculate(Song s){
            s.Events.Sort(delegate(SongEvent a,SongEvent b){int c=a.Tick.CompareTo(b.Tick);return c!=0?c:a.Order.CompareTo(b.Order);});
            double ms=0;long tick=0;int tempo=500000;s.NoteCount=0;
            foreach(SongEvent e in s.Events){ms+=(e.Tick-tick)*tempo/1000.0/s.Division;tick=e.Tick;e.Ms=ms;if(e.Tempo>0)tempo=e.Tempo;else if((e.Message&240)==144&&((e.Message>>16)&127)>0)s.NoteCount++;}
            s.Duration=Math.Max(s.Duration,ms);
        }
        public static void Change(Song s,RollNote old,int pitch,int channel,int velocity,double start,double length){
            if(pitch<0||pitch>127||channel<0||channel>15||velocity<1||velocity>127||start<0||length<=0||start+length>14400000)throw new ArgumentException("Invalid note values.");
            if(old!=null&&old.OffEvent==null)throw new InvalidOperationException("This note has no explicit note-off. It cannot be edited safely.");
            long a=TickAt(s,start),b=Math.Max(a+1,TickAt(s,start+length));
            if(b>1000000000)throw new InvalidOperationException("Note timing exceeds the MIDI limit.");
            foreach(RollNote n in RollData.Extract(s))if((old==null||n.OnEvent!=old.OnEvent)&&n.Pitch==pitch&&n.Channel==channel&&TickAt(s,n.Start)<b&&TickAt(s,n.End)>a)throw new InvalidOperationException("Overlapping notes of the same pitch and channel are ambiguous. Choose another time or channel.");
            long order=0;foreach(SongEvent e in s.Events)order=Math.Max(order,e.Order+1);
            if(old!=null){s.Events.Remove(old.OnEvent);s.Events.Remove(old.OffEvent);}
            s.Events.Add(new SongEvent{Tick=a,Order=order,Message=Midi.Pack(144|channel,pitch,velocity)});
            s.Events.Add(new SongEvent{Tick=b,Order=-order-1,Message=Midi.Pack(128|channel,pitch,0)});Recalculate(s);
        }
        public static void Delete(Song s,RollNote n){if(n==null||n.OffEvent==null)throw new InvalidOperationException("Select a note with an explicit note-off.");s.Events.Remove(n.OnEvent);s.Events.Remove(n.OffEvent);Recalculate(s);}
        static void Big(BinaryWriter w,long n,int bytes){for(int i=bytes-1;i>=0;i--)w.Write((byte)(n>>(8*i)));}
        static void Vlq(List<byte> bytes,long n){if(n<0||n>0xfffffff)throw new FormatException("MIDI delta time too large.");int shift=0;for(long k=n;k>127;k>>=7)shift+=7;for(;shift>0;shift-=7)bytes.Add((byte)(((n>>shift)&127)|128));bytes.Add((byte)(n&127));}
        public static void Save(Song s,string path){
            List<byte> track=new List<byte>();long last=0;
            foreach(SongEvent e in s.Events){Vlq(track,e.Tick-last);last=e.Tick;if(e.Tempo>0){track.AddRange(new byte[]{255,81,3,(byte)(e.Tempo>>16),(byte)(e.Tempo>>8),(byte)e.Tempo});}else{byte status=(byte)e.Message;track.Add(status);track.Add((byte)((e.Message>>8)&127));if((status&240)!=192&&(status&240)!=208)track.Add((byte)((e.Message>>16)&127));}}
            Vlq(track,Math.Max(0,TickAt(s,s.Duration)-last));track.AddRange(new byte[]{255,47,0});
            using(BinaryWriter w=new BinaryWriter(File.Create(path))){w.Write(Encoding.ASCII.GetBytes("MThd"));Big(w,6,4);Big(w,0,2);Big(w,1,2);Big(w,s.Division,2);w.Write(Encoding.ASCII.GetBytes("MTrk"));Big(w,track.Count,4);w.Write(track.ToArray());}
        }
        public static void SelfTest(){
            string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".mid");try{
                Song.Compose(path,"C4:1 E4:1",120);Song original=Song.Load(path),s=Copy(original);RollNote n=RollData.Extract(s)[0];Change(s,n,62,0,100,0,250);Change(s,null,65,0,80,250,125);Save(s,path);Song read=Song.Load(path);List<RollNote> notes=RollData.Extract(read);if(notes.Count!=3||notes[0].Pitch!=62||Math.Abs(notes[0].End-250)>2||notes[0].Velocity!=100||original.NoteCount!=2)throw new Exception("Editor save roundtrip failed");Delete(read,notes[1]);if(read.NoteCount!=2)throw new Exception("Editor delete failed");
            }finally{if(File.Exists(path))File.Delete(path);}
        }
    }
    internal sealed class NoteEditorForm : Form {
        public Song Edited; public string CopyName;
        Song working; readonly Stack<Song> undo=new Stack<Song>(),redo=new Stack<Song>();
        readonly RollCanvas canvas=new RollCanvas{Dock=DockStyle.Fill,EditMode=true};
        readonly HScrollBar time=new HScrollBar{Dock=DockStyle.Fill};readonly VScrollBar pitchScroll=new VScrollBar{Dock=DockStyle.Fill};
        readonly NumericUpDown pitch=Number(0,127,60,0),channel=Number(1,16,1,0),velocity=Number(1,127,80,0),start=Number(0,14400,0,3),length=Number(0.001m,14400,0.5m,3);
        readonly TextBox name=new TextBox{Width=180};readonly Label status=new Label{AutoSize=true,MaximumSize=new Size(1000,0)};bool syncing;RollNote selected;
        static NumericUpDown Number(decimal lo,decimal hi,decimal value,int decimals){return new NumericUpDown{Minimum=lo,Maximum=hi,Value=value,DecimalPlaces=decimals,Increment=decimals==0?1:0.025m,Width=80};}
        static void L(FlowLayoutPanel p,string label,Control c){p.Controls.Add(new Label{Text=label,AutoSize=true,Margin=new Padding(4,8,1,0)});p.Controls.Add(c);}
        static void B(FlowLayoutPanel p,string text,Action a){Button b=new Button{Text=text,AutoSize=true,Height=29};b.Click+=delegate{a();};p.Controls.Add(b);}
        public NoteEditorForm(Song source){working=NoteEditing.Copy(source);Text="Exploud's Piano | Note editor";Size=new Size(1100,720);MinimumSize=new Size(660,440);StartPosition=FormStartPosition.CenterParent;name.Text=source.Name+" - edited";KeyPreview=true;
            TableLayoutPanel layout=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(8),ColumnCount=1,RowCount=4};layout.RowStyles.Add(new RowStyle(SizeType.Absolute,65));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,70));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,42));Controls.Add(layout);
            FlowLayoutPanel bar=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoScroll=true,WrapContents=true};layout.Controls.Add(bar,0,0);
            B(bar,"Zoom -",delegate{Zoom(1/1.5);});B(bar,"Zoom +",delegate{Zoom(1.5);});B(bar,"Undo",Undo);B(bar,"Redo",Redo);B(bar,"Delete selected",DeleteSelected);bar.Controls.Add(new Label{Text="Click a note to select; drag to move; drag right edge to resize. Click empty space then Add.",AutoSize=true,MaximumSize=new Size(650,0),Margin=new Padding(5,8,0,0)});
            TableLayoutPanel grid=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=2};grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,18));grid.RowStyles.Add(new RowStyle(SizeType.Percent,100));grid.RowStyles.Add(new RowStyle(SizeType.Absolute,18));grid.Controls.Add(canvas,0,0);grid.Controls.Add(time,0,1);grid.Controls.Add(pitchScroll,1,0);layout.Controls.Add(grid,0,1);
            FlowLayoutPanel fields=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=true,AutoScroll=true};layout.Controls.Add(fields,0,2);L(fields,"MIDI pitch",pitch);L(fields,"Channel",channel);L(fields,"Velocity",velocity);L(fields,"Start (s)",start);L(fields,"Length (s)",length);B(fields,"Apply",delegate{if(selected!=null)Commit(selected);else status.Text="Select a note first, or use Add.";});B(fields,"Add",delegate{Commit(null);});
            FlowLayoutPanel footer=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoScroll=true};layout.Controls.Add(footer,0,3);L(footer,"Copy name",name);B(footer,"Save copy",delegate{CopyName=name.Text;Edited=working;DialogResult=DialogResult.OK;Close();});B(footer,"Cancel",delegate{DialogResult=DialogResult.Cancel;Close();});footer.Controls.Add(status);
            canvas.EditClick+=delegate(RollNote n,double ms,int p){selected=n;if(n==null){pitch.Value=p;start.Value=Clamp(start,(decimal)(ms/1000));status.Text="Empty position selected. Add creates a note.";}else{pitch.Value=n.Pitch;channel.Value=n.Channel+1;velocity.Value=n.Velocity;start.Value=Clamp(start,(decimal)(n.Start/1000));length.Value=Clamp(length,(decimal)((n.End-n.Start)/1000));status.Text=RollData.Name(n.Pitch);}};
            canvas.EditDrag+=delegate(RollNote n,double delta,int sem,bool resize){selected=n;if(resize)length.Value=Clamp(length,(decimal)((n.End-n.Start+delta)/1000));else{start.Value=Clamp(start,(decimal)((n.Start+delta)/1000));pitch.Value=Clamp(pitch,n.Pitch+sem);}Commit(n);};
            canvas.Wheel+=delegate(int d,bool ctrl,bool sh){if(ctrl)Zoom(Math.Pow(1.35,d/120.0));else if(sh){canvas.LeftMs-=d/120.0*canvas.WindowMs/5;Bars();}else{canvas.TopPitch+=d/120*3;Bars();}};
            canvas.Resize+=delegate{Bars();};time.ValueChanged+=delegate{if(!syncing){canvas.LeftMs=time.Value;canvas.Invalidate();}};pitchScroll.ValueChanged+=delegate{if(!syncing){canvas.TopPitch=127-pitchScroll.Value;canvas.Invalidate();}};
            int center=canvas.LoadSong(working,0);canvas.TopPitch=center+8;Bars();
        }
        static decimal Clamp(NumericUpDown n,decimal v){return Math.Max(n.Minimum,Math.Min(n.Maximum,v));}
        void Zoom(double factor){canvas.PixelsPerSecond=Math.Max(1,Math.Min(1600,canvas.PixelsPerSecond*factor));Bars();}
        void Bars(){syncing=true;int page=(int)Math.Max(1,Math.Min(14400000,canvas.WindowMs));int max=(int)Math.Max(0,Math.Ceiling(canvas.Duration+4000-canvas.WindowMs));time.LargeChange=page;time.SmallChange=Math.Max(1,page/10);time.Maximum=max+page-1;canvas.LeftMs=Math.Max(0,Math.Min(max,canvas.LeftMs));time.Value=(int)canvas.LeftMs;int rows=Math.Min(128,canvas.VisibleRows);pitchScroll.Maximum=127;pitchScroll.LargeChange=rows;canvas.TopPitch=Math.Max(rows-1,Math.Min(127,canvas.TopPitch));pitchScroll.Value=127-canvas.TopPitch;syncing=false;canvas.Invalidate();}
        void RefreshNotes(){double left=canvas.LeftMs;int top=canvas.TopPitch;canvas.LoadSong(working,0);canvas.LeftMs=left;canvas.TopPitch=top;selected=null;Bars();}
        void Commit(RollNote n){Song before=NoteEditing.Copy(working);try{NoteEditing.Change(working,n,(int)pitch.Value,(int)channel.Value-1,(int)velocity.Value,(double)start.Value*1000,(double)length.Value*1000);Remember(before);RefreshNotes();status.Text="Note saved in editor.";}catch(Exception ex){status.Text=ex.Message;MessageBox.Show(this,ex.Message,"Note edit");}}
        void DeleteSelected(){if(selected==null)return;Song before=NoteEditing.Copy(working);try{NoteEditing.Delete(working,selected);Remember(before);RefreshNotes();}catch(Exception ex){MessageBox.Show(this,ex.Message,"Delete note");}}
        void Remember(Song before){if(undo.Count>=12)undo.Clear();undo.Push(before);redo.Clear();}
        void Undo(){if(undo.Count==0)return;redo.Push(working);working=undo.Pop();RefreshNotes();}
        void Redo(){if(redo.Count==0)return;undo.Push(working);working=redo.Pop();RefreshNotes();}
    }
    public sealed partial class MainForm {
        void OpenNoteEditor(){if(loaded==null){MessageBox.Show(this,"Select or import a MIDI song first.");return;}if(playing){MessageBox.Show(this,"Stop playback before editing.");return;}
            using(NoteEditorForm editor=new NoteEditorForm(loaded)){if(editor.ShowDialog(this)!=DialogResult.OK)return;string tmp=null;try{Directory.CreateDirectory(libraryPath);string dest=UniquePath(editor.CopyName);tmp=dest+".tmp";NoteEditing.Save(editor.Edited,tmp);Song.Load(tmp);File.Move(tmp,dest);RefreshLibrary(dest);playStatus.Text="Edited MIDI saved as a separate library song.";}catch(Exception ex){MessageBox.Show(this,ex.Message,"Save edited MIDI");}finally{if(tmp!=null&&File.Exists(tmp))try{File.Delete(tmp);}catch{}}}
        }
    }
}
