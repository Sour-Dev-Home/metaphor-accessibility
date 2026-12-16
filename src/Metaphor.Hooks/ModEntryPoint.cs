using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using Metaphor.Composition;
using Metaphor.Core;
using Metaphor.Core.Announcements;
using Metaphor.Core.Audio;
using Metaphor.Core.Cues;
using Metaphor.Core.Logging;
using Metaphor.Core.Recording;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;
using Metaphor.Features.Menus;
using Metaphor.Features.Updates;
using Reloaded.Mod.Interfaces;
using Reloaded.Mod.Interfaces.Internal;

namespace Metaphor.Hooks;

/// <summary>The Reloaded-II entry point: the loader starts the first <see cref="IModV1"/> type in the mod's DLL
/// (docs/raw-sources/reloaded-ii-mod-entry-point-2026-11-15.md). A thin adapter: the work is in
/// <see cref="ModStartup"/>, and nothing here may throw into the game.</summary>
public sealed class ModEntryPoint : IMod
{
    /// <summary>Starts the announcer every feature speaks through (ADR 0004): Prism when it starts, silence otherwise,
    /// and in dev mode the transcript in front of either. In front of all of them, a source's speech can be stopped
    /// (#676).</summary>
    private static (StoppableAnnouncer Announcer, SwitchingAnnouncer? Switching) StartSpeech(
        string folder, DevMode devMode, Func<long> clock, ModLog log, IRecorder recorder)
    {
        var (speech, whyNot) = PrismSpeech.TryStart(folder, log.For(LogArea.Speech));
        // Its startup result (#824): the backend, or why there is none.
        log.Result(speech is null ? $"speech: unavailable, {whyNot}"
            : speech.BackendName is { } name ? $"speech: {name}"
            : "speech: unavailable, no speech backend is available", failed: speech?.BackendName is null);
        IAnnouncer announcer = speech is null ? new SilentAnnouncer() : speech;
        if (recorder.IsOn)
        {
            announcer = new RecordedAnnouncer(announcer, recorder); // What reached the backend (#1872).
        }
        if (DevModeLogs.Transcript(devMode, announcer, folder, clock) is { } transcript)
        {
            if (speech is not null)
            {
                speech.Noticed = transcript.Write; // A move's notice is said past it (#1331).
            }
            announcer = transcript;
        }
        return (new StoppableAnnouncer(announcer, speech is null ? () => { } : speech.StopSpeaking, speech), speech);
    }

    /// <summary>The report log a player attaches to a bug report (#188), fresh each run, in every build, cleaned by
    /// <paramref name="scrubber"/>. Null when it can't be opened.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A report log must never stop the mod.")]
    [SuppressMessage("Reliability", "CA2000", Justification = "Lives as long as the game process.")]
    private static ReportLog? OpenReportLog(string folder, LogScrubber scrubber)
    {
        try
        {
            ReportLog.KeepPrevious(folder); // the last session's log, scrubbed when written, before this one replaces it (#872)
            var stream = new FileStream(
                Path.Combine(folder, ReportLog.FileName), FileMode.Create, FileAccess.Write, FileShare.Read);
            var started = Process.GetCurrentProcess().StartTime;
            var report = new ReportLog(
                new StreamWriter(stream), () => (long)(DateTime.Now - started).TotalMilliseconds, scrubber);
            // The queue's last lines are the ones a crash report needs, so they're written on the way out, waiting
            // briefly so exit can't hang (#204). A crash in native code runs neither handler.
            AppDomain.CurrentDomain.ProcessExit += (_, _) => DrainBeforeExit(report);
            AppDomain.CurrentDomain.UnhandledException += (_, _) => DrainBeforeExit(report);
            return report;
        }
        catch (Exception)
        {
            return null;
        }
    }

    [SuppressMessage("Design", "CA1031", Justification = "An exit handler must never throw.")]
    private static void DrainBeforeExit(ReportLog report)
    {
        try
        {
            report.WaitForWrites(ReportLog.ErrorWriteTimeout);
        }
        catch (Exception)
        {
            // Exiting anyway; nothing to report to.
        }
    }

