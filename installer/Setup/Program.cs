using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Principal;
using System.Windows.Forms;

namespace WebsiteContentManager.Setup;

/// <summary>
/// Extrait Installer.msi dans un dossier temporaire, le confie à Windows Installer, puis l'efface.
/// Les fenêtres, la mise à jour et la désinstallation sont donc exactement celles du MSI.
/// </summary>
internal static class Program
{
    /// <summary>Installation sans fenêtre, comme les autres installateurs de l'entreprise.</summary>
    private const string SilentOption = "--silencieux";

    private const string MsiName = "Installer.msi";

    // Codes de Windows Installer et de Windows.
    private const int InstallationCancelled = 1602;
    private const int InstallationFailed = 1603;
    private const int ElevationRefused = 1223;

    [STAThread]
    private static int Main(string[] args)
    {
        var silent = args.Contains(SilentOption, StringComparer.OrdinalIgnoreCase);
        var folder = Path.Combine(Path.GetTempPath(), "JASP-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(folder);
            return Install(Extract(folder), silent);
        }
        catch (Win32Exception exception) when (exception.NativeErrorCode == ElevationRefused)
        {
            return InstallationCancelled;
        }
        catch (Exception exception)
        {
            if (!silent)
            {
                MessageBox.Show("L'installation n'a pas pu démarrer.\n\n" + exception.Message, "JASP",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }

            return InstallationFailed;
        }
        finally
        {
            Delete(folder);
        }
    }

    private static string Extract(string folder)
    {
        var msi = Path.Combine(folder, MsiName);
        using var source = Assembly.GetExecutingAssembly().GetManifestResourceStream(MsiName)
            ?? throw new InvalidOperationException("Le fichier d'installation est incomplet.");
        using var target = File.Create(msi);
        source.CopyTo(target);
        return msi;
    }

    /// <returns>Code de retour de Windows Installer ; 0 : réussite.</returns>
    private static int Install(string msi, bool silent)
    {
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "msiexec.exe"))
        {
            Arguments = $"/i \"{msi}\"" + (silent ? " /qn /norestart" : string.Empty),
            UseShellExecute = true,
        };
        if (silent && !IsAdministrator())
        {
            // Sans fenêtre, Windows Installer ne peut pas demander lui-même ces droits.
            start.Verb = "runas";
        }

        using var installation = Process.Start(start)!;
        installation.WaitForExit();
        return installation.ExitCode;
    }

    private static bool IsAdministrator()
    {
        using var user = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(user).IsInRole(WindowsBuiltInRole.Administrator);
    }

    private static void Delete(string folder)
    {
        try
        {
            Directory.Delete(folder, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Dossier temporaire encore tenu par Windows : sans conséquence.
        }
    }
}
