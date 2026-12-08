using System;
using System.Drawing;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

namespace ParsecPiano {
    public sealed partial class MainForm {
        TabControl tabs; TabPage pedalPage,songPage;
        ListBox library; TextBox composition,titleBox; NumericUpDown bpm,speed,transpose;
        Button playSong,stopSong,importSong,saveSong,exportSong,removeSong; CheckBox repeat,pianoOnly;
        Label songInfo,playStatus; ProgressBar progress;
        Timer songTimer; Stopwatch songClock=new Stopwatch(); Song loaded; int songIndex;
        bool playing; double rate;
        ComboBox songOutput,softwareSongTone,hardwareSongTone; Label songToneLabel; bool laptopSong; Tone selectedSongTone; int selectedSongBank,selectedSongProgram;
        bool SongOutputReady {get{return (songOutput!=null&&songOutput.SelectedIndex==1)||hout!=IntPtr.Zero;}}
        bool SoftwareOverride {get{return laptopSong&&softwareSongTone.SelectedIndex>0;}}
        bool SongSend(uint msg){if(laptopSong){if(liveAudio==null||liveAudio.Error!=null)return false;liveAudio.SongCore.Message(msg);SongVisual(msg);return true;}bool ok=Send(msg);if(ok)SongVisual(msg);return ok;}
        bool SongCC(int ch,int cc,int value){return SongSend(Midi.Pack(0xB0|ch,cc,value));}
        void DisposeSongAudio(){if(laptopSong&&liveAudio!=null)liveAudio.SongCore.Panic();ClearSongVisual();}
        void StopSongOnly(){if(!playing)return;if(!laptopSong){ReleaseAll();return;}CancelSong();UpdateUI();}
        void BuildSongOutput(){
            foreach(Control c in songPage.Controls)if(c.Top>=281)c.Top+=100;
            songPage.AutoScrollMinSize=new Size(650,1290);
            SL("Playback destination",22,280,280,22);songToneLabel=SL("Piano instrument",330,280,300,22);
            songOutput=new ComboBox();songOutput.DropDownStyle=ComboBoxStyle.DropDownList;songOutput.SetBounds(22,305,285,30);songOutput.Items.AddRange(new object[]{"Connected MIDI piano","Laptop / Discord audio"});songOutput.SelectedIndex=0;songPage.Controls.Add(songOutput);
            softwareSongTone=new ComboBox();softwareSongTone.DropDownStyle=ComboBoxStyle.DropDownList;softwareSongTone.SetBounds(330,305,302,30);softwareSongTone.Items.Add("Follow MIDI instruments");softwareSongTone.Items.AddRange(SoftwareTones.Names);softwareSongTone.SelectedIndex=1;softwareSongTone.DropDownHeight=360;songPage.Controls.Add(softwareSongTone);
            hardwareSongTone=new ComboBox();hardwareSongTone.DropDownStyle=ComboBoxStyle.DropDownList;hardwareSongTone.SetBounds(330,305,302,30);hardwareSongTone.DropDownHeight=360;songPage.Controls.Add(hardwareSongTone);FillHardwareSongTones();
            hardwareSongTone.SelectedIndexChanged+=delegate{if(hardwareSongTone.SelectedIndex>=0)pianoOnly.Checked=hardwareSongTone.SelectedIndex!=0;};
            SB("Open Live Performance",22,340,275).Click+=delegate{if(livePage!=null)tabs.SelectedTab=livePage;};
            songOutput.SelectedIndexChanged+=delegate{UpdateSongUI();SyncRollChannels();};
        }
         int shift; bool pianoMode;
        string libraryPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ParsecPiano","Songs");
        void BuildSongs() {
            tabs=new SmashDeck(); tabs.Dock=DockStyle.Fill; pedalPage=new TabPage("Sustain / Devices"); songPage=new TabPage("Songs / Composer");
            pedalPage.AutoScroll=true; pedalPage.AutoScrollMinSize=new Size(650,750); pedalPage.BackColor=BackColor;
            songPage.AutoScroll=true; songPage.AutoScrollMinSize=new Size(650,1170); songPage.BackColor=BackColor;
            Control[] old=new Control[Controls.Count]; Controls.CopyTo(old,0); foreach(Control c in old) pedalPage.Controls.Add(c);
            AutoScroll=false; AutoScrollMinSize=Size.Empty; tabs.TabPages.Add(pedalPage); tabs.TabPages.Add(songPage); Controls.Add(tabs);
            ClientSize=new Size(690,790); MinimumSize=new Size(650,580);
            Label heading=SL("Song studio",20,12,600,35); heading.Font=new Font("Segoe UI",22,FontStyle.Bold);
            SL("Import MIDI files or write your own notes. Choose physical piano or laptop audio for playback.",22,51,620,45);
            SL("YOUR SONG LIBRARY",22,97,600,22).Font=new Font("Segoe UI",10,FontStyle.Bold);
            library=new ListBox(); library.SetBounds(22,123,610,110); songPage.Controls.Add(library);
            importSong=SB("Import MIDI",22,241,145); exportSong=SB("Export MIDI",177,241,145); removeSong=SB("Remove",332,241,145); SB("Refresh library",487,241,145).Click+=delegate { RefreshLibrary(null); };
            songInfo=SL("Select a song",22,281,610,25); songInfo.AutoEllipsis=true;
            playSong=SB("Play",22,314,140); stopSong=SB("Stop / silence",172,314,150); repeat=SC("Repeat",340,314,100); pianoOnly=SC("Selected sound",455,314,177); pianoOnly.Checked=true;pianoOnly.Visible=false;
            SL("Speed (%)",22,355,140,23); speed=SN(22,379,140,25,200,100); SL("Transpose (semitones)",182,355,220,23); transpose=SN(182,379,140,-24,24,0);
            SL("Choose a piano tone above. For custom bank/program, choose Sound Studio.",340,355,290,58).ForeColor=muted;
            progress=new ProgressBar(); progress.SetBounds(22,417,610,12); progress.Maximum=1000; songPage.Controls.Add(progress);
            playStatus=SL("Connect the piano on the Sustain tab.",22,435,610,43); playStatus.AutoEllipsis=true;
            SL("NOTE COMPOSER",22,920,610,23).Font=new Font("Segoe UI",10,FontStyle.Bold);
            SL("Song name",22,947,400,22); SL("Tempo (BPM)",480,947,150,22);
            titleBox=new TextBox(); titleBox.SetBounds(22,971,435,29); titleBox.Text="My composition"; songPage.Controls.Add(titleBox); bpm=SN(480,971,152,30,300,100);
            SL("Use C4:1 for one beat, C4+E4+G4:2 for a chord, R:0.5 for a rest.",22,1008,610,42).ForeColor=muted;
            composition=new TextBox(); composition.Multiline=true; composition.ScrollBars=ScrollBars.Vertical; composition.SetBounds(22,1049,610,74); composition.Font=new Font("Consolas",11); composition.Text="C4:1 E4:1 G4:1 C5:2 R:0.5\r\nF4+A4+C5:2 G4+B4+D5:2 C4+E4+G4:4"; songPage.Controls.Add(composition);
            saveSong=SB("Save to library",22,1131,190); SB("Clear notes",224,1131,140).Click+=delegate { composition.Clear(); };
            songTimer=new Timer(); songTimer.Interval=10; songTimer.Tick+=delegate { SongTick(); };
            library.SelectedIndexChanged+=delegate { SelectSong(); }; library.DoubleClick+=delegate { StartSong(); };
            importSong.Click+=delegate { ImportMidi(); }; exportSong.Click+=delegate { ExportMidi(); }; removeSong.Click+=delegate { RemoveMidi(); };
            saveSong.Click+=delegate { SaveComposition(); }; playSong.Click+=delegate { StartSong(); }; stopSong.Click+=delegate { if(playing)StopSongOnly();else ReleaseAll(); };
            BuildPlaybackOptions(); BuildSongOutput(); RefreshLibrary(null); UpdateSongUI();
        }
        Label SL(string text,int x,int y,int w,int h) { Label l=new Label();l.Text=text;l.SetBounds(x,y,w,h);songPage.Controls.Add(l);return l; }
        Button SB(string text,int x,int y,int w) { Button b=new SmashButton();b.Text=text;b.SetBounds(x,y,w,32);songPage.Controls.Add(b);return b; }
        CheckBox SC(string text,int x,int y,int w) { CheckBox c=new CheckBox();c.Text=text;c.SetBounds(x,y,w,32);songPage.Controls.Add(c);return c; }
        NumericUpDown SN(int x,int y,int w,int min,int max,int val) { NumericUpDown n=new NumericUpDown();n.SetBounds(x,y,w,28);n.Minimum=min;n.Maximum=max;n.Value=val;songPage.Controls.Add(n);return n; }
        sealed class LibraryEntry { public string Path; public LibraryEntry(string p){Path=p;} public override string ToString(){return System.IO.Path.GetFileNameWithoutExtension(Path);} }
        void RefreshLibrary(string selected) {
            if(playing) return;
            try { Directory.CreateDirectory(libraryPath); library.Items.Clear(); string[] paths=Directory.GetFiles(libraryPath,"*.mid"); Array.Sort(paths,StringComparer.OrdinalIgnoreCase);
                foreach(string p in paths) { int i=library.Items.Add(new LibraryEntry(p)); if(String.Equals(p,selected,StringComparison.OrdinalIgnoreCase)) library.SelectedIndex=i; }
                if(library.SelectedIndex<0 && library.Items.Count>0) library.SelectedIndex=0;
                if(library.Items.Count==0) { loaded=null; songInfo.Text="No songs yet. Import MIDI or save a composition."; }
            } catch(Exception e) { playStatus.Text=e.Message; }
            UpdateSongUI();
        }
        string UniquePath(string name) {
            foreach(char c in Path.GetInvalidFileNameChars()) name=name.Replace(c,'_'); name=name.Trim(' ','.'); if(name.Length==0) name="Untitled"; if(name.Length>80) name=name.Substring(0,80);
            string p=Path.Combine(libraryPath,name+".mid"); int i=2; while(File.Exists(p)) p=Path.Combine(libraryPath,name+" ("+(i++)+").mid"); return p;
        }
        void ImportMidi() {
            using(OpenFileDialog d=new OpenFileDialog()) { d.Filter="MIDI songs (*.mid;*.midi)|*.mid;*.midi"; d.Multiselect=true; if(d.ShowDialog()!=DialogResult.OK)return;
                string last=null; foreach(string p in d.FileNames) try { Song.Load(p); Directory.CreateDirectory(libraryPath); string dest=UniquePath(Path.GetFileNameWithoutExtension(p)); File.Copy(p,dest); last=dest; } catch(Exception e) { MessageBox.Show(this,Path.GetFileName(p)+": "+e.Message,"Import failed"); }
                RefreshLibrary(last);
            }
        }
        void SaveComposition() {
            string tmp=null;
            try { Directory.CreateDirectory(libraryPath); string dest=UniquePath(titleBox.Text); tmp=Path.Combine(libraryPath,Guid.NewGuid().ToString()+".tmp"); Song.Compose(tmp,composition.Text,(int)bpm.Value); Song.Load(tmp); File.Move(tmp,dest); RefreshLibrary(dest); playStatus.Text="Composition saved. Select Play to hear it on the piano."; }
            catch(Exception e) { MessageBox.Show(this,e.Message,"Could not save composition"); }
            finally { if(tmp!=null && File.Exists(tmp)) try {File.Delete(tmp);}catch{} }
        }
        void ExportMidi() { LibraryEntry e=library.SelectedItem as LibraryEntry;if(e==null)return; using(SaveFileDialog d=new SaveFileDialog()) {d.Filter="MIDI file (*.mid)|*.mid";d.FileName=Path.GetFileName(e.Path); if(d.ShowDialog()==DialogResult.OK) try {if(!String.Equals(Path.GetFullPath(d.FileName),Path.GetFullPath(e.Path),StringComparison.OrdinalIgnoreCase)) File.Copy(e.Path,d.FileName,true);}catch(Exception ex){MessageBox.Show(this,ex.Message,"Export failed");}} }
        void RemoveMidi() { LibraryEntry e=library.SelectedItem as LibraryEntry; if(e==null)return; if(MessageBox.Show(this,"Remove this song from the Exploud's Piano library? Imported originals are not deleted.","Remove song",MessageBoxButtons.YesNo)!=DialogResult.Yes)return; try{File.Delete(e.Path);RefreshLibrary(null);}catch(Exception ex){MessageBox.Show(this,ex.Message,"Remove failed");} }
        void SelectSong() { if(playing)return; LibraryEntry e=library.SelectedItem as LibraryEntry;loaded=null;progress.Value=0; ResetPlaybackOptions(); if(e!=null) try { loaded=Song.Load(e.Path); songInfo.Text=loaded.Name+" | "+TimeText(loaded.Duration)+" | "+loaded.NoteCount+" notes"; LoadChannelList(); } catch(Exception ex){songInfo.Text=ex.Message;} UpdateSongUI(); }
        static string TimeText(double ms) { TimeSpan t=TimeSpan.FromMilliseconds(Math.Max(0,ms));return ((int)t.TotalMinutes).ToString()+":"+t.Seconds.ToString("00"); }
        void StartSong() {
            if(playing || loaded==null || !SongOutputReady)return;
            double start=loopSection.Checked ? (double)loopA.Value*1000 : seekPosition; bool useLaptop=songOutput.SelectedIndex==1;if(!useLaptop)ReleaseAll();rate=(double)speed.Value/100.0;shift=(int)transpose.Value;pianoMode=hardwareSongTone.SelectedIndex>0;laptopSong=useLaptop;
            selectedSongTone=hardwareSongTone.SelectedItem as Tone;if(pianoMode&&!laptopSong){selectedSongBank=selectedSongTone==null?ToneBank:selectedSongTone.Bank;selectedSongProgram=selectedSongTone==null?ToneProgram:selectedSongTone.Program;}
            if(laptopSong){if(liveAudio==null)StartLive();if(liveAudio==null){laptopSong=false;playStatus.Text=liveState.Text;UpdateSongUI();return;}liveAudio.SongCore.Panic();UpdateSongVolume();liveAudio.SongCore.SetSustainProfile(liveSustainProfile.SelectedIndex);liveAudio.SongCore.FollowPrograms(!SoftwareOverride);if(SoftwareOverride)liveAudio.SongCore.SetStyle(softwareSongTone.SelectedIndex-1);}

            playing=true; paused=false;
            if(!SeekPlayback(start))return;
            songTimer.Start();UpdateUI();SongTick();
        }
        void FillHardwareSongTones(){if(hardwareSongTone==null)return;int old=Math.Max(1,hardwareSongTone.SelectedIndex);if(hardwareSongTone.SelectedIndex==0)old=0;hardwareSongTone.Items.Clear();hardwareSongTone.Items.Add("Follow MIDI file instruments");hardwareSongTone.Items.Add("Use current Sound Studio tone");hardwareSongTone.Items.AddRange(ToneCatalog.ForProfile(modelProfile==null?0:modelProfile.SelectedIndex));hardwareSongTone.SelectedIndex=Math.Min(old,hardwareSongTone.Items.Count-1);}
        bool PreparePlayback(){if(laptopSong)return liveAudio!=null&&liveAudio.Error==null;bool ok=true;if(pianoMode)for(int c=0;c<16;c++)if(c!=9){foreach(uint m in ToneCatalog.Messages(c,selectedSongBank,selectedSongProgram))ok=Send(m)&&ok;if(fxOverride.Checked){ok=CC(c,91,(int)reverbSend.Value)&&ok;ok=CC(c,93,(int)chorusSend.Value)&&ok;}}return ok;}

