namespace CrimeCity.Releaser;

public static class Program
{
    [STAThread]
    public static void Main()
    {
        ApplicationConfiguration.Initialize();
        string? root = FindRepositoryRoot(AppContext.BaseDirectory);
        if (root is null)
        {
            MessageBox.Show("The releaser needs to run from inside the CrimeCity repository, where release.ps1 is.", "CrimeCity releaser", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        Application.Run(new ReleaserForm(root));
    }

    /// <summary>The folder holding release.ps1 and the game, found by walking up from the releaser's own folder, which is somewhere under it when it's built or run from the repository.</summary>
    public static string? FindRepositoryRoot(string start)
    {
        for (DirectoryInfo? folder = new(start); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "release.ps1")) && Directory.Exists(Path.Combine(folder.FullName, "CrimeCity")))
                return folder.FullName;
        }
        return null;
    }
}