    // Kept so the watcher lives as long as the game process.
    private SettingsFile? settingsFile;
    // The sound cue player and its background thread, for the same reason; never disposed, like the watcher.
    private ICuePlayer? cues;
    // The game volume's thread (#927), for the same reason.
    private VolumeThread? gameVolume;
    // The live inspector (#291), dev mode and opt-in only; kept for the same reason.
    private LiveInspector? liveInspector;
    // The capture probes (CaptureProbes), dev mode only; kept for the same reason.
    private CaptureProbes? captureProbes;

    public Action Disposing => () => { };

    [SuppressMessage("Design", "CA1031", Justification = "An exception here would reach the game through the loader.")]
    public void StartEx(IModLoaderV1 loader, IModConfigV1 config)
    {
        try
        {
            ArgumentNullException.ThrowIfNull(loader);
            ArgumentNullException.ThrowIfNull(config);
            var modLoader = (IModLoader)loader;
            var folder = modLoader.GetDirectoryForModId(config.ModId);
            // Dev mode (ADR 0034), read once here and handed on: the one place the mod looks for its file.
            var devMode = DevMode.Read(name => File.Exists(Path.Combine(folder, name)));
            var logger = (ILogger)modLoader.GetLogger();
            // Every line for the loader's console also goes to the report log (#188).
            // The settings live in Reloaded-II's per-mod user-config folder (IModLoaderV3.GetModConfigDirectory, in
            // Reloaded.Mod.Interfaces 2.4.0), read now and again when the file changes (#104).
            var configFolder = modLoader.GetModConfigDirectory(config.ModId);
            // Both logs are cleaned the same way (#204, #824): Reloaded-II keeps its console in a log file too.
            var scrubber = new LogScrubber(LogScrubber.PathsToRedact(
                folder, configFolder, Environment.ProcessPath,
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Environment.UserName));
            var report = OpenReportLog(folder, scrubber);
            // Each area's lines carry its prefix; an error is on disk before the game goes on, in case a crash follows
            // (#204, #824).
            var log = new ModLog(line => logger.WriteLine($"[{config.ModId}] {line}"), report, scrubber);
            // Speech and the logs first: hooks are created with them, and one may fire at once.
            // The dev logs hold game text, so they open in dev mode only (ADR 0034); the report log's clock (#763).
            var started = Process.GetCurrentProcess().StartTime;
            Func<long> clock = () => (long)(DateTime.Now - started).TotalMilliseconds;
            // Dev mode's recording (#1872, ADR 0035): the last three minutes, saved beside the report log at each F8
            // mark, scrubbed as it is; nothing is kept or attached with dev mode off.
            var recorder = DevModeLogs.Recorder(devMode, name => File.Exists(Path.Combine(folder, name)), clock);
            recorder.Note(RecordKind.Header, "mod", ModBuild.Revision.CommitSha);
            var (announcer, switching) = StartSpeech(folder, devMode, clock, log, recorder);
            RecordingSaver.Attach(report, recorder, folder, scrubber, log.For(LogArea.Recording), announcer);
            var messageLog = DevModeLogs.OpenMessageLog(devMode, folder, clock);
            // The settings report only a file they can't use, so each of their lines is an error.
            // A by-ear session turns every testing feature on (#783); dev mode only, so a player's install never reads
            // it.
            var testingOn = DevModeLogs.TestingOn(devMode, name => File.Exists(Path.Combine(folder, name)));
            // Every feature module, whose settings the file is read for (#784).
            var modules = FeatureModules.Create();
            var settingsErrors = log.ErrorsFor(LogArea.Settings);
            var settings = new SettingsReloader(announcer, SettingCatalogue.From(modules), settingsErrors, testingOn);
            if (recorder.IsOn)
            {
                recorder.Note(RecordKind.Header, "testing", testingOn);
                settings.Applied = (how, text) => recorder.Note(RecordKind.Settings, how, text);
            }
            var file = SettingsFile.Open(configFolder, settings, settingsErrors);
            settingsFile = file;
            if (switching is not null)
            {
                switching.SaysMoves = () => settings.Current.IsOn(MenusFeature.SpeechMoves); // #1331
            }
            log.Result(File.Exists(Path.Combine(configFolder, ModSettings.FileName))
                ? $"settings: read from {ModSettings.FileName}"
                : $"settings: defaults, no {ModSettings.FileName} yet");
            // Sound cues play on their own thread through waveOut channels, at the settings in force (#636, #637,
            // ADR 0019).
            // With a report log, each one-shot cue is noted in it and listed at F8 marks (#1671).
            var cueTrail = report is null
                ? null
                : new CueTrail(report, () => Environment.TickCount64, () => SampledSounds.SoundSet.From(settings.Current));
            cues = new CuePlayer(new WaveOutDevice(), () => settings.Current, log.ErrorsFor(LogArea.Sounds), cueTrail);
            if (recorder.IsOn)
            {
                cues = new RecordedCues(cues, recorder); // Each cue played (#1872).
            }
            log.Result(settings.Current.SoundCues ? "sounds: on" : "sounds: off in the settings");
            // The game's own volume, which the settings menu lowers while open (#927); its thread first puts back a
            // level a run that ended while ducked left behind, whatever the settings say.
            gameVolume = new VolumeThread(
                new VolumeDuck(new GameSessionVolume(), configFolder), log.ErrorsFor(LogArea.Sounds));
            var services = HookServices.Speaking(
                modules, announcer, cues, settings, report, messageLog, folder, log, store: file, gameVolume: gameVolume,
                configFolder: configFolder, devMode: devMode, recorder: recorder);
            // Before the hooks, so the title screen's first events reach it; its outcome is logged in dev mode only.
            var updateLog = DevModeLogs.UpdateOutcome(devMode, log.For(LogArea.Updates));
            // The first-launch welcome (#617), queued after the load message and the title screen's own speech, before
            // any update notice; the file's flag keeps later launches quiet.
            if (services.Tips is { } tips)
            {
                services.MenuScreens.Observe(new WelcomeMessage(
                    config.ModVersion ?? "", TitleMenuFocus.Screen, settings.Speech(MenusFeature.Welcome, announcer),
                    () => settings.Current, file.MarkWelcomed, tips, () => services.LastDevice?.Known,
                    // What's new after an update (#2078), said at a launch where the welcome isn't.
                    new WhatsNewMessage(
                        WhatsNewFile.Embedded(), config.ModVersion ?? "", tips, settings.Speech(MenusFeature.WhatsNew, announcer),
                        () => services.LastDevice?.Known)));
            }
            StartUpdateCheck(config.ModVersion ?? "", announcer, settings, services.MenuScreens, updateLog);
            log.Result(settings.Current.CheckForUpdates ? "updates: check on" : "updates: check off in the settings");
            // The mod runs inside the game, so this process's exe is the game executable whose hash identifies the
            // build (seen in docs/raw-sources/mod-entry-point-first-run-2026-11-15.md). Hooks go in only on a known
            // build, through the loader (#39). Issue #21's spike scans first, so it reads the game's own bytes (#92).
            var candidates = HookLoader.Candidates(folder, devMode);
            var installTook = "";
            var status = ModStartup.CheckAndReport(
                config.ModId, Environment.ProcessPath ?? "", folder, () => KnownGameBuilds.All, HookLoader.Expected(candidates),
                build =>
                {
                    var started = StepTimer.Start();
                    try
                    {
                        return HookLoader.Install(
                            build, candidates, modLoader, services, log.For(LogArea.Hooks), log.ErrorsFor(LogArea.Hooks));
                    }
                    finally
                    {
                        installTook = " " + StepTimer.Took(started);
                    }
                },
                build => ScanIfRequested(folder, build, log.For(LogArea.Scan), log.ErrorsFor(LogArea.Scan)),
                announcer,
                // Only the success line can be turned off; a refusal or failure always speaks (#661).
                () => settings.Current.IsOn(MenusFeature.LoadMessage));
            // The load message is spoken (#187); the log repeats it for when speech didn't start. A reason means
            // something went wrong, so it's written as an error.
            (status.Reason is null ? log.For(LogArea.Startup) : log.ErrorsFor(LogArea.Startup))(
                $"build {ModBuild.Revision.CommitSha}{(ModBuild.Revision.HasUncommittedChanges ? "-dirty" : "")}: {status.State} on game build {status.GameBuildSha256}, hooks {status.HooksLoaded}/{status.HooksExpected}" +
                (status.Reason is null ? "" : $" ({status.Reason})") + $"; load message: {LoadMessage.For(status).Text}");
            recorder.Note(RecordKind.Header, "game", status.GameBuildSha256);
            log.Result(
                $"hooks: {status.HooksLoaded} of {status.HooksExpected} installed{installTook}" +
                (status.Reason is null ? "" : $", {status.Reason}"),
                failed: status.Reason is not null);
            // The tutorial and field tables are the game's own data, read from its archive beside the exe (#118, #742,
            // #743) once hooks are in on a known build; off the game's thread, and never written. Each one's line is
            // its startup result.
            if (status.HooksLoaded > 0 && Path.GetDirectoryName(Environment.ProcessPath) is { Length: > 0 } gameFolder)
            {
                // A failed load is an error line, on disk before the game goes on (#843).
                _ = services.Tutorials.LoadInBackground(
                    () => File.OpenRead(Path.Combine(gameFolder, "base.cpk")), line => log.Result(line),
                    line => log.Result(line, failed: true));
                _ = services.FieldTables.LoadInBackground(
                    () => File.OpenRead(Path.Combine(gameFolder, "base.cpk")), line => log.Result(line),
                    line => log.Result(line, failed: true));
            }
            // Dev mode and opt-in only (InspectorSwitch). After the hooks, so its reads never race their installation;
            // read-only, so the build check isn't needed; its task list is located only on a known build (#2058).
            liveInspector = LiveInspector.StartIfOptedIn(
                folder, devMode, services.TaskList.Address, log.For(LogArea.Inspector), log.ErrorsFor(LogArea.Inspector));
            // The capture probes' poll, dev mode only, read-only and started after the hooks so its reads never race
            // their installation; only on a known build, whose globals the loader located.
            captureProbes = status.HooksLoaded > 0 ? CaptureProbes.Start(services) : null;
        }
        catch (Exception)
        {
            // ModStartup doesn't throw; this covers the loader API, whose failures we can't report anywhere.
        }
    }

