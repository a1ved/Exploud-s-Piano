using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ParsecPiano {
    internal sealed class RollNote {
        public int Pitch, Channel, Velocity;
        public double Start, End;
        public SongEvent OnEvent, OffEvent;
    }
    internal static class RollData {
        public static List<RollNote> Extract(Song song) {
            List<RollNote> notes=new List<RollNote>();
            if(song==null)return notes;
            Queue<RollNote>[,] active=new Queue<RollNote>[16,128];
            foreach(SongEvent e in song.Events) {
                if(e.Tempo>0)continue;
                int kind=(int)(e.Message&240),c=(int)(e.Message&15),p=(int)((e.Message>>8)&127),v=(int)((e.Message>>16)&127);
                if(kind==144 && v>0) {
                    RollNote n=new RollNote{Pitch=p,Channel=c,Velocity=v,Start=e.Ms,End=song.Duration,OnEvent=e};
                    notes.Add(n); if(active[c,p]==null)active[c,p]=new Queue<RollNote>();active[c,p].Enqueue(n);
                } else if(kind==128 || (kind==144 && v==0)) {
                    if(active[c,p]!=null && active[c,p].Count>0){RollNote ended=active[c,p].Dequeue();ended.End=e.Ms;ended.OffEvent=e;}
                } else if(kind==176 && (p==120||p==123||p>=124)) {
                    for(int i=0;i<128;i++)if(active[c,i]!=null)while(active[c,i].Count>0)active[c,i].Dequeue().End=e.Ms;
                }
            }
            return notes;
        }
        public static string Name(int pitch) {
            string[] names={"C","C#","D","D#","E","F","F#","G","G#","A","A#","B"};
            return names[pitch%12]+(pitch/12-1);
        }
        public static void SelfTest(string path) {
            Song song=Song.Load(path);List<RollNote> actual=Extract(song);
            if(actual.Count!=song.NoteCount || actual.Count!=10)throw new Exception("Piano roll fixture note count failed");
            foreach(RollNote n in actual)if(n.End<n.Start||n.End>song.Duration)throw new Exception("Piano roll fixture timing failed");
            Song test=new Song{Duration=1000};
            test.Events.Add(new SongEvent{Ms=0,Message=Midi.Pack(144,60,90)});
            test.Events.Add(new SongEvent{Ms=100,Message=Midi.Pack(144,60,80)});
            test.Events.Add(new SongEvent{Ms=200,Message=Midi.Pack(145,60,70)});
            test.Events.Add(new SongEvent{Ms=300,Message=Midi.Pack(144,60,0)});
            test.Events.Add(new SongEvent{Ms=400,Message=Midi.Pack(128,60,0)});
            test.Events.Add(new SongEvent{Ms=500,Message=Midi.Pack(177,123,0)});
            test.Events.Add(new SongEvent{Ms=600,Message=Midi.Pack(144,64,50)});
            actual=Extract(test);
            if(actual.Count!=4||actual[0].End!=300||actual[1].End!=400||actual[2].End!=500||actual[3].End!=1000||Name(60)!="C4")throw new Exception("Piano roll note pairing failed");
        }
    }
    internal sealed class RollCanvas : Control {
        const int KeysWidth=60, Ruler=29, Row=18;
        static readonly Color[] Palette={Color.FromArgb(70,150,234),Color.FromArgb(46,196,160),Color.FromArgb(238,179,83),Color.FromArgb(179,130,235),Color.FromArgb(238,115,128),Color.FromArgb(95,201,224),Color.FromArgb(210,151,91),Color.FromArgb(140,180,90),Color.FromArgb(217,136,203),Color.FromArgb(157,165,180),Color.FromArgb(95,124,240),Color.FromArgb(99,211,124),Color.FromArgb(246,149,90),Color.FromArgb(176,185,243),Color.FromArgb(68,185,182),Color.FromArgb(227,111,176)};
        readonly List<RollNote>[] rows=new List<RollNote>[128];
        readonly double[] longest=new double[128];
        readonly ToolTip tips=new ToolTip();
        RollNote hovered;
        public RollNote Selected;
        public bool EditMode;
        public event Action<RollNote,double,int> EditClick;
        public event Action<RollNote,double,int,bool> EditDrag;
        RollNote dragNote; Point dragOrigin; bool resizeDrag;
        public double LeftMs, Position, Duration, PixelsPerSecond=100, LoopStart=-1, LoopEnd=-1;
        public int TopPitch=83, Filter=-1, Transpose;
        public bool[] EnabledChannels=new bool[16];
        public bool HasSong;
        public event Action<double> Seek;
        public event Action<int,bool,bool> Wheel;
        public int VisibleRows {get{return Math.Max(1,(ClientSize.Height-Ruler+Row-1)/Row);}}
        public double WindowMs {get{return Math.Max(1,ClientSize.Width-KeysWidth)*1000.0/PixelsPerSecond;}}
        public RollCanvas(){DoubleBuffered=true;ResizeRedraw=true;BackColor=Color.FromArgb(19,25,38);ForeColor=Color.White;for(int p=0;p<128;p++)rows[p]=new List<RollNote>();for(int c=0;c<16;c++)EnabledChannels[c]=true;TabStop=true;}
        public int LoadSong(Song song,int shift) {
            HasSong=song!=null;Duration=song==null?0:song.Duration;Transpose=shift;LeftMs=Position=0;int min=127,max=0;
            for(int p=0;p<128;p++){rows[p].Clear();longest[p]=0;}
            foreach(RollNote n in RollData.Extract(song)) {int p=n.Pitch+(n.Channel==9?0:shift);if(p<0||p>127)continue;rows[p].Add(n);longest[p]=Math.Max(longest[p],n.End-n.Start);min=Math.Min(min,p);max=Math.Max(max,p);}
            hovered=null;Selected=null;dragNote=null;tips.Hide(this);Invalidate();return max>=min?(min+max)/2:60;
        }
        public void SetTranspose(Song song,int shift){double left=LeftMs,pos=Position;LoadSong(song,shift);LeftMs=left;Position=pos;}
        static int Lower(List<RollNote> a,double ms){int l=0,r=a.Count;while(l<r){int m=(l+r)/2;if(a[m].Start<ms)l=m+1;else r=m;}return l;}
        float X(double ms){return KeysWidth+(float)((ms-LeftMs)*PixelsPerSecond/1000);}
        bool Black(int p){int n=p%12;return n==1||n==3||n==6||n==8||n==10;}
        string Stamp(double ms){TimeSpan t=TimeSpan.FromMilliseconds(Math.Max(0,ms));return ((int)t.TotalMinutes)+":"+t.Seconds.ToString("00")+(PixelsPerSecond>=180?"."+(t.Milliseconds/100):"");}
        protected override void OnPaint(PaintEventArgs e){
            base.OnPaint(e);Graphics g=e.Graphics;int w=ClientSize.Width,h=ClientSize.Height;if(w<=KeysWidth||h<=Ruler)return;
            g.Clear(BackColor);double right=LeftMs+WindowMs;
            using(SolidBrush brush=new SolidBrush(Color.White))using(Pen pen=new Pen(Color.White))using(Font small=new Font("Segoe UI",8))using(Font bold=new Font("Segoe UI",8,FontStyle.Bold)) {
                for(int p=TopPitch,i=0;p>=0&&i<VisibleRows;p--,i++){
                    int y=Ruler+i*Row;bool black=Black(p);
                    brush.Color=black?Color.FromArgb(28,36,51):Color.FromArgb(37,46,62);g.FillRectangle(brush,KeysWidth,y,w-KeysWidth,Row);
                    brush.Color=black?Color.FromArgb(42,49,61):Color.FromArgb(230,234,240);g.FillRectangle(brush,0,y,KeysWidth-1,Row-1);
                    brush.Color=black?Color.Gainsboro:Color.FromArgb(28,36,51);g.DrawString(RollData.Name(p),p%12==0?bold:small,brush,5,y+1);
                    pen.Color=p%12==0?Color.FromArgb(77,91,112):Color.FromArgb(44,54,71);g.DrawLine(pen,KeysWidth,y,w,y);
                }
                GraphicsState state=g.Save();g.SetClip(new Rectangle(KeysWidth,Ruler,w-KeysWidth,h-Ruler));
                if(LoopStart>=0&&LoopEnd>LoopStart){brush.Color=Color.FromArgb(45,100,170,235);float a=Math.Max(KeysWidth,X(LoopStart)),b=Math.Min(w,X(LoopEnd));if(b>a)g.FillRectangle(brush,a,Ruler,b-a,h-Ruler);}
                double step=1000;double[] steps={100,250,500,1000,2000,5000,10000,30000,60000,120000,300000,600000,1800000,3600000};foreach(double s in steps){step=s;if(s*PixelsPerSecond/1000>=75)break;}
                for(double t=Math.Floor(LeftMs/step)*step;t<=right;t+=step){float x=X(t);pen.Color=Color.FromArgb(74,87,106);g.DrawLine(pen,x,Ruler,x,h);}
                for(int p=TopPitch,i=0;p>=0&&i<VisibleRows;p--,i++){
                    int y=Ruler+i*Row;List<RollNote> a=rows[p];int start=Lower(a,LeftMs-longest[p]);
                    for(int j=start;j<a.Count&&a[j].Start<=right;j++){
                        RollNote n=a[j];if(n.End<LeftMs||(Filter>=0&&n.Channel!=Filter))continue;
                        float x=Math.Max(KeysWidth,X(n.Start)),end=Math.Min(w,X(n.End));float width=Math.Max(2,end-x);
                        bool on=EnabledChannels[n.Channel],current=on&&Position>=n.Start&&Position<n.End;
                        brush.Color=on?Palette[n.Channel]:Color.FromArgb(86,92,107);if(current)brush.Color=ControlPaint.Light(brush.Color);g.FillRectangle(brush,x,y+2,width,Row-4);
                        if(current||n==Selected){pen.Color=n==Selected?Color.Gold:Color.White;g.DrawRectangle(pen,x,y+2,Math.Max(1,width-1),Row-5);}
                        if(width>42){brush.Color=Color.FromArgb(18,24,35);g.DrawString(RollData.Name(p),small,brush,x+2,y+1);}
                    }
                }
                g.Restore(state);brush.Color=Color.FromArgb(19,25,38);g.FillRectangle(brush,0,0,w,Ruler);
                brush.Color=Color.Gainsboro;g.DrawString("NOTE",bold,brush,5,7);
                for(double t=Math.Ceiling(LeftMs/step)*step;t<=right;t+=step){float x=X(t);pen.Color=Color.FromArgb(90,103,124);g.DrawLine(pen,x,Ruler-7,x,Ruler);g.DrawString(Stamp(t),small,brush,x+3,4);}
                if(HasSong&&Position>=LeftMs&&Position<=right){float x=X(Position);pen.Color=Color.FromArgb(255,212,107);pen.Width=2;g.DrawLine(pen,x,0,x,h);brush.Color=pen.Color;g.FillPolygon(brush,new PointF[]{new PointF(x-5,0),new PointF(x+5,0),new PointF(x,8)});}
                if(!HasSong){brush.Color=Color.White;g.DrawString("Import or select a MIDI song in Songs / Composer.",Font,brush,KeysWidth+12,Ruler+20);}
            }
        }
        RollNote Hit(int x,int y) {
            if(x<KeysWidth||y<Ruler)return null;int p=TopPitch-(y-Ruler)/Row;if(p<0||p>127)return null;
            double ms=LeftMs+(x-KeysWidth)*1000.0/PixelsPerSecond;List<RollNote> a=rows[p];RollNote hit=null;
            for(int j=Lower(a,ms-longest[p]-4000/PixelsPerSecond);j<a.Count&&a[j].Start<=ms+2000/PixelsPerSecond;j++)if(a[j].End+3000/PixelsPerSecond>=ms&&(Filter<0||a[j].Channel==Filter))hit=a[j];return hit;
        }
        protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);Focus();if(e.Button!=MouseButtons.Left||!HasSong||e.X<KeysWidth)return;
            double ms=Math.Max(0,LeftMs+(e.X-KeysWidth)*1000.0/PixelsPerSecond);
            if(EditMode&&e.Y>=Ruler){Selected=Hit(e.X,e.Y);dragNote=Selected;dragOrigin=e.Location;resizeDrag=Selected!=null&&Math.Abs(X(Selected.End)-e.X)<=7;Capture=dragNote!=null;int pitch=Math.Max(0,Math.Min(127,TopPitch-(e.Y-Ruler)/Row));if(EditClick!=null)EditClick(Selected,ms,pitch);Invalidate();return;}
            if(Seek!=null)Seek(Math.Min(Duration,ms));
        }
        protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);RollNote n=dragNote;dragNote=null;Capture=false;if(n==null||!EditMode||e.Button!=MouseButtons.Left)return;int dx=e.X-dragOrigin.X,dy=e.Y-dragOrigin.Y;if(Math.Abs(dx)<3&&Math.Abs(dy)<3)return;if(EditDrag!=null)EditDrag(n,dx*1000.0/PixelsPerSecond,(int)Math.Round(-dy/(double)Row),resizeDrag);}
        protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);if(!Capture)dragNote=null;}
        protected override void OnMouseWheel(MouseEventArgs e){base.OnMouseWheel(e);if(Wheel!=null)Wheel(e.Delta,(ModifierKeys&Keys.Control)!=0,(ModifierKeys&Keys.Shift)!=0);}
        protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);RollNote match=null;int p=TopPitch-(e.Y-Ruler)/Row;
            if(e.X>=KeysWidth&&e.Y>=Ruler&&p>=0&&p<128){double ms=LeftMs+(e.X-KeysWidth)*1000.0/PixelsPerSecond;List<RollNote> a=rows[p];for(int j=Lower(a,ms-longest[p]-20);j<a.Count&&a[j].Start<=ms;j++)if(a[j].End+2000/PixelsPerSecond>=ms&&(Filter<0||a[j].Channel==Filter))match=a[j];}
            if(match!=hovered){hovered=match;tips.SetToolTip(this,match==null?"":RollData.Name(p)+" | Channel "+(match.Channel+1)+" | Velocity "+match.Velocity+"\nStart "+(match.Start/1000).ToString("0.000")+" s | Length "+((match.End-match.Start)/1000).ToString("0.000")+" s");}}
        protected override void Dispose(bool disposing){if(disposing)tips.Dispose();base.Dispose(disposing);}
    }
    public sealed partial class MainForm {
        TabPage rollPage; RollCanvas rollCanvas; HScrollBar rollTime; VScrollBar rollPitch; CheckBox rollFollow; ComboBox rollFilter; Label rollInfo,rollPosition,rollZoom; Button rollPlay,rollPause,rollStop; bool rollUpdating; Song rollSong;
        void BuildPianoRoll(){
            rollPage=new TabPage("Piano roll");rollPage.BackColor=BackColor;tabs.TabPages.Add(rollPage);
            TableLayoutPanel layout=new TableLayoutPanel();layout.Dock=DockStyle.Fill;layout.Padding=new Padding(10);layout.ColumnCount=1;layout.RowCount=5;
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute,34));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,76));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,30));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,45));rollPage.Controls.Add(layout);
            rollInfo=new Label{Dock=DockStyle.Fill,Font=new Font("Segoe UI",13,FontStyle.Bold),AutoEllipsis=true,Text="Piano roll"};layout.Controls.Add(rollInfo,0,0);
            FlowLayoutPanel tools=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=true,AutoScroll=true};layout.Controls.Add(tools,0,1);
            rollPlay=RollButton(tools,"Play",65,delegate{StartSong();});rollPause=RollButton(tools,"Pause",75,delegate{TogglePause();});rollStop=RollButton(tools,"Stop",65,delegate{ReleaseAll();});
            RollButton(tools,"-10 s",62,delegate{MovePlayback((playing?PlaybackPosition:seekPosition)-10000);});RollButton(tools,"+10 s",62,delegate{MovePlayback((playing?PlaybackPosition:seekPosition)+10000);});
            RollButton(tools,"Zoom -",74,delegate{ChangeRollZoom(rollCanvas.PixelsPerSecond/1.5);});RollButton(tools,"Zoom +",74,delegate{ChangeRollZoom(rollCanvas.PixelsPerSecond*1.5);});RollButton(tools,"Fit song",76,delegate{ChangeRollZoom(Math.Max(0.03,Math.Max(1,rollCanvas.ClientSize.Width-60)*1000.0/Math.Max(1,rollCanvas.Duration)));SetRollLeft(0);rollFollow.Checked=false;});
            rollFollow=new CheckBox{Text="Follow playback",AutoSize=true,Checked=true,Margin=new Padding(6,8,5,0)};tools.Controls.Add(rollFollow);rollFollow.CheckedChanged+=delegate{if(rollFollow.Checked)FollowRoll(true);};
            RollButton(tools,"Go to playhead",119,delegate{FollowRoll(true);});
            RollButton(tools,"Edit notes",95,delegate{OpenNoteEditor();});
            FlowLayoutPanel options=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false};layout.Controls.Add(options,0,2);
            options.Controls.Add(new Label{Text="View:",AutoSize=true,Margin=new Padding(1,6,2,0)});rollFilter=new ComboBox{Width=150,DropDownStyle=ComboBoxStyle.DropDownList};options.Controls.Add(rollFilter);rollFilter.Items.Add("All channels");for(int i=0;i<16;i++)rollFilter.Items.Add("Channel "+(i+1));rollFilter.SelectedIndex=0;
            rollFilter.SelectedIndexChanged+=delegate{if(rollCanvas!=null){rollCanvas.Filter=rollFilter.SelectedIndex-1;rollCanvas.Invalidate();}};
            rollPosition=new Label{AutoSize=true,Margin=new Padding(8,6,5,0)};options.Controls.Add(rollPosition);rollZoom=new Label{AutoSize=true,Margin=new Padding(8,6,0,0)};options.Controls.Add(rollZoom);
            TableLayoutPanel grid=new TableLayoutPanel{Dock=DockStyle.Fill,Margin=System.Windows.Forms.Padding.Empty,ColumnCount=2,RowCount=2};grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,18));grid.RowStyles.Add(new RowStyle(SizeType.Percent,100));grid.RowStyles.Add(new RowStyle(SizeType.Absolute,18));layout.Controls.Add(grid,0,3);
            rollCanvas=new RollCanvas{Dock=DockStyle.Fill,Margin=System.Windows.Forms.Padding.Empty};rollTime=new HScrollBar{Dock=DockStyle.Fill,Margin=System.Windows.Forms.Padding.Empty};rollPitch=new VScrollBar{Dock=DockStyle.Fill,Margin=System.Windows.Forms.Padding.Empty};grid.Controls.Add(rollCanvas,0,0);grid.Controls.Add(rollTime,0,1);grid.Controls.Add(rollPitch,1,0);
            Label guide=new Label{Text="Click notes or timeline to seek. Drag the bottom bar to explore future notes. Wheel = pitch, Shift+wheel = time, Ctrl+wheel = zoom. Gray notes are muted. Blocks show MIDI key duration, not pedal decay.",Dock=DockStyle.Fill,ForeColor=muted};layout.Controls.Add(guide,0,4);
            rollCanvas.Seek+=delegate(double ms){MovePlayback(ms);};
            rollCanvas.Wheel+=delegate(int delta,bool ctrl,bool shiftKey){if(ctrl)ChangeRollZoom(rollCanvas.PixelsPerSecond*Math.Pow(1.35,delta/120.0));else if(shiftKey){rollFollow.Checked=false;SetRollLeft(rollCanvas.LeftMs-delta/120.0*rollCanvas.WindowMs/5);}else SetRollPitch(rollCanvas.TopPitch+delta/120*3);};
            rollTime.ValueChanged+=delegate{if(!rollUpdating){rollFollow.Checked=false;rollCanvas.LeftMs=rollTime.Value;rollCanvas.Invalidate();}};
            rollPitch.ValueChanged+=delegate{if(!rollUpdating){rollCanvas.TopPitch=127-rollPitch.Value;rollCanvas.Invalidate();}};
            rollCanvas.Resize+=delegate{UpdateRollBars();};
            transpose.ValueChanged+=delegate{if(rollCanvas!=null&&loaded!=null){rollCanvas.SetTranspose(loaded,(int)transpose.Value);SetRollPitch(rollCanvas.TopPitch);UpdateRollBars();}};
            channelsList.ItemCheck+=delegate(object sender,ItemCheckEventArgs e){if(rollCanvas!=null){ChannelItem item=channelsList.Items[e.Index] as ChannelItem;if(item!=null){rollCanvas.EnabledChannels[item.Id]=e.NewValue==CheckState.Checked&&(!(item.Id==9&&(noDrums.Checked||pianoOnly.Checked||(songOutput!=null&&songOutput.SelectedIndex==1))));rollCanvas.Invalidate();}}};
            noDrums.CheckedChanged+=delegate{SyncRollChannels();};pianoOnly.CheckedChanged+=delegate{SyncRollChannels();};
            tabs.SelectedIndexChanged+=delegate{if(tabs.SelectedTab==rollPage){UpdateRollBars();UpdateRollUI();if(rollFollow.Checked)FollowRoll(false);}};
            SyncRollSong();UpdateRollUI();
        }
        Button RollButton(FlowLayoutPanel p,string text,int width,Action action){Button b=new SmashButton{Text=text,Width=width,Height=29,Margin=new Padding(2)};b.Click+=delegate{action();};p.Controls.Add(b);return b;}
        int RollMaxLeft(){if(rollCanvas==null)return 0;return (int)Math.Ceiling(Math.Max(0,rollCanvas.Duration-rollCanvas.WindowMs));}
        void UpdateRollBars(){if(rollCanvas==null||rollTime==null||rollPitch==null)return;rollUpdating=true;
            int page=(int)Math.Max(1,Math.Min(14400000,rollCanvas.WindowMs));int max=RollMaxLeft();rollTime.LargeChange=page;rollTime.SmallChange=Math.Max(1,page/12);rollTime.Maximum=max+page-1;rollTime.Value=Math.Max(0,Math.Min(max,(int)rollCanvas.LeftMs));rollCanvas.LeftMs=rollTime.Value;
            int rows=Math.Min(128,rollCanvas.VisibleRows);rollPitch.LargeChange=rows;rollPitch.SmallChange=1;rollPitch.Maximum=127;rollCanvas.TopPitch=Math.Max(rows-1,Math.Min(127,rollCanvas.TopPitch));rollPitch.Value=127-rollCanvas.TopPitch;
            rollUpdating=false;rollZoom.Text=rollCanvas.PixelsPerSecond.ToString("0.##")+" px/s";rollCanvas.Invalidate();
        }
        void SetRollLeft(double ms){if(rollCanvas==null)return;rollCanvas.LeftMs=Math.Max(0,Math.Min(ms,RollMaxLeft()));UpdateRollBars();}
        void SetRollPitch(int pitch){if(rollCanvas==null)return;rollCanvas.TopPitch=Math.Max(Math.Min(127,rollCanvas.VisibleRows-1),Math.Min(127,pitch));UpdateRollBars();}
        void ChangeRollZoom(double value){if(rollCanvas==null)return;double center=rollFollow.Checked?rollCanvas.Position:rollCanvas.LeftMs+rollCanvas.WindowMs/2;rollCanvas.PixelsPerSecond=Math.Max(0.03,Math.Min(1600,value));SetRollLeft(center-rollCanvas.WindowMs*(rollFollow.Checked?0.25:0.5));}
        void FollowRoll(bool force){if(rollCanvas==null)return;double pos=rollCanvas.Position;double left=rollCanvas.LeftMs,window=rollCanvas.WindowMs;if(force||pos<left||pos>left+window*0.82)SetRollLeft(pos-window*0.22);}
        void SyncRollChannels(){if(rollCanvas==null||channelsList==null)return;Array.Clear(rollCanvas.EnabledChannels,0,16);foreach(object obj in channelsList.CheckedItems){int c=((ChannelItem)obj).Id;rollCanvas.EnabledChannels[c]=c!=9||(!noDrums.Checked&&!pianoOnly.Checked&&(songOutput==null||songOutput.SelectedIndex!=1));}rollCanvas.Invalidate();}
        void SyncRollSong(){if(rollCanvas==null||(rollSong==loaded&&rollInfo.Text!="Piano roll"))return;rollSong=loaded;int center=rollCanvas.LoadSong(loaded,(int)transpose.Value);rollFilter.SelectedIndex=0;SetRollPitch(center+Math.Max(1,rollCanvas.VisibleRows)/2);rollInfo.Text=loaded==null?"No song selected":loaded.Name+"  |  "+loaded.NoteCount+" notes";SyncRollChannels();ShowRollPosition(0);}
        void ShowRollPosition(double ms){if(rollCanvas==null)return;rollCanvas.Position=ms;rollCanvas.LoopStart=loopSection.Checked?(double)loopA.Value*1000:-1;rollCanvas.LoopEnd=loopSection.Checked?(double)loopB.Value*1000:-1;rollPosition.Text=TimeText(ms)+" / "+TimeText(rollCanvas.Duration);if(tabs.SelectedTab==rollPage){if(rollFollow.Checked)FollowRoll(false);rollCanvas.Invalidate();}}
        void UpdateRollUI(){if(rollPlay==null)return;SyncRollSong();rollPlay.Enabled=loaded!=null&&SongOutputReady&&!playing;rollPause.Enabled=playing;rollPause.Text=paused?"Resume":"Pause";rollStop.Enabled=loaded!=null;SyncRollChannels();}
    }
}
