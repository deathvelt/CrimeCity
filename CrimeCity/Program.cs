using System.Reflection;
using System.Runtime.InteropServices;
using Velopack;
using Velopack.Locators;

namespace CrimeCity;

public static class Program
{
    [STAThread]
    public static void Main()
    {
        // First, before anything else: when the installer or updater starts the game to run a setup step, this does the step and exits. Otherwise it returns at once.
        VelopackApp.Build().Run();
        if (OperatingSystem.IsWindows())
            SetDllDirectory(Path.Combine(AppContext.BaseDirectory, "lib"));
        AppDomain.CurrentDomain.AssemblyResolve += (sender, args) =>
        {
            string assemblyPath = Path.Combine(AppContext.BaseDirectory, "lib", new AssemblyName(args.Name).Name + ".dll");
            return File.Exists(assemblyPath) ? Assembly.LoadFrom(assemblyPath) : null;
        };
        // An installed copy's own folder is replaced whole by every update, so its logs live one level up, in the install root, where they survive.
        string logs = VelopackLocator.IsCurrentSet && VelopackLocator.Current is { CurrentlyInstalledVersion: not null, RootAppDir: string root }
            ? Path.Combine(root, "logs")
            : Path.Combine(AppContext.BaseDirectory, "logs");
        GameLog.Initialize("crimecity", logs);
        try
        {
            using var game = new TheGame();
            game.Run();
        }
        finally
        {
            GameLog.Shutdown();
        }
    }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SetDllDirectory(string lpPathName);
}