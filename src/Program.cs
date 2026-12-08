using System;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

[assembly: AssemblyTitle("Exploud's Piano")]
[assembly: AssemblyProduct("Exploud's Piano")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace ParsecPiano {
    internal static class Program {
        [STAThread]
        private static int Main(string[] args) {
            if (args.Length > 0 && args[0] == "--self-test") {
                try {
                    if (args.Length != 2) throw new ArgumentException("Supply the example MIDI path.");
                    AppearancePreferences.SelfTest();
                    NoteEditing.SelfTest();
                    ToneCatalog.SelfTest();
                    LiveSynthCore.SelfTest();
                    SampleBank.SelfTest();
                    Song.SelfTest(Path.GetFullPath(args[1]));
                    PlaybackRules.SelfTest();
                    RollData.SelfTest(Path.GetFullPath(args[1]));
                    Console.WriteLine("MIDI parser, composer, tone catalog, playback, live synth piano roll and appearance preferences self-tests passed.");
                    return 0;
                } catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
            }
            try { MainForm.Run(); return 0; }
            catch (Exception ex) {
                MessageBox.Show(ex.ToString(), "Exploud's Piano startup error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
        }
    }
}
