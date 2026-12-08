using OpenClaw.Shared;

namespace OpenClawTray;

/// <summary>
/// Compile-time app identity constants that vary between Dev and Release builds,
/// enabling side-by-side installation of both variants (similar to WinUI Gallery).
/// </summary>
internal static class AppIdentity
{
    /// <summary>Suggested existing Gateway address shown during Smart-Agent setup.</summary>
    public const string DefaultRemoteGatewayUrl = OpenClawAppIdentity.DefaultRemoteGatewayUrl;

#if DEV_BUILD
    /// <summary>Human-visible app name shown in tray tooltips, window titles, and notifications.</summary>
    public const string DisplayName = OpenClawAppIdentity.DevDisplayName;

    /// <summary>Short name used in tray tooltip prefix.</summary>
    public const string TrayName = OpenClawAppIdentity.DevDisplayName;

    /// <summary>
    /// Win32 AppUserModelID used for notifications and shell grouping. This applies to
    /// unpackaged (Inno Setup) installs only; packaged builds take their AUMID from the
    /// MSIX manifest instead. It must keep matching installer.iss MyAppAumid, and it is
    /// deliberately independent of Identity/@Name in Package.appxmanifest -- resyncing it
    /// to the MSIX identity would orphan the AUMID already written into existing users'
    /// Start menu shortcuts and break their notifications.
    /// </summary>
    public const string AppUserModelId = OpenClawAppIdentity.DevAppUserModelId;

    /// <summary>Windows Registry auto-start value name (must differ so both can auto-start).</summary>
    public const string AutoStartRegistryName = OpenClawAppIdentity.DevAutoStartName;

    /// <summary>Windows scheduled task name (must differ so both can auto-start).</summary>
    public const string StartupTaskName = OpenClawAppIdentity.DevStartupTaskName;

    /// <summary>MSIX manifest startup task identifier.</summary>
    public const string PackageStartupTaskId = OpenClawAppIdentity.DevPackageStartupTaskId;

    /// <summary>Leaf directory for local and roaming app-owned data.</summary>
    public const string DataDirectoryName = OpenClawAppIdentity.DevDataDirectoryName;

    /// <summary>Single-instance mutex base name.</summary>
    public const string MutexBaseName = OpenClawAppIdentity.DevMutexBaseName;

    /// <summary>Protocol scheme for deep links.</summary>
    public const string ProtocolScheme = OpenClawAppIdentity.DevProtocolScheme;

    /// <summary>App-owned WSL distro used by embedded setup.</summary>
    public const string SetupDistroName = OpenClawAppIdentity.DevDistroName;

    /// <summary>Loopback gateway port used by embedded setup.</summary>
    public const int SetupGatewayPort = OpenClawAppIdentity.DevManagedGatewayPort;

    /// <summary>Explicit IPv4 loopback gateway URL used by embedded setup and post-setup startup.</summary>
    public const string SetupGatewayUrl = OpenClawAppIdentity.DevManagedGatewayUrl;

    /// <summary>Loopback port owned by this build's local MCP server.</summary>
    public const int LocalMcpPort = OpenClawAppIdentity.DevLocalMcpPort;

    /// <summary>Whether this is a development build.</summary>
    public static bool IsDev => true;
#else
    /// <summary>Human-visible app name shown in tray tooltips, window titles, and notifications.</summary>
    public const string DisplayName = OpenClawAppIdentity.ReleaseDisplayName;

    /// <summary>Short name used in tray tooltip prefix.</summary>
    public const string TrayName = OpenClawAppIdentity.ReleaseDisplayName;

    /// <summary>
    /// Win32 AppUserModelID used for notifications and shell grouping. This applies to
    /// unpackaged (Inno Setup) installs only; packaged builds take their AUMID from the
    /// MSIX manifest instead. It must keep matching installer.iss MyAppAumid, and it is
    /// deliberately independent of Identity/@Name in Package.appxmanifest -- resyncing it
    /// to the MSIX identity would orphan the AUMID already written into existing users'
    /// Start menu shortcuts and break their notifications.
    /// </summary>
    public const string AppUserModelId = OpenClawAppIdentity.ReleaseAppUserModelId;

    /// <summary>Windows Registry auto-start value name.</summary>
    public const string AutoStartRegistryName = OpenClawAppIdentity.ReleaseAutoStartName;

    /// <summary>Windows scheduled task name.</summary>
    public const string StartupTaskName = OpenClawAppIdentity.ReleaseStartupTaskName;

    /// <summary>MSIX manifest startup task identifier.</summary>
    public const string PackageStartupTaskId = OpenClawAppIdentity.ReleasePackageStartupTaskId;

    /// <summary>Leaf directory for local and roaming app-owned data.</summary>
    public const string DataDirectoryName = OpenClawAppIdentity.ReleaseDataDirectoryName;

    /// <summary>Single-instance mutex base name.</summary>
    public const string MutexBaseName = OpenClawAppIdentity.ReleaseMutexBaseName;

    /// <summary>Protocol scheme for deep links.</summary>
    public const string ProtocolScheme = OpenClawAppIdentity.ReleaseProtocolScheme;

    /// <summary>App-owned WSL distro used by embedded setup.</summary>
    public const string SetupDistroName = OpenClawAppIdentity.ReleaseDistroName;

    /// <summary>Loopback gateway port used by embedded setup.</summary>
    public const int SetupGatewayPort = OpenClawAppIdentity.ReleaseManagedGatewayPort;

    /// <summary>Explicit IPv4 loopback gateway URL used by embedded setup and post-setup startup.</summary>
    public const string SetupGatewayUrl = OpenClawAppIdentity.ReleaseManagedGatewayUrl;

    /// <summary>Loopback port owned by this build's local MCP server.</summary>
    public const int LocalMcpPort = OpenClawAppIdentity.ReleaseLocalMcpPort;

    /// <summary>Whether this is a development build.</summary>
    public static bool IsDev => false;
#endif

    /// <summary>
    /// Data-isolated processes must not claim this build's persistent Windows
    /// integrations, which are shared by all processes running as this user.
    /// </summary>
    public static bool IsIsolated =>
        Environment.GetEnvironmentVariable("OPENCLAW_TRAY_DATA_DIR") is { Length: > 0 };

    public static string ResolveLocalDataDirectory()
        => Environment.GetEnvironmentVariable("OPENCLAW_TRAY_DATA_DIR") is { Length: > 0 } overrideDir
            ? overrideDir
            : Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                DataDirectoryName);

    /// <summary>
    /// Resolves setup-owned local state while preserving SetupEngine's dedicated
    /// local-data override contract.
    /// </summary>
    public static string ResolveSetupLocalDataDirectory()
    {
        if (Environment.GetEnvironmentVariable("OPENCLAW_TRAY_LOCALAPPDATA_DIR") is { Length: > 0 } localAppDataRoot)
            return Path.Combine(localAppDataRoot, DataDirectoryName);

        if (Environment.GetEnvironmentVariable("OPENCLAW_TRAY_LOCAL_DATA_DIR") is { Length: > 0 } localDataDir)
            return localDataDir;

        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            DataDirectoryName);
    }

    public static string ResolveRoamingDataDirectory()
        => Environment.GetEnvironmentVariable("OPENCLAW_TRAY_DATA_DIR") is { Length: > 0 } overrideDir
            ? overrideDir
            : Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                DataDirectoryName);

    public static string DecorateWindowTitle(string title)
        => IsDev ? $"{title} (Dev)" : title;
}
