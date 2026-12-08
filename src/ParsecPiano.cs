using System;
using System.Drawing;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ParsecPiano {
    static class Midi {
        [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)] public struct InCaps {
            public ushort mid,pid; public uint version;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst=32)] public string name;
            public uint support;
        }
        [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)] public struct OutCaps {
            public ushort mid,pid; public uint version;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst=32)] public string name;
            public ushort technology,voices,notes,channelMask; public uint support;
        }
        [DllImport("winmm.dll")] public static extern uint midiInGetNumDevs();
        [DllImport("winmm.dll")] public static extern uint midiOutGetNumDevs();
        [DllImport("winmm.dll", CharSet=CharSet.Unicode, ExactSpelling=true)] public static extern uint midiInGetDevCapsW(UIntPtr id,out InCaps caps,uint size);
        [DllImport("winmm.dll", CharSet=CharSet.Unicode, ExactSpelling=true)] public static extern uint midiOutGetDevCapsW(UIntPtr id,out OutCaps caps,uint size);
        [DllImport("winmm.dll")] public static extern uint midiInOpen(out IntPtr h,uint id,IntPtr callback,IntPtr instance,uint flags);
        [DllImport("winmm.dll")] public static extern uint midiInStart(IntPtr h);
        [DllImport("winmm.dll")] public static extern uint midiInStop(IntPtr h);
        [DllImport("winmm.dll")] public static extern uint midiInReset(IntPtr h);
        [DllImport("winmm.dll")] public static extern uint midiInClose(IntPtr h);
        [DllImport("winmm.dll")] public static extern uint midiOutOpen(out IntPtr h,uint id,IntPtr callback,IntPtr instance,uint flags);
        [DllImport("winmm.dll")] public static extern uint midiOutShortMsg(IntPtr h,uint msg);
        [DllImport("winmm.dll")] public static extern uint midiOutReset(IntPtr h);
        [DllImport("winmm.dll")] public static extern uint midiOutClose(IntPtr h);
        public static uint Pack(int status,int a,int b) { return (uint)(status | (a<<8) | (b<<16)); }
    }
    public class Device {
        public uint Id; public string Name;
        public Device(uint id,string name) { Id=id; Name=name; }
        public override string ToString() { return Name; }
    }
    public sealed partial class MainForm : Form {
        private ComboBox input,output,channel,spaceMode;
        private Button connect,refresh,sustain,panic,test;
        private CheckBox loop;
        private Label status,activity,warning,amountLabel,tailLabel;
        private TrackBar amount,tail;
        private readonly long[,] due=new long[16,128];
        private readonly uint[,] pending=new uint[16,128];
        private Timer tailTimer;
        private readonly Stopwatch clock=Stopwatch.StartNew();
        private IntPtr hin=IntPtr.Zero,hout=IntPtr.Zero;
        private bool enabled,spaceDown,closing;
        private long received,forwarded;
        private int lastChannel=-1,testChannel=-1;
        private Timer testTimer;
        private Color ink=Color.FromArgb(27,38,53), muted=Color.FromArgb(82,96,115), blue=Color.FromArgb(33,93,163), green=Color.FromArgb(22,125,82);
        public MainForm() {
            try { Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }
            Text="Exploud's Piano 1.0.0 | USB MIDI"; ClientSize=new Size(680,750); MinimumSize=new Size(680,560); AutoScroll=true; AutoScrollMinSize=new Size(0,750);
            StartPosition=FormStartPosition.CenterScreen; BackColor=Color.FromArgb(247,247,247);
            Font=new Font("Segoe UI",10); ForeColor=ink; KeyPreview=true; AutoScaleMode=AutoScaleMode.Dpi;
            Label heading=LabelAt("Exploud's Piano",22,17,600,38); heading.Font=new Font("Segoe UI",23,FontStyle.Bold);
            Label sub=LabelAt("Virtual sustain pedal  |  MIDI song studio",24,59,610,24); sub.ForeColor=muted;
            LabelAt("MIDI output (piano)",24,101,300,23); LabelAt("MIDI input (keys)",24,157,300,23);
            output=ComboAt(24,124,450); input=ComboAt(24,180,450);
            refresh=ButtonAt("Refresh",488,123,145,32); connect=ButtonAt("Connect",488,179,145,32);
            LabelAt("Sustain channel",24,227,290,22); LabelAt("Spacebar behavior",335,227,290,22);
            channel=ComboAt(24,250,290); channel.Items.Add("All 16 channels"); for(int i=1;i<=16;i++) channel.Items.Add("Channel "+i); channel.SelectedIndex=0;
            spaceMode=ComboAt(335,250,298); spaceMode.Items.AddRange(new object[]{"Toggle on / off","Hold like a pedal"}); spaceMode.SelectedIndex=0;
            sustain=ButtonAt("SUSTAIN OFF",24,296,609,74); sustain.Font=new Font("Segoe UI",20,FontStyle.Bold); sustain.FlatStyle=FlatStyle.Flat; sustain.FlatAppearance.BorderSize=0;
            amountLabel=LabelAt("Sustain strength: 127 / 127 (maximum)",24,383,609,24);
            amount=new TrackBar(); amount.SetBounds(24,407,609,42); amount.Minimum=0; amount.Maximum=127; amount.TickFrequency=16; amount.Value=127; Controls.Add(amount);
            LabelAt("0 = off",24,450,200,21); Label max=LabelAt("127 = full pedal",433,450,200,21); max.TextAlign=ContentAlignment.TopRight;
            loop=new CheckBox(); loop.Text="Loopback: route key presses back to piano"; loop.SetBounds(24,476,610,28); Controls.Add(loop);
            tailLabel=LabelAt("Extra note hold: 0.0 s (loopback only)",24,510,609,24);
            tail=new TrackBar(); tail.SetBounds(24,535,609,42); tail.Minimum=0; tail.Maximum=100; tail.TickFrequency=10; tail.Value=0; Controls.Add(tail);
            warning=LabelAt("For extra hold, enable loopback and turn Local Control OFF on the piano. Extra hold delays key release; sound still fades naturally.",24,583,609,52); warning.ForeColor=muted;
            test=ButtonAt("Test note",24,640,170,35); panic=ButtonAt("Release / panic",207,640,190,35);
            activity=LabelAt("Received: 0 | Forwarded: 0",24,686,609,22); activity.ForeColor=muted;
            status=LabelAt("Not connected",24,717,609,24); status.AutoEllipsis=true;
            tailTimer=new Timer(); tailTimer.Interval=20; tailTimer.Tick+=delegate { ProcessDelayed(); };
            testTimer=new Timer(); testTimer.Interval=300; testTimer.Tick+=delegate { StopTest(); };
            refresh.Click+=delegate { Disconnect(); RefreshDevices(); };
            connect.Click+=delegate { if(hout!=IntPtr.Zero) Disconnect(); else Connect(); };
            sustain.Click+=delegate { SetSustain(!enabled); };
            amount.ValueChanged+=delegate { if(enabled) SetSustain(true); UpdateUI(); };
            tail.ValueChanged+=delegate { if(tail.Value==0) FlushDelayed(); UpdateUI(); };
            panic.Click+=delegate { ReleaseAll(); };
            test.Click+=delegate { TestNote(); };
            loop.CheckedChanged+=delegate { if(hout!=IntPtr.Zero) { ReleaseAll(); status.Text=loop.Checked ? "Loopback on. Check piano Local Control is OFF." : "Direct mode. Restore Local Control ON on the piano."; } };
            channel.SelectedIndexChanged+=delegate { if(hout!=IntPtr.Zero) ReleaseAll(); };
            spaceMode.SelectedIndexChanged+=delegate { if(hout!=IntPtr.Zero) SetSustain(false); spaceDown=false; };
            KeyDown+=OnKeyDown; KeyUp+=OnKeyUp; KeyPress+=delegate(object sender,KeyPressEventArgs e) { if(e.KeyChar==' ' && tabs.SelectedTab==pedalPage && hout!=IntPtr.Zero && !(ActiveControl is ComboBox && ((ComboBox)ActiveControl).DroppedDown)) e.Handled=true; };
            Deactivate+=delegate { if(spaceDown && spaceMode.SelectedIndex==1) SetSustain(false); spaceDown=false; };
            Shown+=delegate { RefreshDevices(); Device d=output.SelectedItem as Device; if(d!=null && IsCasio(d.Name)) Connect(); };
            FormClosing+=delegate { closing=true; CloseTranscription(); CloseLive(); Disconnect(); };
            BuildSongs();
            BuildSounds();
            BuildTranscription();
            BuildPianoRoll();
            BuildLivePerformance();
            BuildSmashShell();
            UpdateUI();
        }
        private Label LabelAt(string text,int x,int y,int w,int h) { Label l=new Label(); l.Text=text; l.SetBounds(x,y,w,h); Controls.Add(l); return l; }
        private ComboBox ComboAt(int x,int y,int w) { ComboBox c=new ComboBox(); c.DropDownStyle=ComboBoxStyle.DropDownList; c.SetBounds(x,y,w,30); Controls.Add(c); return c; }
        private Button ButtonAt(string text,int x,int y,int w,int h) { Button b=new SmashButton(); b.Text=text; b.SetBounds(x,y,w,h); Controls.Add(b); return b; }
        private static bool IsCasio(string s) { return s.IndexOf("CASIO",StringComparison.OrdinalIgnoreCase)>=0; }
        private void RefreshDevices() {
            input.Items.Clear(); output.Items.Clear(); input.Items.Add("(No input / direct only)");
            int preferredIn=0,preferredOut=-1;
            for(uint i=0;i<Midi.midiOutGetNumDevs();i++) { Midi.OutCaps c; if(Midi.midiOutGetDevCapsW(new UIntPtr(i),out c,(uint)Marshal.SizeOf(typeof(Midi.OutCaps)))==0) { if(preferredOut<0 && IsCasio(c.name)) preferredOut=output.Items.Count; output.Items.Add(new Device(i,c.name)); } }
            for(uint i=0;i<Midi.midiInGetNumDevs();i++) { Midi.InCaps c; if(Midi.midiInGetDevCapsW(new UIntPtr(i),out c,(uint)Marshal.SizeOf(typeof(Midi.InCaps)))==0) { if(preferredIn==0 && IsCasio(c.name)) preferredIn=input.Items.Count; input.Items.Add(new Device(i,c.name)); } }
            input.SelectedIndex=preferredIn; if(preferredOut>=0) output.SelectedIndex=preferredOut; else if(output.Items.Count>0) output.SelectedIndex=0;
            status.Text=preferredOut>=0 ? "Casio detected. Connect to begin." : "No Casio output detected. Check USB and refresh."; UpdateUI();
        }
        private void Connect() {
            Device d=output.SelectedItem as Device; if(d==null) { status.Text="Select a MIDI output first."; return; }
            uint r=Midi.midiOutOpen(out hout,d.Id,IntPtr.Zero,IntPtr.Zero,0);
            if(r!=0) { hout=IntPtr.Zero; status.Text="Could not open output (MIDI error "+r+"). Close other MIDI apps."; UpdateUI(); return; }
            Device di=input.SelectedItem as Device; string extra=" | Direct only";
            if(di!=null) {
                r=Midi.midiInOpen(out hin,di.Id,Handle,IntPtr.Zero,0x10000);
                if(r==0) { r=Midi.midiInStart(hin); if(r!=0) { Midi.midiInClose(hin); hin=IntPtr.Zero; } }
                else hin=IntPtr.Zero;
                extra=hin!=IntPtr.Zero ? " | Input ready" : " | Input unavailable (error "+r+")";
            }
            received=forwarded=0; lastChannel=-1; enabled=false; spaceDown=false; UpdateActivity(); UpdateUI(); status.Text="Connected: "+d.Name+extra; ApplyLiveTone(false);
        }
        private bool Send(uint msg) {
            if(hout==IntPtr.Zero) return false;
            uint r=Midi.midiOutShortMsg(hout,msg);
            if(r!=0 && !closing) status.Text="MIDI send failed (error "+r+"). Reconnect device.";
            return r==0;
        }
        private bool CC(int ch,int cc,int value) { return Send(Midi.Pack(0xB0|ch,cc,value)); }
        private void SetSustain(bool on) {
            if(hout==IntPtr.Zero || playing) return;
            bool ok=true; int selection=channel.SelectedIndex;
            int value=on?amount.Value:0;
            if(selection==0) { for(int i=0;i<16;i++) ok=CC(i,64,value)&&ok; }
            else ok=CC(selection-1,64,value);
            enabled=on && ok; UpdateUI();
            if(ok) status.Text=on && value>0 ? "Sustain enabled (CC64 = "+value+")." : "Sustain OFF (CC64 = 0).";
        }
        private void StopTest() { testTimer.Stop(); if(testChannel>=0) { Send(Midi.Pack(0x80|testChannel,60,0)); testChannel=-1; } }
        private void TestNote() { if(hout==IntPtr.Zero || playing) return; StopTest(); testChannel=channel.SelectedIndex>0 ? channel.SelectedIndex-1 : (lastChannel>=0?lastChannel:0); if(Send(Midi.Pack(0x90|testChannel,60,78))) testTimer.Start(); else testChannel=-1; }
        private void ProcessDelayed() {
            long now=clock.ElapsedMilliseconds; bool any=false;
            for(int c=0;c<16;c++) for(int n=0;n<128;n++) if(due[c,n]!=0) {
                if(due[c,n]<=now) { if(Send(pending[c,n])) forwarded++; due[c,n]=0; }
                else any=true;
            }
            if(!any) tailTimer.Stop();
            UpdateActivity();
        }
        private void FlushDelayed() {
            tailTimer.Stop();
            for(int c=0;c<16;c++) for(int n=0;n<128;n++) if(due[c,n]!=0) {
                if(Send(pending[c,n])) forwarded++; due[c,n]=0;
            }
            UpdateActivity();
        }
        private void ReleaseAll() {
            LivePanic();
            bool wasPlaying=playing; CancelSong();
            FlushDelayed(); StopTest(); if(hout!=IntPtr.Zero) { bool ok=true; for(int i=0;i<16;i++) { ok=CC(i,64,0)&&ok; ok=CC(i,123,0)&&ok; ok=CC(i,120,0)&&ok; } if(ok) status.Text="Sustain released; notes silenced."; }
            enabled=false; if(wasPlaying)ApplyLiveTone(false); UpdateUI();
        }
        private void Disconnect() {
            StopLive(); LivePanic();
            if(playing)ReleaseAll();
            if(hin!=IntPtr.Zero) { IntPtr old=hin; hin=IntPtr.Zero; Midi.midiInStop(old); Midi.midiInReset(old); Midi.midiInClose(old); }
            if(hout!=IntPtr.Zero) { ReleaseAll(); Midi.midiOutReset(hout); Midi.midiOutClose(hout); hout=IntPtr.Zero; }
            loop.Checked=false; enabled=false; spaceDown=false; UpdateUI(); status.Text="Disconnected. Restore piano Local Control ON if you changed it.";
        }
        private void UpdateUI() {
            bool connected=hout!=IntPtr.Zero; connect.Text=connected?"Disconnect":"Connect"; output.Enabled=input.Enabled=!connected;
            panic.Enabled=connected; sustain.Enabled=test.Enabled=channel.Enabled=spaceMode.Enabled=connected && !playing;
            loop.Enabled=connected && hin!=IntPtr.Zero && !playing;
            amount.Enabled=connected && !playing; tail.Enabled=connected && hin!=IntPtr.Zero && loop.Checked && !playing;
            amountLabel.Text="Sustain strength: "+amount.Value+" / 127"+(amount.Value==127?" (maximum)":amount.Value==0?" (off)":"");
            tailLabel.Text="Extra note hold: "+(tail.Value/10.0).ToString("0.0")+" s (loopback only)";
            sustain.Text=enabled?(amount.Value==0?"PEDAL ACTIVE  0/127":"SUSTAIN ON  "+amount.Value+"/127"):"SUSTAIN OFF"; sustain.BackColor=enabled?green:blue; sustain.ForeColor=Color.White; UpdateSongUI(); UpdateSoundsUI();
        }
        private void UpdateActivity() { activity.Text="Received notes: "+received+" | Forwarded: "+forwarded+(lastChannel>=0?" | Last channel: "+(lastChannel+1):""); }
        private void OnKeyDown(object sender,KeyEventArgs e) { if(e.KeyCode==Keys.Space && tabs.SelectedTab==pedalPage && hout!=IntPtr.Zero && !playing && !(ActiveControl is ComboBox && ((ComboBox)ActiveControl).DroppedDown)) { e.Handled=true; if(!spaceDown) { spaceDown=true; SetSustain(spaceMode.SelectedIndex==1 || !enabled); } } }
        private void OnKeyUp(object sender,KeyEventArgs e) { if(e.KeyCode==Keys.Space && spaceDown) { e.Handled=true; spaceDown=false; if(spaceMode.SelectedIndex==1) SetSustain(false); } }
        protected override void WndProc(ref Message m) {
            if(m.Msg==0x3C3 && hin!=IntPtr.Zero && m.WParam==hin && !closing) {
                uint data=unchecked((uint)m.LParam.ToInt64()); int s=(int)(data&255), type=s&240, a=(int)((data>>8)&127);
                LiveInput(data & 0xFFFFFF);
                if(type==0x90 || type==0x80) { received++; lastChannel=s&15; }
                if(loop.Checked && !playing && hout!=IntPtr.Zero && s>=0x80 && s<0xF0 && !(type==0xB0 && (a==64 || a==122)) && !(liveTone.Checked && (type==0xC0 || (type==0xB0 && (a==0 || a==32 || (fxOverride.Checked && (a==91 || a==93))))))) {
                    int c=s&15, velocity=(int)((data>>16)&127);
                    bool noteOn=type==0x90 && velocity>0;
                    bool noteOff=type==0x80 || (type==0x90 && velocity==0);
                    if(noteOn && due[c,a]!=0) {
                        // Release the previous voice before retriggering the same key.
                        if(Send(pending[c,a])) forwarded++; due[c,a]=0;
                    }
                    if(type==0xB0 && (a==120 || a==121 || a>=123)) FlushDelayed();
                    if(noteOff && tail.Value>0) {
                        pending[c,a]=data&0xFFFFFF; due[c,a]=clock.ElapsedMilliseconds+tail.Value*100L;
                        tailTimer.Start();
                    } else if(Send(data&0xFFFFFF) && (noteOn || noteOff)) forwarded++;
                }
                if(type==0x90 || type==0x80) UpdateActivity();
            }
            base.WndProc(ref m);
        }
        public static void Run() { Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false); Application.Run(new MainForm()); }
    }
}
