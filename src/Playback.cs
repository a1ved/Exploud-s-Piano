using System;
using System.Drawing;
using System.Windows.Forms;

namespace ParsecPiano {
    internal static class PlaybackRules {
        public static bool Transform(uint message,bool selectedTone,bool overrideFx,bool skipDrums,bool[] channels,int semitones,int velocityPercent,int pedalMode,int pedalValue,out uint result) {
            int s=(int)(message&255),k=s&240,c=s&15,a=(int)((message>>8)&127),b=(int)((message>>16)&127); result=0;
            if(!channels[c] || (c==9 && (skipDrums || selectedTone)))return false;
            if(selectedTone && (k==192 || (k==176 && (a==0||a==32||(overrideFx&&(a==91||a==93))))))return false;
            if(k==176 && ((a>=122 && a<=127 && a!=123) || (a==64 && pedalMode!=0)))return false;
            if((k==128||k==144||k==160)&&c!=9){a+=semitones;if(a<0||a>127)return false;}
            if(k==144&&b>0)b=Math.Max(1,Math.Min(127,(int)Math.Round(b*velocityPercent/100.0)));
            result=Midi.Pack(s,a,b);return true;
        }
        public static void SelfTest() {
            bool[] ch=new bool[16];ch[0]=ch[9]=true;uint r;
            if(!Transform(Midi.Pack(144,60,80),false,false,false,ch,12,50,0,127,out r)||r!=Midi.Pack(144,72,40))throw new Exception("Playback transpose/velocity test failed");
            if(Transform(Midi.Pack(153,36,80),true,false,false,ch,0,100,0,127,out r))throw new Exception("Drum filter test failed");
            if(Transform(Midi.Pack(176,64,0),false,false,false,ch,0,100,2,127,out r))throw new Exception("Pedal override test failed");
            if(!Transform(Midi.Pack(144,60,0),false,false,false,ch,0,200,0,127,out r)||r!=Midi.Pack(144,60,0))throw new Exception("Note-off test failed");
        }
    }
    public sealed partial class MainForm {
        Button pauseButton,restartButton,backButton,forwardButton; TrackBar seekBar; Label seekText; NumericUpDown loopA,loopB,velocityScale,songPedalValue;
        CheckBox loopSection,noDrums; ComboBox songPedal; CheckedListBox channelsList; bool paused,updatingSeek; double seekPosition,playOffset; bool[] activeChannels=new bool[16];
        double PlaybackPosition { get { return playOffset+songClock.Elapsed.TotalMilliseconds*rate; } }
        sealed class ChannelItem { public int Id; public int Notes; public override string ToString(){return "Channel "+(Id+1)+(Id==9?" (drums)":"")+" - "+Notes+" notes";} }
        void BuildPlaybackOptions(){
            SL("PLAYBACK CONTROLS",22,484,610,24).Font=new Font("Segoe UI",10,FontStyle.Bold);
            pauseButton=SB("Pause",22,511,140);restartButton=SB("Restart",172,511,140);backButton=SB("-10 seconds",322,511,150);forwardButton=SB("+10 seconds",482,511,150);
            seekBar=new TrackBar();seekBar.SetBounds(22,548,610,38);seekBar.Maximum=1000;seekBar.TickStyle=TickStyle.None;songPage.Controls.Add(seekBar);seekText=SL("0:00 / 0:00",22,584,610,23);
            loopSection=SC("Loop A-B",22,610,130);SL("Start (s)",162,610,95,25);loopA=SN(260,610,105,0,14400,0);SL("End (s)",378,610,88,25);loopB=SN(474,610,158,0,14400,0);loopA.DecimalPlaces=loopB.DecimalPlaces=1;loopA.Increment=loopB.Increment=0.5m;
            SL("Note velocity (%)",22,651,180,23);velocityScale=SN(22,675,150,10,200,100);noDrums=SC("Skip drums",190,675,140);noDrums.Checked=true;
            SL("Song sustain",340,651,170,23);songPedal=new ComboBox();songPedal.DropDownStyle=ComboBoxStyle.DropDownList;songPedal.Items.AddRange(new object[]{"From MIDI file","Off","Forced value"});songPedal.SelectedIndex=0;songPedal.SetBounds(340,675,185,28);songPage.Controls.Add(songPedal);songPedalValue=SN(535,675,97,0,127,127);
            SL("MIDI CHANNEL MIXER (uncheck to mute; select just one to solo)",22,714,610,25);channelsList=new CheckedListBox();channelsList.CheckOnClick=true;channelsList.SetBounds(22,742,610,114);songPage.Controls.Add(channelsList);
            SB("Enable all",22,865,140).Click+=delegate{if(!playing)for(int i=0;i<channelsList.Items.Count;i++)channelsList.SetItemChecked(i,true);};
            SB("Solo selected",172,865,160).Click+=delegate{if(!playing&&channelsList.SelectedIndex>=0)for(int i=0;i<channelsList.Items.Count;i++)channelsList.SetItemChecked(i,i==channelsList.SelectedIndex);};
            SL("Set mixer / loop options before pressing Play.",342,865,290,45).ForeColor=muted;
            pauseButton.Click+=delegate{TogglePause();};restartButton.Click+=delegate{MovePlayback(loopSection.Checked?(double)loopA.Value*1000:0);};backButton.Click+=delegate{MovePlayback((playing?PlaybackPosition:seekPosition)-10000);};forwardButton.Click+=delegate{MovePlayback((playing?PlaybackPosition:seekPosition)+10000);};
            seekBar.Scroll+=delegate{if(!updatingSeek&&loaded!=null)MovePlayback(loaded.Duration*seekBar.Value/1000.0);};
            loopSection.CheckedChanged+=delegate{UpdatePlaybackOptions();ShowRollPosition(playing?PlaybackPosition:seekPosition);};loopA.ValueChanged+=delegate{ShowRollPosition(playing?PlaybackPosition:seekPosition);};loopB.ValueChanged+=delegate{ShowRollPosition(playing?PlaybackPosition:seekPosition);};songPedal.SelectedIndexChanged+=delegate{UpdatePlaybackOptions();};
        }
        void ResetPlaybackOptions(){if(channelsList==null)return;channelsList.Items.Clear();seekPosition=playOffset=0;loopSection.Checked=false;loopA.Value=loopB.Value=0;ShowPosition(0);}
        void LoadChannelList(){if(channelsList==null||loaded==null)return;int[] counts=new int[16];bool[] used=new bool[16];foreach(SongEvent e in loaded.Events){if(e.Tempo>0)continue;int s=(int)(e.Message&255),c=s&15;used[c]=true;if((s&240)==144&&((e.Message>>16)&127)>0)counts[c]++;}channelsList.Items.Clear();for(int i=0;i<16;i++)if(used[i])channelsList.Items.Add(new ChannelItem{Id=i,Notes=counts[i]},true);loopB.Value=Math.Min(loopB.Maximum,(decimal)(loaded.Duration/1000));ShowPosition(0);}
        void UpdatePlaybackOptions(){if(pauseButton==null||songPedal==null||channelsList==null)return;bool ready=loaded!=null;pauseButton.Enabled=playing;pauseButton.Text=paused?"Resume":"Pause";restartButton.Enabled=backButton.Enabled=forwardButton.Enabled=seekBar.Enabled=ready;loopSection.Enabled=ready&&!playing;loopA.Enabled=loopB.Enabled=ready&&!playing&&loopSection.Checked;channelsList.Enabled=noDrums.Enabled=velocityScale.Enabled=songPedal.Enabled=!playing;songPedalValue.Enabled=!playing&&songPedal.SelectedIndex==2;UpdateRollUI();}
        void ShowPosition(double ms){if(seekBar==null)return;double dur=loaded==null?0:loaded.Duration;ms=Math.Max(0,Math.Min(ms,dur));updatingSeek=true;seekBar.Value=(int)Math.Min(1000,1000*ms/Math.Max(1,dur));progress.Value=seekBar.Value;seekText.Text=TimeText(ms)+" / "+TimeText(dur);updatingSeek=false;ShowRollPosition(ms);}
        void MovePlayback(double ms){if(loaded==null)return;ms=Math.Max(0,Math.Min(ms,loaded.Duration));if(playing){if(loopSection.Checked)ms=Math.Max((double)loopA.Value*1000,Math.Min(ms,(double)loopB.Value*1000-1));SeekPlayback(ms);}else{seekPosition=ms;ShowPosition(ms);}}
        void TogglePause(){if(!playing)return;if(paused){paused=false;SeekPlayback(playOffset);songTimer.Start();}else{playOffset=PlaybackPosition;songClock.Reset();paused=true;SilenceSong();songTimer.Stop();playStatus.Text="Paused. Resume continues at this position.";}UpdatePlaybackOptions();}
        void SilenceSong(){ClearSongVisual();if(laptopSong){if(liveAudio!=null)liveAudio.SongCore.Panic();return;}for(int c=0;c<16;c++){CC(c,64,0);CC(c,123,0);CC(c,120,0);}}
        void PlaybackFailure(){StopSongOnly();playStatus.Text="Playback stopped: audio or MIDI output failed. Check the selected destination.";}
        bool DispatchSong(uint msg){uint result;if(!PlaybackRules.Transform(msg,laptopSong?SoftwareOverride:pianoMode,!laptopSong&&fxOverride.Checked,laptopSong||noDrums.Checked,activeChannels,shift,(int)velocityScale.Value,songPedal.SelectedIndex,(int)songPedalValue.Value,out result))return true;return SongSend(result);}
        bool SeekPlayback(double ms){
            if(loopSection.Checked && (loopB.Value-loopA.Value<0.1m || (double)loopB.Value*1000>loaded.Duration+1)){ReleaseAll();playStatus.Text="Set a valid A-B range inside the song.";return false;}
            SilenceSong();songClock.Reset();playOffset=ms;songIndex=0;Array.Clear(activeChannels,0,16);foreach(object obj in channelsList.CheckedItems)activeChannels[((ChannelItem)obj).Id]=true;
            if(!paused){for(int c=0;c<16;c++){SongCC(c,121,0);SongCC(c,0,0);SongCC(c,32,0);SongSend(Midi.Pack(192|c,0,0));}if(!PreparePlayback()){PlaybackFailure();return false;}}
            // Restore channel settings before the seek point. Deliberately do not replay earlier notes.
            while(songIndex<loaded.Events.Count&&loaded.Events[songIndex].Ms<ms){SongEvent e=loaded.Events[songIndex++];if(e.Tempo>0||paused)continue;int k=(int)(e.Message&240),a=(int)((e.Message>>8)&127);if((k==176&&a<120)||k==192||k==224||k==208){if(!DispatchSong(e.Message)){PlaybackFailure();return false;}}}
            if(!paused&&!laptopSong&&pianoMode&&!PreparePlayback()){PlaybackFailure();return false;}
            if(!paused&&songPedal.SelectedIndex!=0)for(int c=0;c<16;c++)if(activeChannels[c]&& !SongCC(c,64,songPedal.SelectedIndex==1?0:(int)songPedalValue.Value)){PlaybackFailure();return false;}
            ShowPosition(ms);if(!paused)songClock.Restart();return true;
        }
    }
}
