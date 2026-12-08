using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ParsecPiano {
    // Preferences are independent of MIDI state and use a small per-user text file.
    internal sealed class AppearancePreferences {
        internal bool Dark=false, Angular=true, StartFullscreen=false;
        internal int Palette=0, Layout=0;
        internal Color Custom=Color.FromArgb(186,140,246);
        internal static string FilePath { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Parsec Piano","appearance-v1.txt"); } }
        internal static AppearancePreferences Parse(string[] lines){
            AppearancePreferences p=new AppearancePreferences();
            foreach(string line in lines){int sep=line.IndexOf('=');if(sep<0)continue;string key=line.Substring(0,sep);string val=line.Substring(sep+1);bool b;int n;
                switch(key){
                    case "dark":if(bool.TryParse(val,out b))p.Dark=b;break;
                    case "angular":if(bool.TryParse(val,out b))p.Angular=b;break;
                    case "fullscreen":if(bool.TryParse(val,out b))p.StartFullscreen=b;break;
                    case "palette":if(int.TryParse(val,out n)&&n>=0&&n<=3)p.Palette=n;break;
                    case "layout":if(int.TryParse(val,out n)&&n>=0&&n<=2)p.Layout=n;break;
                    case "custom":if(int.TryParse(val,out n))p.Custom=Color.FromArgb(255,Color.FromArgb(n));break;
                }
            }return p;
        }
        internal string[] Serialize(){return new string[]{"dark="+Dark,"angular="+Angular,"fullscreen="+StartFullscreen,"palette="+Palette,"layout="+Layout,"custom="+Custom.ToArgb()};}
        internal static void SelfTest(){AppearancePreferences p=Parse(new string[]{"dark=True","layout=2","palette=3","angular=False","fullscreen=True","custom=-65536","nonsense","layout=9"});AppearancePreferences q=Parse(p.Serialize());if(!q.Dark||q.Angular||!q.StartFullscreen||q.Layout!=2||q.Palette!=3||q.Custom.ToArgb()!=Color.Red.ToArgb())throw new Exception("Appearance preferences round-trip failed.");}
    }
    public sealed partial class MainForm {
        AppearancePreferences appearance=new AppearancePreferences();
        Panel rail;Label railMenu;ComboBox modePicker;SmashButton fullButton,appearanceButton;
        bool fullscreen;int savedStyle;WindowPlacement savedPlacement;
        [StructLayout(LayoutKind.Sequential)] struct NativePoint{public int X,Y;}
        [StructLayout(LayoutKind.Sequential)] struct NativeRect{public int Left,Top,Right,Bottom;}
        [StructLayout(LayoutKind.Sequential)] struct WindowPlacement{public int Length,Flags,ShowCmd;public NativePoint MinPosition,MaxPosition;public NativeRect NormalPosition;}
        [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int GetStyle(IntPtr h,int index);
        [DllImport("user32.dll",EntryPoint="SetWindowLongW")] static extern int SetStyle(IntPtr h,int index,int value);
        [DllImport("user32.dll")] static extern bool GetWindowPlacement(IntPtr h,ref WindowPlacement p);
        [DllImport("user32.dll")] static extern bool SetWindowPlacement(IntPtr h,ref WindowPlacement p);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
        void BuildAppearanceFooter(){
            TableLayoutPanel footer=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=4,RowCount=1,BackColor=SmashTheme.Ink,Margin=System.Windows.Forms.Padding.Empty,Padding=new Padding(4,2,4,2)};
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,126));footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,125));footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,114));
            footer.Controls.Add(shellStatus,0,0);
            modePicker=new ComboBox{Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName="Switch mode",Margin=new Padding(2,4,2,2)};
            modePicker.Items.AddRange(modeNames);modePicker.SelectedIndex=0;modePicker.SelectedIndexChanged+=delegate{if(modePicker.SelectedIndex>=0&&tabs.SelectedIndex!=modePicker.SelectedIndex)tabs.SelectedIndex=modePicker.SelectedIndex;};footer.Controls.Add(modePicker,1,0);
            fullButton=new SmashButton{Text="Fullscreen F11",Dock=DockStyle.Fill,Margin=new Padding(2),Font=new Font("Segoe UI",9,FontStyle.Bold),Primary=true};fullButton.Click+=delegate{ToggleFullscreen();};footer.Controls.Add(fullButton,2,0);
            appearanceButton=new SmashButton{Text="Appearance",Dock=DockStyle.Fill,Margin=new Padding(2),Font=new Font("Segoe UI",9,FontStyle.Bold),Primary=true};appearanceButton.Click+=delegate{ShowAppearance();};footer.Controls.Add(appearanceButton,3,0);
            shell.Controls.Add(footer,0,2);shell.SetColumnSpan(footer,2);
        }
        void LoadAppearance(){try{if(File.Exists(AppearancePreferences.FilePath))appearance=AppearancePreferences.Parse(File.ReadAllLines(AppearancePreferences.FilePath));}catch(IOException){}catch(UnauthorizedAccessException){}
            Shown+=delegate{if(appearance.StartFullscreen&&!fullscreen)ToggleFullscreen();};
        }
        void SaveAppearance(){try{Directory.CreateDirectory(Path.GetDirectoryName(AppearancePreferences.FilePath));File.WriteAllLines(AppearancePreferences.FilePath,appearance.Serialize());}catch(Exception ex){MessageBox.Show(this,"Appearance applied, but preferences could not be saved: "+ex.Message,"Exploud's Piano",MessageBoxButtons.OK,MessageBoxIcon.Warning);}}
        Color EffectiveAccent(int i){switch(appearance.Palette){case 1:return Color.FromArgb(190,139,246);case 2:return Color.FromArgb(195,203,216);case 3:return appearance.Custom;default:return modeColors[i];}}
        void ApplyAppearance(){
            SmashTheme.DarkWorkspace=appearance.Dark;SmashTheme.Angular=appearance.Angular;SuspendLayout();shell.SuspendLayout();
            BackColor=SmashTheme.Paper;rail.Visible=appearance.Layout!=2;shell.ColumnStyles[0].Width=appearance.Layout==2?0:190;
            bool compact=appearance.Layout==1;railMenu.Text=compact?"QUICK MODES":"SELECT MODE";
            for(int i=0;i<tiles.Length;i++){ModeTile t=tiles[i];t.Compact=compact;t.Accent=EffectiveAccent(i);t.SetBounds(7,40+i*(compact?48:72),174,compact?46:68);t.Invalidate();}
            rail.AutoScrollMinSize=new Size(0,compact?335:480);
            for(int i=0;i<tabs.TabPages.Count;i++){TabPage p=tabs.TabPages[i];p.BackColor=SmashTheme.Paper;p.ForeColor=SmashTheme.TextColor;StyleMode(p,EffectiveAccent(i));}
            appearanceButton.Accent=fullButton.Accent=EffectiveAccent(Math.Max(0,tabs.SelectedIndex));appearanceButton.Invalidate();fullButton.Invalidate();
            UpdateSmashMode();shell.ResumeLayout(true);ResumeLayout(true);Invalidate(true);
        }
        // Use native style changes instead of recreating the Form handle. WinMM MIDI input
        // is registered against this HWND and must keep receiving messages in fullscreen.
        void ToggleFullscreen(){
            IntPtr h=Handle;
            if(!fullscreen){
                Rectangle target=Screen.FromHandle(h).Bounds;WindowPlacement wp=new WindowPlacement();wp.Length=Marshal.SizeOf(typeof(WindowPlacement));
                if(!GetWindowPlacement(h,ref wp))return;savedPlacement=wp;
                if(WindowState!=FormWindowState.Normal)WindowState=FormWindowState.Normal;
                savedStyle=GetStyle(h,-16);SetStyle(h,-16,savedStyle&~0x00CF0000); // caption, frame, system menu, min/max buttons
                if(!SetWindowPos(h,IntPtr.Zero,target.X,target.Y,target.Width,target.Height,0x0020|0x0004|0x0010)){
                    SetStyle(h,-16,savedStyle);SetWindowPlacement(h,ref savedPlacement);return;
                }
                fullscreen=true;fullButton.Text="Exit full F11";
            }else{
                SetStyle(h,-16,savedStyle);SetWindowPos(h,IntPtr.Zero,0,0,0,0,0x0020|0x0004|0x0002|0x0001|0x0010);SetWindowPlacement(h,ref savedPlacement);
                fullscreen=false;fullButton.Text="Fullscreen F11";
            }fullButton.Invalidate();
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys keyData){
            if(keyData==Keys.F11||(fullscreen&&keyData==Keys.Escape)){ToggleFullscreen();return true;}
            if(keyData==(Keys.Control|Keys.Oemcomma)){ShowAppearance();return true;}
            int k=(int)(keyData&Keys.KeyCode)-(int)Keys.D1;if((keyData&Keys.Modifiers)==Keys.Control&&k>=0&&k<modeNames.Length){tabs.SelectedIndex=k;return true;}
            return base.ProcessCmdKey(ref msg,keyData);
        }
        void ShowAppearance(){
            using(Form dialog=new Form{Text="Exploud's Piano / Appearance",StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,ShowInTaskbar=false,ClientSize=new Size(490,460),Font=new Font("Segoe UI",10),BackColor=SmashTheme.Paper,ForeColor=SmashTheme.TextColor}){
                Label header=new Label{Text="CUSTOMIZE YOUR STUDIO",Font=new Font("Segoe UI",17,FontStyle.Bold|FontStyle.Italic),Location=new Point(20,14),Size=new Size(450,37)};dialog.Controls.Add(header);
                ComboBox theme=AppearanceChoice(dialog,"Workspace theme",65,new string[]{"Ultimate light","Midnight dark"},appearance.Dark?1:0);
                ComboBox palette=AppearanceChoice(dialog,"Mode accents",111,new string[]{"Ultimate multicolor","Purple","Monochrome","Custom color"},appearance.Palette);
                ComboBox layout=AppearanceChoice(dialog,"Navigation layout",157,new string[]{"Full sidebar","Compact sidebar","Focus (hide sidebar)"},appearance.Layout);
                Color selected=appearance.Custom;Button choose=new Button{Text="Choose custom color",Location=new Point(20,205),Size=new Size(232,34)};Panel sample=new Panel{BackColor=selected,Location=new Point(267,205),Size=new Size(90,34),BorderStyle=BorderStyle.FixedSingle};dialog.Controls.Add(choose);dialog.Controls.Add(sample);
                choose.Click+=delegate{using(ColorDialog colors=new ColorDialog{Color=selected,FullOpen=true}){if(colors.ShowDialog(dialog)==DialogResult.OK){selected=colors.Color;sample.BackColor=selected;palette.SelectedIndex=3;}}};
                CheckBox angles=new CheckBox{Text="Angular Smash-style buttons and tiles",Checked=appearance.Angular,Location=new Point(20,255),Size=new Size(450,30)};dialog.Controls.Add(angles);
                CheckBox startup=new CheckBox{Text="Start in fullscreen",Checked=appearance.StartFullscreen,Location=new Point(20,290),Size=new Size(450,30)};dialog.Controls.Add(startup);
                Label hint=new Label{Text="F11: fullscreen  •  Esc: exit fullscreen\nCtrl+1–6: switch mode  •  Ctrl+, : appearance\nThe mode picker stays visible in Focus layout.",Location=new Point(20,325),Size=new Size(450,65)};dialog.Controls.Add(hint);
                Button reset=new Button{Text="Reset defaults",Location=new Point(20,404),Size=new Size(135,36)};reset.Click+=delegate{theme.SelectedIndex=0;palette.SelectedIndex=0;layout.SelectedIndex=0;angles.Checked=true;startup.Checked=false;selected=new AppearancePreferences().Custom;sample.BackColor=selected;};dialog.Controls.Add(reset);
                Button cancel=new Button{Text="Cancel",DialogResult=DialogResult.Cancel,Location=new Point(260,404),Size=new Size(98,36)};dialog.Controls.Add(cancel);dialog.CancelButton=cancel;
                Button apply=new Button{Text="Apply / Save",DialogResult=DialogResult.OK,Location=new Point(366,404),Size=new Size(104,36)};dialog.Controls.Add(apply);dialog.AcceptButton=apply;
                foreach(Control c in dialog.Controls){if(c is Button||c is ComboBox){c.BackColor=SmashTheme.Surface;c.ForeColor=SmashTheme.TextColor;} }
                if(dialog.ShowDialog(this)==DialogResult.OK){appearance.Dark=theme.SelectedIndex==1;appearance.Palette=palette.SelectedIndex;appearance.Layout=layout.SelectedIndex;appearance.Angular=angles.Checked;appearance.StartFullscreen=startup.Checked;appearance.Custom=selected;ApplyAppearance();SaveAppearance();}
            }
        }
        static ComboBox AppearanceChoice(Form dialog,string label,int y,string[] choices,int index){Label l=new Label{Text=label,Location=new Point(20,y+4),Size=new Size(190,28)};dialog.Controls.Add(l);ComboBox c=new ComboBox{Location=new Point(215,y),Size=new Size(255,30),DropDownStyle=ComboBoxStyle.DropDownList};c.Items.AddRange(choices);c.SelectedIndex=index;dialog.Controls.Add(c);return c;}
    }
}
