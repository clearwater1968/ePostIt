using ePostIt.Tray;

namespace ePostIt;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();

        // The tray context owns the forms and keeps the app running
        // while they are unloaded.
        Application.Run(new TrayApplicationContext());
    }
}
