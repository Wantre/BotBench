namespace BotBench;

static class Program
{
    public static Dictionary<string, string> Cli = new(StringComparer.OrdinalIgnoreCase);

    [STAThread]
    static void Main(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
            if (args[i].StartsWith("--"))
            {
                var k = args[i][2..];
                Cli[k] = i + 1 < args.Length && !args[i + 1].StartsWith("--") ? args[++i] : "1";
            }
        if (Cli.ContainsKey("invisible"))
        {
            // relance BotBench lui-même sur le bureau invisible (tests sans fenêtre ni vol de focus)
            var rest = args.Where(a => !a.Equals("--invisible", StringComparison.OrdinalIgnoreCase)).Select(Launcher.Quote);
            HiddenDesktop.Start(Environment.ProcessPath!, string.Join(" ", rest), Paths.Root, _ => { });
            Thread.Sleep(1500);
            return;
        }
        Directory.CreateDirectory(Paths.Data);
        // L'interface est rendue par WebView2 (runtime Evergreen, livré avec Windows 10/11). Rien n'est installé ici.
        string wv = null;
        try { wv = Microsoft.Web.WebView2.Core.CoreWebView2Environment.GetAvailableBrowserVersionString(); } catch { }
        if (string.IsNullOrEmpty(wv))
        {
            const string msg = "Le runtime Microsoft Edge WebView2 est introuvable : l'interface de BotBench ne peut pas s'afficher.\n\n" +
                               "Installez « WebView2 Runtime (Evergreen) » depuis le site de Microsoft, puis relancez BotBench.";
            try { File.AppendAllText(Path.Combine(Paths.Data, "botbench.log"), $"[{DateTime.Now:HH:mm:ss}] ERREUR : runtime WebView2 absent\r\n"); } catch { }
            if (Cli.Count == 0) MessageBox.Show(msg, "BotBench");
            Environment.ExitCode = 3;
            return;
        }
        Application.SetHighDpiMode(HighDpiMode.SystemAware);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) =>
        {
            // bureau invisible : les dessins GDI+ vers l'écran peuvent échouer, sans conséquence
            if (e.Exception is System.Runtime.InteropServices.ExternalException && e.Exception.Message.Contains("GDI+")) return;
            try { File.AppendAllText(Path.Combine(Paths.Data, "botbench.log"), $"[{DateTime.Now:HH:mm:ss}] ERREUR : {e.Exception}\r\n"); } catch { }
            if (Cli.Count == 0) MessageBox.Show(e.Exception.ToString(), "BotBench : erreur");
        };
        Application.Run(new MainForm());
    }
}
