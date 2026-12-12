namespace MonitorSurround;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        L.Initialize(args is ["--language", var language] ? language : null);
        ApplicationConfiguration.Initialize();
        MainForm.ResumeState? resume = null;
        do
        {
            using var window = new MainForm(resume);
            Application.Run(window);
            resume = window.Resume;
        }
        while (resume != null);
    }
}
