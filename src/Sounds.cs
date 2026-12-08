using System;
using System.Drawing;
using System.Windows.Forms;

namespace ParsecPiano {
    public sealed class Tone {
        public readonly string Name;
        public readonly int Program, Bank;
        public Tone(string name,int program,int bank) { Name=name; Program=program; Bank=bank; }
        public override string ToString() { return Name; }
    }
    public static class ToneCatalog {
        public static Tone[] ForProfile(int profile) {
            // PX-130 swaps the modern and variation banks relative to PX-730.
            string first=profile==0?"Grand piano (bank 0)":"Grand piano - Modern";
            string third=profile==0?"Grand piano (bank 2)":"Grand piano - Variation";
            return new Tone[] {
                new Tone(first,0,profile==1?2:0), new Tone("Grand piano - Classic",0,1), new Tone(third,0,profile==1?0:2),
                new Tone("Electric piano",4,0),new Tone("FM electric piano",5,0),new Tone("60s electric piano",4,1),
                new Tone("Harpsichord",6,0),new Tone("Vibraphone",11,0),new Tone("Pipe organ",19,0),new Tone("Jazz organ",17,0),
                new Tone("Electric organ 1",16,0),new Tone("Electric organ 2",16,1),new Tone("Strings 1",49,0),new Tone("Strings 2",48,0),
                new Tone("Bass 1",32,0),new Tone("Bass 2",32,1)
            };
        }
        public static uint[] Messages(int channel,int bank,int program) {
            return new uint[]{Midi.Pack(0xB0|channel,0,bank),Midi.Pack(0xB0|channel,32,0),Midi.Pack(0xC0|channel,program,0)};
        }
        public static void SelfTest() {
            Tone[] a=ForProfile(1),b=ForProfile(2);
            if(a.Length!=16 || b.Length!=16 || a[0].Bank!=2 || b[0].Bank!=0 || a[2].Bank!=0 || b[2].Bank!=2 || a[5].Program!=4 || a[5].Bank!=1) throw new Exception("Tone catalog test failed");
            uint[] m=Messages(2,1,4);
            if(m[0]!=0x0100B2 || m[1]!=0x0020B2 || m[2]!=0x04C2) throw new Exception("Tone MIDI message test failed");
        }
    }
    public sealed partial class MainForm {
        TabPage soundsPage;
        ComboBox modelProfile,toneSelect;
        CheckBox liveTone,customTone,fxOverride;
        NumericUpDown bankNumber,programNumber,reverbSend,chorusSend;
        Button applyTone,previewTone;
        Label toneInfo,toneStatus;
        bool fillingTones;
        int ToneBank { get { return customTone.Checked?(int)bankNumber.Value:((Tone)toneSelect.SelectedItem).Bank; } }
        int ToneProgram { get { return customTone.Checked?(int)programNumber.Value:((Tone)toneSelect.SelectedItem).Program; } }
        string ToneName { get { return customTone.Checked?"Custom MIDI tone":toneSelect.SelectedItem.ToString(); } }
        void BuildSounds() {
            soundsPage=new TabPage("Sound styles"); soundsPage.BackColor=BackColor; soundsPage.AutoScroll=true; soundsPage.AutoScrollMinSize=new Size(630,645); tabs.TabPages.Add(soundsPage);
            Label h=TL("Sound studio",22,14,590,40); h.Font=new Font("Segoe UI",22,FontStyle.Bold);
            TL("Select a built-in instrument tone for live playing or MIDI songs.",24,59,600,48).ForeColor=muted;
            TL("Piano model / tone map",24,111,580,24); modelProfile=TC(24,137,580);
            modelProfile.Items.AddRange(new object[]{"Casio / unknown model (bank numbers)","Casio Privia PX-130","Casio Privia PX-730"});
            TL("Sound style",24,178,580,24); toneSelect=TC(24,204,580);
            toneInfo=TL("",24,240,580,25); toneInfo.ForeColor=muted;
            customTone=TK("Use custom MIDI bank and program",24,274,580);
            TL("Bank MSB (0-127)",24,311,250,22); TL("Program (0-127)",310,311,250,22);
            bankNumber=TN(24,335,250,0); programNumber=TN(310,335,250,0);
            fxOverride=TK("Override reverb and chorus sends",24,381,580);
            TL("Reverb (0-127)",24,417,250,22); TL("Chorus (0-127)",310,417,250,22);
            reverbSend=TN(24,441,250,25); chorusSend=TN(310,441,250,0);
            liveTone=TK("Use selected sound for live loopback and test notes",24,485,580);
            applyTone=TB("Apply to live MIDI",24,523,270); previewTone=TB("Preview sound",310,523,250);
            TL("For physical keys: enable Loopback and turn Local Control OFF on your piano. For songs: choose the tone on Songs, or Use current Sound Studio tone. Effects and tones depend on your device.",24,566,595,74).ForeColor=muted;
            toneStatus=TL("",24,645,595,48); soundsPage.AutoScrollMinSize=new Size(630,700);
            modelProfile.SelectedIndexChanged+=delegate { FillTones(); }; toneSelect.SelectedIndexChanged+=delegate { ToneChanged(); };
            customTone.CheckedChanged+=delegate { ToneChanged(); }; bankNumber.ValueChanged+=delegate { ToneChanged(); }; programNumber.ValueChanged+=delegate { ToneChanged(); };
            fxOverride.CheckedChanged+=delegate { ToneChanged(); }; reverbSend.ValueChanged+=delegate { ToneChanged(); }; chorusSend.ValueChanged+=delegate { ToneChanged(); };
            liveTone.CheckedChanged+=delegate { if(liveTone.Checked) ApplyLiveTone(true); else toneStatus.Text="Live override off. Select the desired tone on your piano; external MIDI tone remains until changed."; UpdateSoundsUI(); };
            applyTone.Click+=delegate { if(!liveTone.Checked)liveTone.Checked=true;else ApplyLiveTone(true); };
            previewTone.Click+=delegate { PreviewSelectedTone(); };
            modelProfile.SelectedIndex=0; UpdateSoundsUI();
        }
        Label TL(string t,int x,int y,int w,int h) { Label l=new Label(); l.Text=t;l.SetBounds(x,y,w,h);soundsPage.Controls.Add(l);return l; }
        ComboBox TC(int x,int y,int w) { ComboBox c=new ComboBox();c.DropDownStyle=ComboBoxStyle.DropDownList;c.SetBounds(x,y,w,30);soundsPage.Controls.Add(c);return c; }
        CheckBox TK(string t,int x,int y,int w) { CheckBox c=new CheckBox();c.Text=t;c.SetBounds(x,y,w,30);soundsPage.Controls.Add(c);return c; }
        NumericUpDown TN(int x,int y,int w,int val) { NumericUpDown n=new NumericUpDown();n.SetBounds(x,y,w,28);n.Maximum=127;n.Value=val;soundsPage.Controls.Add(n);return n; }
        Button TB(string t,int x,int y,int w) { Button b=new SmashButton();b.Text=t;b.SetBounds(x,y,w,35);soundsPage.Controls.Add(b);return b; }
        void FillTones() {
            int i=Math.Max(0,toneSelect.SelectedIndex); fillingTones=true; toneSelect.Items.Clear(); toneSelect.Items.AddRange(ToneCatalog.ForProfile(modelProfile.SelectedIndex)); toneSelect.SelectedIndex=i; fillingTones=false; ToneChanged(); FillHardwareSongTones();
        }
        void ToneChanged() {
            if(fillingTones || toneSelect.SelectedItem==null)return;
            toneInfo.Text="MIDI bank "+ToneBank+" | Program "+ToneProgram+" (zero-based)";
            UpdateSoundsUI(); if(liveTone.Checked && hout!=IntPtr.Zero && !playing)ApplyLiveTone(true);
        }
        bool SendSelectedTone(int c) {
            bool ok=true; foreach(uint m in ToneCatalog.Messages(c,ToneBank,ToneProgram))ok=Send(m)&&ok;
            if(fxOverride.Checked){ok=CC(c,91,(int)reverbSend.Value)&&ok;ok=CC(c,93,(int)chorusSend.Value)&&ok;}return ok;
        }
        bool ApplyLiveTone(bool silence) {
            if(liveTone==null || !liveTone.Checked || hout==IntPtr.Zero || playing)return false;
            bool restore=enabled;
            if(silence)ReleaseAll();
            bool ok=true;for(int c=0;c<16;c++)ok=SendSelectedTone(c)&&ok;
            if(silence && restore)SetSustain(true);
            toneStatus.Text=ok?"Applied: "+ToneName+". Use loopback to hear it on the physical keys.":"Tone command failed. Reconnect the piano."; return ok;
        }
        void PreviewSelectedTone() {
            if(hout==IntPtr.Zero || playing)return;
            StopTest();int c=channel.SelectedIndex>0?channel.SelectedIndex-1:(lastChannel>=0?lastChannel:0);
            if(SendSelectedTone(c)){TestNote();toneStatus.Text="Preview sent: "+ToneName;}else toneStatus.Text="Preview failed. Reconnect the piano.";
        }
        void UpdateSoundsUI() {
            if(soundsPage==null || previewTone==null)return;
            bool ready=hout!=IntPtr.Zero && !playing;
            modelProfile.Enabled=!playing; toneSelect.Enabled=!playing&&!customTone.Checked;customTone.Enabled=!playing;
            bankNumber.Enabled=programNumber.Enabled=!playing&&customTone.Checked;
            fxOverride.Enabled=!playing;reverbSend.Enabled=chorusSend.Enabled=!playing&&fxOverride.Checked;
            liveTone.Enabled=!playing;applyTone.Enabled=previewTone.Enabled=ready;
        }
    }
}
