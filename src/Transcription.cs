using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace ParsecPiano {
    public sealed partial class MainForm {
        TabPage aiPage; TextBox audioFile,aiLog; ComboBox aiModel,aiInstruments; CheckBox aiQuantize; Button aiStart,aiBrowse,aiCancel,aiLogin; Label aiStatus; Timer aiTimer;
        Process aiProcess; string aiOutput,aiTemp; bool aiCanceled; readonly object logLock=new object(); readonly StringBuilder aiBuffer=new StringBuilder();
        void BuildTranscription(){
            aiPage=new TabPage("Audio to MIDI");aiPage.AutoScroll=true;aiPage.AutoScrollMinSize=new Size(650,710);aiPage.BackColor=BackColor;tabs.TabPages.Add(aiPage);
            AL("Audio to MIDI",22,14,610,36).Font=new Font("Segoe UI",22,FontStyle.Bold);
            AL("Powered by MuScriptor (Kyutai + Mirelo). Optional local AI engine; use only audio you have the rights to transcribe. Model weights are noncommercial.",22,60,610,65);
            AB("Install uv (instructions)",22,131,195).Click+=delegate{OpenHelp("https://docs.astral.sh/uv/getting-started/installation/");};
            AB("Accept model license",229,131,190).Click+=delegate{OpenHelp("https://huggingface.co/MuScriptor/muscriptor-"+(string)aiModel.SelectedItem);};
            aiLogin=AB("Hugging Face login",431,131,201);aiLogin.Click+=delegate{try{Process.Start(new ProcessStartInfo(FindUvx(),"hf auth login"){UseShellExecute=true});}catch(Exception ex){aiStatus.Text=ex.Message;}};
            AL("Audio file",22,179,610,22);audioFile=new TextBox();audioFile.SetBounds(22,204,450,30);aiPage.Controls.Add(audioFile);aiBrowse=AB("Browse",482,202,150);aiBrowse.Click+=delegate{using(OpenFileDialog d=new OpenFileDialog()){d.Filter="Audio|*.wav;*.mp3;*.flac;*.ogg;*.m4a;*.aac;*.aiff|All files|*.*";if(d.ShowDialog()==DialogResult.OK)audioFile.Text=d.FileName;}};
            AL("AI model (small recommended on CPU)",22,249,330,24);AL("Instrument detection",360,249,270,24);
            aiModel=new ComboBox();aiModel.DropDownStyle=ComboBoxStyle.DropDownList;aiModel.Items.AddRange(new object[]{"small","medium","large"});aiModel.SelectedIndex=0;aiModel.SetBounds(22,276,310,30);aiPage.Controls.Add(aiModel);
            aiInstruments=new ComboBox();aiInstruments.DropDownStyle=ComboBoxStyle.DropDownList;aiInstruments.Items.AddRange(new object[]{"Automatic / all instruments","Piano only","Piano + acoustic guitar + bass"});aiInstruments.SelectedIndex=0;aiInstruments.SetBounds(360,276,272,30);aiPage.Controls.Add(aiInstruments);
            aiQuantize=new CheckBox();aiQuantize.Text="Quantize notes to detected beat grid";aiQuantize.SetBounds(22,319,610,32);aiPage.Controls.Add(aiQuantize);
            aiStart=AB("Transcribe and import MIDI",22,361,300);aiCancel=AB("Cancel transcription",342,361,290);aiCancel.Enabled=false;aiStart.Click+=delegate{StartTranscription();};aiCancel.Click+=delegate{CancelTranscription();};
            aiStatus=AL("First use: install uv, restart Exploud's Piano, accept the selected model's license and log in. Initial model downloads require internet.",22,405,610,76);
            aiLog=new TextBox();aiLog.Multiline=true;aiLog.ReadOnly=true;aiLog.ScrollBars=ScrollBars.Vertical;aiLog.SetBounds(22,489,610,152);aiLog.Font=new Font("Consolas",9);aiPage.Controls.Add(aiLog);
            AL("MP3 / WAV recommended. AAC and M4A depend on the installed audio decoder; convert to WAV if rejected. Transcription may be slow on CPU.",22,650,610,55).ForeColor=muted;
            aiTimer=new Timer();aiTimer.Interval=250;aiTimer.Tick+=delegate{PollTranscription();};
        }
        Label AL(string text,int x,int y,int w,int h){Label l=new Label();l.Text=text;l.SetBounds(x,y,w,h);aiPage.Controls.Add(l);return l;}
        Button AB(string text,int x,int y,int w){Button b=new SmashButton();b.Text=text;b.SetBounds(x,y,w,34);aiPage.Controls.Add(b);return b;}
        void OpenHelp(string url){try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}catch(Exception e){MessageBox.Show(this,e.Message);}}
        string FindUvx(){string user=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);foreach(string p in new[]{Path.Combine(user,".local","bin","uvx.exe"),Path.Combine(user,".cargo","bin","uvx.exe"),Path.Combine(local,"Microsoft","WinGet","Links","uvx.exe")})if(File.Exists(p))return p;return "uvx.exe";}
        static string QuotedPath(string s){return "\""+s.Replace("\"", "")+"\"";}
        void CaptureLog(object sender,DataReceivedEventArgs e){if(e.Data==null)return;lock(logLock){if(aiBuffer.Length>16000)aiBuffer.Remove(0,8000);aiBuffer.AppendLine(e.Data);}}
        void StartTranscription(){
            if(aiProcess!=null)return; if(!File.Exists(audioFile.Text)){aiStatus.Text="Select an existing audio file.";return;}
            if(MessageBox.Show(this,"Use the selected audio only if you have the necessary rights. MuScriptor model weights are for noncommercial use. Start local transcription?","MuScriptor",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
            try{
                string source=Path.GetFullPath(audioFile.Text);aiTemp=Path.Combine(Path.GetTempPath(),"ParsecPiano-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(aiTemp);aiOutput=Path.Combine(aiTemp,Path.GetFileNameWithoutExtension(source)+".mid");
                string args="muscriptor transcribe --model "+(string)aiModel.SelectedItem+" "+QuotedPath(source)+" -o "+QuotedPath(aiOutput);
                if(aiQuantize.Checked)args+=" --quantize";if(aiInstruments.SelectedIndex==1)args+=" --instruments acoustic_piano";if(aiInstruments.SelectedIndex==2)args+=" --instruments acoustic_piano,acoustic_guitar,acoustic_bass";
                Process p=new Process();p.StartInfo=new ProcessStartInfo(FindUvx(),args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,WorkingDirectory=aiTemp};p.OutputDataReceived+=CaptureLog;p.ErrorDataReceived+=CaptureLog;
                lock(logLock){aiBuffer.Length=0;}aiLog.Clear();aiCanceled=false;p.Start();aiProcess=p;p.BeginOutputReadLine();p.BeginErrorReadLine();aiStatus.Text="Transcribing locally. First run may download Python dependencies and model weights.";SetAiBusy(true);aiTimer.Start();
            }catch(Exception e){aiStatus.Text="Could not start: "+e.Message+". Install uv and restart the app.";if(aiProcess!=null)CancelTranscription();else{CleanAiTemp();SetAiBusy(false);}}
        }
        void SetAiBusy(bool busy){aiStart.Enabled=aiBrowse.Enabled=aiLogin.Enabled=audioFile.Enabled=aiModel.Enabled=aiInstruments.Enabled=aiQuantize.Enabled=!busy;aiCancel.Enabled=busy;}
        void PollTranscription(){
            if(aiProcess==null)return;string chunk;lock(logLock){chunk=aiBuffer.ToString();aiBuffer.Length=0;}if(chunk.Length>0){if(aiLog.TextLength>30000)aiLog.Text=aiLog.Text.Substring(aiLog.TextLength-16000);aiLog.AppendText(chunk);}
            if(!aiProcess.HasExited)return;aiProcess.WaitForExit();int code=aiProcess.ExitCode;lock(logLock){aiLog.AppendText(aiBuffer.ToString());aiBuffer.Length=0;}aiProcess.Dispose();aiProcess=null;aiTimer.Stop();SetAiBusy(false);
            try{if(aiCanceled){aiStatus.Text="Transcription canceled.";}else if(code!=0||!File.Exists(aiOutput)){aiStatus.Text="Transcription failed (exit "+code+"). Check log, model access, decoder and uv setup.";}else{Song.Load(aiOutput);Directory.CreateDirectory(libraryPath);string dest=UniquePath(Path.GetFileNameWithoutExtension(aiOutput));File.Copy(aiOutput,dest);if(!playing){RefreshLibrary(dest);tabs.SelectedTab=songPage;playStatus.Text="Transcription imported. Choose channels and press Play.";}aiStatus.Text="Saved to song library: "+Path.GetFileName(dest)+(playing?". Refresh library after playback.":"");}}catch(Exception e){aiStatus.Text="Could not import output: "+e.Message;}finally{CleanAiTemp();}
        }
        void CancelTranscription(){if(aiProcess==null||aiProcess.HasExited)return;aiCanceled=true;try{using(Process killer=Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"taskkill.exe"),"/PID "+aiProcess.Id+" /T /F"){UseShellExecute=false,CreateNoWindow=true})){killer.WaitForExit(2000);}}catch{try{aiProcess.Kill();}catch{}}aiStatus.Text="Cancel requested.";}
        void CleanAiTemp(){if(aiTemp!=null)try{Directory.Delete(aiTemp,true);}catch{}aiTemp=aiOutput=null;}
        void CloseTranscription(){if(aiProcess==null)return;CancelTranscription();try{if(aiProcess.WaitForExit(2000)){aiProcess.Dispose();aiProcess=null;CleanAiTemp();}}catch{}}
    }
}