    /// <summary>The update notice (#576, ADR 0018): it hears the menu screens, and one request for this repository's
    /// releases goes out on a pool thread, unless the settings file turns the check off. The request has a short
    /// timeout and fails silently.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A failed update check must never reach the game.")]
    private static void StartUpdateCheck(
        string modVersion, IAnnouncer announcer, SettingsReloader settings, MenuScreens screens, Action<string> log)
    {
        // The notice's speech has its own setting (#661); the request is still checkForUpdates'.
        var notice = new UpdateNotice(
            modVersion, TitleMenuFocus.Screen, settings.Speech(UpdatesFeature.UpdateNotice, announcer),
            () => settings.Current.CheckForUpdates, log);
        screens.Observe(notice);
        // Off in the settings: the startup summary says so.
        if (!settings.Current.CheckForUpdates)
        {
            return;
        }
        _ = Task.Run(async () =>
        {
            try
            {
                using var releases = GitHubReleases.Create();
                await notice.CheckAsync(releases, CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception e)
            {
                log($"update check failed: {e.GetType().Name}");
            }
        });
    }

    /// <summary>Issue #21's spike: runs once, only when scripts/dev/session.ps1 spike put a probes file in the mod's
    /// folder, and before any hook installs. Its result goes through <paramref name="log"/>, or
    /// <paramref name="logError"/> when it failed, so the report log has it too (#204).</summary>
    private static void ScanIfRequested(string folder, string build, Action<string> log, Action<string> logError)
    {
        var scan = SignatureScan.ScanIfRequested(folder, build, OpenMainModuleForScan);
        if (scan is null)
        {
            return;
        }

        (scan.Error is null ? log : logError)(scan.Summary());
    }

    /// <summary>The game's main module for the signature scan, read a chunk at a time through
    /// <see cref="ModuleMemoryReader"/> as the hook loader reads it.</summary>
    private static ScannedModule OpenMainModuleForScan()
    {
        using var process = Process.GetCurrentProcess();
        var sinceStart = (long)(DateTime.Now - process.StartTime).TotalMilliseconds;
        var moduleBytes = process.MainModule?.ModuleMemorySize ??
            throw new InvalidOperationException("the game process has no main module");
        var (moduleBase, regions) = ModuleMemoryReader.MainModuleRegions();
        return new(moduleBytes, sinceStart, regions, (rva, buffer) => ModuleMemoryReader.ReadAt(moduleBase, rva, buffer));
    }

    // No hooks are installed yet, so there is nothing to suspend or unload; false hides those launcher buttons.
    public void Suspend() { }

    public void Resume() { }

    public void Unload() { }

    public bool CanUnload() => false;

    public bool CanSuspend() => false;
}