        void SongTick() {
            if(!playing || paused || loaded==null)return; if(laptopSong&&(liveAudio==null||liveAudio.Error!=null)){PlaybackFailure();return;}double pos=PlaybackPosition;
            double end=loopSection.Checked ? (double)loopB.Value*1000 : loaded.Duration+500;
            double dispatch=Math.Min(pos,loopSection.Checked?end-0.001:end);
            while(songIndex<loaded.Events.Count && loaded.Events[songIndex].Ms<=dispatch) {
                SongEvent e=loaded.Events[songIndex++]; if(e.Tempo>0)continue;
                if(!DispatchSong(e.Message)) { PlaybackFailure();return; }
            }
            ShowPosition(Math.Min(pos,loaded.Duration));
            playStatus.Text=TimeText(Math.Min(pos,loaded.Duration))+" / "+TimeText(loaded.Duration)+(laptopSong?"  |  Live / laptop audio":"  |  Piano: "+(pianoMode?(selectedSongTone==null?ToneName:selectedSongTone.Name):"original MIDI"));
            if(pos>=end) {
                if(loopSection.Checked && (loopB.Value-loopA.Value)>0.05m) { SeekPlayback((double)loopA.Value*1000); return; }
                bool again=repeat.Checked && loaded.Duration>0; StopSongOnly(); if(again)StartSong();else{progress.Value=1000;ShowPosition(loaded.Duration);playStatus.Text="Playback finished.";seekPosition=0;}
            }
        }
        void CancelSong() { if(songTimer==null)return; bool was=playing; playing=false;paused=false;DisposeSongAudio();laptopSong=false;songTimer.Stop();songClock.Reset();seekPosition=0;playOffset=0;ShowPosition(0);if(was){playStatus.Text="Stopped. Notes and sustain released.";}UpdateSongUI(); }
        void UpdateSongUI() {
            if(playSong==null)return; bool connected=SongOutputReady;
            playSong.Enabled=connected && loaded!=null && !playing; stopSong.Enabled=connected; library.Enabled=!playing;
            importSong.Enabled=saveSong.Enabled=!playing;exportSong.Enabled=removeSong.Enabled=!playing && library.SelectedItem!=null;
            speed.Enabled=transpose.Enabled=!playing;bool software=songOutput!=null&&songOutput.SelectedIndex==1;pianoOnly.Enabled=!playing&&!software;
            if(songOutput!=null){songOutput.Enabled=!playing;softwareSongTone.Enabled=software&&!playing;softwareSongTone.Visible=software;hardwareSongTone.Visible=!software;hardwareSongTone.Enabled=!playing&&!software;songToneLabel.Text=software?"Laptop instrument":"Piano instrument";}
            UpdatePlaybackOptions();
        }
    }
}
