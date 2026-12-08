using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ParsecPiano {
    // Native controls remain intact: only the presentation and navigation are replaced.
    internal static class SmashTheme {
        internal static readonly Color Ink=Color.FromArgb(23,24,28), Red=Color.FromArgb(224,35,53);
        internal static bool DarkWorkspace, Angular=true;
        internal static Color Paper { get { return DarkWorkspace?Color.FromArgb(36,38,47):Color.FromArgb(248,248,246); } }
        internal static Color Quiet { get { return DarkWorkspace?Color.FromArgb(190,195,210):Color.FromArgb(75,78,87); } }
        internal static Color TextColor { get { return DarkWorkspace?Color.FromArgb(238,240,245):Ink; } }
        internal static Color Surface { get { return DarkWorkspace?Color.FromArgb(51,54,66):Color.White; } }
        internal static Color Contrast(Color c) { return (c.R*299+c.G*587+c.B*114)>=150000?Ink:Color.White; }
        internal static Color Light(Color c,int percent) { return Color.FromArgb(c.R+(255-c.R)*percent/100,c.G+(255-c.G)*percent/100,c.B+(255-c.B)*percent/100); }
        internal static Color Dark(Color c,int percent) { return Color.FromArgb(c.R*(100-percent)/100,c.G*(100-percent)/100,c.B*(100-percent)/100); }
        internal static Point[] Slant(Rectangle r,int cut) { return new Point[]{new Point(r.Left+cut,r.Top),new Point(r.Right,r.Top),new Point(r.Right-cut,r.Bottom),new Point(r.Left,r.Bottom)}; }
        internal static void Fill(Graphics g,Color c,Point[] path) { using(SolidBrush b=new SolidBrush(c))g.FillPolygon(b,path); }
    }
    internal sealed class SmashDeck : TabControl {
        public SmashDeck(){Appearance=TabAppearance.FlatButtons;SizeMode=TabSizeMode.Fixed;ItemSize=new Size(1,1);Multiline=false;}
        protected override void WndProc(ref Message m){
            // TCM_ADJUSTRECT: let the selected page occupy the client area, hiding the native tab strip.
            if(m.Msg==0x1328&&!DesignMode){m.Result=IntPtr.Zero;return;}
            base.WndProc(ref m);
        }
    }
    internal class SmashButton : Button {
        bool hover,down;
        internal Color Accent=SmashTheme.Red;
        internal bool Primary, Danger, KeepStateColor;
        public SmashButton(){FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;UseVisualStyleBackColor=false;Cursor=Cursors.Hand;SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.UserPaint,true);}
        protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;Invalidate();}
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=false;down=false;Invalidate();}
        protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);down=true;Invalidate();}
        protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);down=false;Invalidate();}
        protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);down=false;Invalidate();}
        protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
        protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
        protected override void OnPaint(PaintEventArgs e){
            Graphics g=e.Graphics;g.Clear(Parent==null?SmashTheme.Paper:Parent.BackColor);if(Width<12||Height<10)return;g.SmoothingMode=SmoothingMode.AntiAlias;
            int cut=SmashTheme.Angular?Math.Min(9,Height/4):0;Rectangle box=new Rectangle(1,1,Width-4,Height-4);if(down&&Enabled)box.Offset(1,1);
            Color fill=KeepStateColor?BackColor:Danger?Color.FromArgb(155,29,42):Primary?SmashTheme.Dark(Accent,24):SmashTheme.Surface;
            bool lightText=KeepStateColor||Danger||Primary;
            if(!Enabled){fill=Color.FromArgb(218,219,220);lightText=false;}
            else if(hover)fill=lightText||SmashTheme.DarkWorkspace?SmashTheme.Light(fill,12):SmashTheme.Light(Accent,80);
            Rectangle shadow=box;shadow.Offset(2,2);SmashTheme.Fill(g,Enabled?SmashTheme.Ink:Color.FromArgb(158,159,163),SmashTheme.Slant(shadow,cut));
            Point[] outline=SmashTheme.Slant(box,cut);SmashTheme.Fill(g,fill,outline);using(Pen p=new Pen(Enabled?SmashTheme.Ink:Color.FromArgb(158,159,163),1.5f))g.DrawPolygon(p,outline);
            if(Enabled&&!lightText&&SmashTheme.Angular){SmashTheme.Fill(g,Accent,new Point[]{new Point(box.Left+cut,box.Top+2),new Point(box.Left+cut+4,box.Top+2),new Point(box.Left+5,box.Bottom-2),new Point(box.Left+2,box.Bottom-2)});}
            Color text=Enabled?SmashTheme.Contrast(fill):Color.FromArgb(90,93,100);
            Rectangle textRect=Rectangle.Inflate(box,-cut-2,-2);
            if(textRect.Width>0&&textRect.Height>0)TextRenderer.DrawText(g,Text,Font,textRect,text,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
            if(Focused&&ShowFocusCues){Rectangle focus=Rectangle.Inflate(box,-cut-1,-5);if(focus.Width>0&&focus.Height>0)ControlPaint.DrawFocusRectangle(g,focus,text,fill);}
        }
    }
    internal sealed class ModeTile : Button {
        internal string Number, Title, Subtitle;
        internal Color Accent;
        internal bool Selected, Compact;
        bool hover;
        readonly Font titleFont=new Font("Segoe UI",13,FontStyle.Bold|FontStyle.Italic), smallFont=new Font("Segoe UI",8,FontStyle.Bold);
        internal ModeTile(string num,string title,string subtitle,Color accent){Number=num;Title=title;Subtitle=subtitle;Accent=accent;Text=title;AccessibleName=title+" - "+subtitle;FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;UseVisualStyleBackColor=false;Cursor=Cursors.Hand;SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);}
        protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;Invalidate();}
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=false;Invalidate();}
        protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
        protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
        protected override void OnPaint(PaintEventArgs e){
            Graphics g=e.Graphics;g.Clear(Parent.BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;if(Width<30||Height<30)return;
            Rectangle r=new Rectangle(2,2,Width-6,Height-6);Point[] shape=SmashTheme.Slant(r,SmashTheme.Angular?10:0);
            SmashTheme.Fill(g,Selected?Accent:hover?SmashTheme.Light(Accent,75):Color.FromArgb(50,52,59),shape);
            if(Selected||hover||Focused){using(Pen p=new Pen(Color.White,Selected?2:1))g.DrawPolygon(p,shape);}
            Color fg=Selected?SmashTheme.Contrast(Accent):hover?SmashTheme.Ink:Color.White;
            if(Selected){ // Selected pointer, not merely a color change.
                SmashTheme.Fill(g,Color.White,new Point[]{new Point(r.Right-17,r.Top+7),new Point(r.Right-7,r.Top+13),new Point(r.Right-17,r.Top+19)});
            }
            TextRenderer.DrawText(g,Number,smallFont,new Rectangle(13,6,28,15),Selected||hover?fg:Accent,TextFormatFlags.NoPadding|TextFormatFlags.SingleLine);
            TextRenderer.DrawText(g,Title,titleFont,new Rectangle(13,Compact?17:20,Width-27,24),fg,TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine);
            if(!Compact)TextRenderer.DrawText(g,Subtitle,smallFont,new Rectangle(13,45,Width-24,15),Selected||hover?fg:Color.FromArgb(198,201,211),TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine);
        }
        protected override void Dispose(bool disposing){if(disposing){titleFont.Dispose();smallFont.Dispose();}base.Dispose(disposing);}
    }
    internal sealed class SmashBanner : Control {
        internal string Mode="SUSTAIN", Detail="Devices / virtual pedal";internal Color Accent=SmashTheme.Red;
        readonly Font brandFont=new Font("Segoe UI",19,FontStyle.Bold|FontStyle.Italic),modeFont=new Font("Segoe UI",20,FontStyle.Bold|FontStyle.Italic),metaFont=new Font("Segoe UI",9,FontStyle.Bold);
        public SmashBanner(){DoubleBuffered=true;ResizeRedraw=true;AccessibleName="Exploud's Piano header";}
        protected override void OnPaint(PaintEventArgs e){
            Graphics g=e.Graphics;g.Clear(SmashTheme.Ink);g.SmoothingMode=SmoothingMode.AntiAlias;int w=Width,h=Height;
            int split=Math.Min(365,w*2/5);SmashTheme.Fill(g,Accent,new Point[]{new Point(0,0),new Point(split+32,0),new Point(split-4,h),new Point(0,h)});
            SmashTheme.Fill(g,SmashTheme.Dark(Accent,20),new Point[]{new Point(0,h-12),new Point(split+1,h-12),new Point(split-4,h),new Point(0,h)});
            SmashTheme.Fill(g,Color.White,new Point[]{new Point(split+35,0),new Point(split+41,0),new Point(split+5,h),new Point(split-1,h)});
            TextRenderer.DrawText(g,"EXPLOUD'S PIANO",brandFont,new Rectangle(16,10,split-10,39),SmashTheme.Contrast(Accent),TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g,"MIDI STUDIO   /   V1.0.0",metaFont,new Rectangle(19,50,split-20,19),SmashTheme.Contrast(Accent),TextFormatFlags.NoPadding|TextFormatFlags.SingleLine);
            int x=split+58;
            TextRenderer.DrawText(g,Mode,modeFont,new Rectangle(x,9,Math.Max(1,w-x-17),40),Color.White,TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g,Detail,metaFont,new Rectangle(x,50,Math.Max(1,w-x-17),19),Color.FromArgb(215,219,225),TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
            using(SolidBrush b=new SolidBrush(Accent))g.FillRectangle(b,0,h-3,w,3);
        }
        protected override void Dispose(bool disposing){if(disposing){brandFont.Dispose();modeFont.Dispose();metaFont.Dispose();}base.Dispose(disposing);}
    }
    public sealed partial class MainForm {
        readonly Color[] modeColors={Color.FromArgb(255,82,89),Color.FromArgb(255,196,49),Color.FromArgb(53,203,233),Color.FromArgb(187,150,251),Color.FromArgb(81,212,154),Color.FromArgb(255,149,69)};
        readonly string[] modeNames={"SUSTAIN","SONGS","SOUNDS","AI MIDI","PIANO ROLL","LIVE"};
        readonly string[] modeDetails={"Devices / virtual pedal","Library / playback / composer","Instrument tones / effects","Audio transcription / MuScriptor","Timeline / note navigation","Laptop audio / performance"};
        ModeTile[] tiles;SmashBanner smashBanner;Label shellStatus;TableLayoutPanel shell;
        void BuildSmashShell(){
            SuspendLayout();
            BackColor=SmashTheme.Paper;Text="Exploud's Piano 1.0.0 - Ultimate UI";
            ClientSize=new Size(1000,850);MinimumSize=new Size(910,650);
            Controls.Remove(tabs);shell=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=3,Margin=System.Windows.Forms.Padding.Empty,Padding=System.Windows.Forms.Padding.Empty,BackColor=SmashTheme.Ink};
            shell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,190));shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            shell.RowStyles.Add(new RowStyle(SizeType.Absolute,82));shell.RowStyles.Add(new RowStyle(SizeType.Percent,100));shell.RowStyles.Add(new RowStyle(SizeType.Absolute,42));
            smashBanner=new SmashBanner{Dock=DockStyle.Fill,Margin=System.Windows.Forms.Padding.Empty};shell.Controls.Add(smashBanner,0,0);shell.SetColumnSpan(smashBanner,2);
            rail=new Panel{Dock=DockStyle.Fill,Margin=System.Windows.Forms.Padding.Empty,BackColor=SmashTheme.Ink,AutoScroll=true};shell.Controls.Add(rail,0,1);
            railMenu=new Label{Text="SELECT MODE",ForeColor=Color.White,Font=new Font("Segoe UI",10,FontStyle.Bold),Location=new Point(15,11),Size=new Size(160,24)};rail.Controls.Add(railMenu);
            tiles=new ModeTile[modeNames.Length];string[] shortDetails={"USB MIDI / PEDAL","MIDI LIBRARY","TONES / EFFECTS","TRANSCRIBE","VISUAL TIMELINE","DISCORD / AUDIO"};
            for(int i=0;i<tiles.Length;i++){
                int index=i;ModeTile t=new ModeTile((i+1).ToString("00"),modeNames[i],shortDetails[i],modeColors[i]);t.SetBounds(7,40+i*72,174,68);t.Click+=delegate{tabs.SelectedIndex=index;};tiles[i]=t;rail.Controls.Add(t);
            }
            rail.AutoScrollMinSize=new Size(0,480);
            tabs.Dock=DockStyle.Fill;tabs.Margin=System.Windows.Forms.Padding.Empty;shell.Controls.Add(tabs,1,1);
            shellStatus=new Label{Dock=DockStyle.Fill,Margin=System.Windows.Forms.Padding.Empty,Padding=new Padding(12,0,12,0),BackColor=SmashTheme.Ink,ForeColor=Color.White,Font=new Font("Segoe UI",9,FontStyle.Bold),TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};BuildAppearanceFooter();
            Controls.Add(shell);
            for(int i=0;i<tabs.TabPages.Count;i++){TabPage p=tabs.TabPages[i];p.BackColor=SmashTheme.Paper;p.ForeColor=SmashTheme.Ink;StyleMode(p,modeColors[i]);}
            // Maintain the actual sustain color/state; emphasize key actions without changing handlers.
            MarkPrimary(sustain);((SmashButton)sustain).KeepStateColor=true;MarkPrimary(connect);MarkPrimary(playSong);MarkPrimary(importSong);MarkPrimary(saveSong);MarkPrimary(applyTone);MarkPrimary(aiStart);MarkPrimary(liveStart);MarkPrimary(rollPlay);
            MarkDanger(panic);MarkDanger(stopSong);MarkDanger(removeSong);MarkDanger(rollStop);
            tabs.SelectedIndexChanged+=delegate{UpdateSmashMode();};status.TextChanged+=delegate{UpdateSmashStatus();};
            LoadAppearance();ApplyAppearance();UpdateSmashMode();UpdateSmashStatus();ResumeLayout(true);
        }
        static void MarkPrimary(Button b){SmashButton s=b as SmashButton;if(s!=null){s.Primary=true;s.Invalidate();}}
        static void MarkDanger(Button b){SmashButton s=b as SmashButton;if(s!=null){s.Danger=true;s.Invalidate();}}
        void UpdateSmashMode(){int i=tabs.SelectedIndex;if(i<0||i>=tiles.Length)return;for(int j=0;j<tiles.Length;j++){tiles[j].Selected=i==j;tiles[j].Invalidate();}smashBanner.Accent=EffectiveAccent(i);smashBanner.Mode=modeNames[i];smashBanner.Detail=modeDetails[i];smashBanner.Invalidate();if(fullButton!=null){fullButton.Accent=appearanceButton.Accent=EffectiveAccent(i);fullButton.Invalidate();appearanceButton.Invalidate();}if(modePicker!=null&&modePicker.SelectedIndex!=i)modePicker.SelectedIndex=i;}
        void UpdateSmashStatus(){if(shellStatus!=null)shellStatus.Text="USB MIDI   /   "+status.Text;}
        void StyleMode(Control parent,Color accent){
            foreach(Control c in parent.Controls){
                SmashButton button=c as SmashButton;
                if(button!=null){button.Accent=accent;if(button.Font.Size<15&&(!button.Font.Bold||button.Font.Size!=9))button.Font=new Font("Segoe UI",9,FontStyle.Bold);button.Invalidate();}
                else if(c is Label){Label l=(Label)c; l.ForeColor=SmashTheme.TextColor;if(l.Font.Size>=20){if(!l.Font.Italic||!l.Font.Bold)l.Font=new Font("Segoe UI",l.Font.Size,FontStyle.Bold|FontStyle.Italic);l.Text=l.Text.ToUpperInvariant();}else if(l.Font.Bold)l.ForeColor=SmashTheme.DarkWorkspace?SmashTheme.Light(accent,55):SmashTheme.Dark(accent,53);}
                else if(c is ComboBox){ComboBox b=(ComboBox)c;b.FlatStyle=FlatStyle.Flat;b.BackColor=SmashTheme.Surface;b.ForeColor=SmashTheme.TextColor;}
                else if(c is TextBoxBase){TextBoxBase b=(TextBoxBase)c;b.BorderStyle=BorderStyle.FixedSingle;b.BackColor=SmashTheme.Surface;b.ForeColor=SmashTheme.TextColor;}
                else if(c is ListBox){ListBox b=(ListBox)c;b.BorderStyle=BorderStyle.FixedSingle;b.BackColor=SmashTheme.Surface;b.ForeColor=SmashTheme.TextColor;}
                else if(c is TrackBar){c.BackColor=SmashTheme.Paper;}
                else if(c is CheckBox){c.ForeColor=SmashTheme.TextColor;c.BackColor=SmashTheme.Paper;}
                else if(c is NumericUpDown){NumericUpDown n=(NumericUpDown)c;n.BorderStyle=BorderStyle.FixedSingle;n.BackColor=SmashTheme.Surface;n.ForeColor=SmashTheme.TextColor;}
                else if(c is Panel){c.BackColor=SmashTheme.Paper;c.ForeColor=SmashTheme.TextColor;}
                if(c.HasChildren&&!(c is NumericUpDown)&&!(c is ComboBox))StyleMode(c,accent);
            }
        }
    }
}
