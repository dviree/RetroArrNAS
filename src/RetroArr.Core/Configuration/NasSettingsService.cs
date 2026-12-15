using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace RetroArr.Core.Configuration
{
    /// <summary>One NAS setting the settings page shows: an environment variable RetroArr reads.</summary>
    public sealed record NasSettingDef(string Key, string Group, string Label, string Help, string Default, string[]? Options = null)
    {
        /// <summary>How the page shows it: a choice of options, a number, or text.</summary>
        public string Kind => Options != null ? "choice"
            : Key.EndsWith("_DAYS", StringComparison.Ordinal) || Key.EndsWith("_HOURS", StringComparison.Ordinal)
              || Key.EndsWith("_MINUTES", StringComparison.Ordinal) || Key.EndsWith("_CONFIDENCE", StringComparison.Ordinal)
              || Key.EndsWith("_MB", StringComparison.Ordinal) ? "number" : "text";
    }

    /// <summary>What the page gets for one setting: its description, what is saved, what compose gives, what is in force.</summary>
    public sealed record NasSettingValue(string Key, string Group, string Label, string Help, string Kind, string Default, string[]? Options,
        string? Saved, string? FromCompose, string Effective);

    /// <summary>
    /// The NAS edition's settings, set on the settings page instead of in the compose file. They are the environment
    /// variables RetroArr reads (FILE_ACTIONS, CLEANUP_DAYS, PS_ZSTD_LIBRARY ...): what is saved here (nas-settings.json in
    /// the config folder) is set as that variable when RetroArr starts and when the page saves, and wins over compose.
    /// A setting left empty falls back to compose, then to RetroArr's own default. Keys and passwords are not here.
    /// </summary>
    [SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes")]
    public class NasSettingsService
    {
        private static readonly NLog.Logger _logger = NLog.LogManager.GetLogger(Logging.AppLoggerService.Configuration);
        private readonly ConfigurationService _config;
        private readonly object _lock = new();

        // What compose (the container's environment) gave each variable before anything here was applied
        private static readonly Dictionary<string, string?> _fromCompose = new(StringComparer.Ordinal);

        public NasSettingsService(ConfigurationService config)
        {
            _config = config;
            lock (_fromCompose)
                foreach (var def in Definitions)
                    if (!_fromCompose.ContainsKey(def.Key)) _fromCompose[def.Key] = Environment.GetEnvironmentVariable(def.Key);
        }

        private string FilePath => Path.Combine(_config.GetConfigDirectory(), "nas-settings.json");

        public static readonly IReadOnlyList<NasSettingDef> Definitions = new List<NasSettingDef>
        {
            // What RetroArr may change on its own
            new("FILE_ACTIONS", "files", "File actions",
                "What RetroArr may change on its own. Empty or 'on': everything except emptying the trash. 'off': a dry run, every step is only written to files.log. Or a list of jobs: import, cleanup, trash, switch, ps4merge, psnames, bios (add 'trash' to let the trash empty itself).",
                "", null),
            new("ARCHIVE_WAIT_HOURS", "files", "Wait for JDownloader (hours)",
                "A rar/7z set in a watch folder is left to JDownloader this long. RetroArr unpacks it itself only after that, and only if JDownloader has not.", "3", null),
            new("ARCHIVE_PASSWORDS", "files", "Archive passwords",
                "Extra passwords for locked archives, separated by ';'. They are tried after the list below and before what the names hold.", "", null),

            // Cleanup and trash
            new("CLEANUP", "cleanup", "Cleanup",
                "Sends what RetroArr left behind (work folders, half-written files) to the trash and removes empty folders in move-mode download folders.", "true",
                new[] { "true", "dryrun", "false" }),
            new("CLEANUP_DAYS", "cleanup", "Untouched for (days)", "How long a leftover or an empty folder must be untouched before it goes.", "2", null),
            new("CLEANUP_FOLDERS", "cleanup", "More folders to clean",
                "Folders whose contents go the same way, separated by ';'. The folders themselves stay.", "", null),
            new("CLEANUP_EMPTY_FOLDERS", "cleanup", "Remove empty download folders",
                "Remove folders with no file anywhere below them in move-mode download folders (never extracted/, usenet/ or qBittorrent's).", "true",
                new[] { "true", "false" }),
            new("TRASH_DAY_FOLDERS", "cleanup", "A trash folder per day",
                "What goes to the trash lies in a folder named by the day, like bin/261104/. Off: right in the bin.", "true", new[] { "true", "false" }),
            new("PS_STAGING", "cleanup", "PlayStation work folder", "Where RetroArr unpacks PlayStation archives before importing.", "/temp/retroarr-ps", null),
            new("SWITCH_WORK", "cleanup", "Switch work folder", "Where the Switch merge works.", "/temp/retroarr-switch", null),
            new("PS4_PKG_WORK", "cleanup", "PS4 merge work folder", "Where the PS4 base and update are built into one PKG.", "/temp/retroarr-ps4-merge", null),

            // PlayStation
            new("PS_IMPORT_FOLDERS", "playstation", "Import game folders",
                "Import PlayStation game folders. Off: they are left for a converter.", "true", new[] { "true", "false" }),
            new("PS_PKG_FOLDER", "playstation", "PS5 PKG folder", "The folder under roms/ps5 that PS5 PKGs go into.", "pkg", null),
            new("PS_ZSTD_LIBRARY", "playstation", "zstd library", "Where a zstd-compressed PS5 game is imported, as '<Game> [ID] [vN]-zstd'.", "/nas/games/ps5zstd", null),
            new("PS_LIBRARY_EXTRA", "playstation", "Other PS libraries",
                "Other PlayStation libraries (an LZ4 or zstd library), separated by ','. Only renamed, never filled.", "", null),
            new("PS_BACKPORT_FOLDER", "playstation", "Updates, DLC and backports", "Where PS5 updates, DLC and backports are kept.", "/nas/games/backport-updates-dlc", null),
            new("PS5_EXTRAS_MAX_MB", "playstation", "PS5 update/DLC size limit (MB)",
                "A PS5 PKG smaller than this, with nothing else telling what it is, is taken for an update or DLC and goes to the updates/DLC folder.", "1024", null),
            new("PS_COMPRESSION_SUFFIX", "playstation", "-lz4 / -zstd in folder names",
                "End a compressed PS5 game folder's name in -lz4 or -zstd, by what is in it.", "true", new[] { "true", "false" }),
            new("PS_HOLD_FILE", "playstation", "Converter lock file",
                "While this file exists (an LZ4/zstd converter is at work), no PlayStation download counts as finished.", "/host-tmp/ps5-smart-converter.lock", null),
            new("PS_RENAME", "playstation", "Name PS games", "Give PS entries that are only a title ID, or a release name, the game's name.", "true", new[] { "true", "false" }),
            new("PS_EXTRAS_SORT", "playstation", "Sort updates and DLC",
                "Sort what lies loose in the updates/DLC folder into updates/, dlc/ and backport/.", "true", new[] { "true", "false" }),
            new("PS4_MERGE", "playstation", "Merge PS4 folders", "Two folders of one PS4 game in roms/ps4 become one.", "true", new[] { "true", "false" }),
            new("PS4_PKG_MERGE", "playstation", "Merge PS4 base and update",
                "Build a PS4 game and its latest update into one checked PKG; the originals go to the trash.", "true", new[] { "true", "false" }),

            // Switch
            new("SWITCH_MERGE_MINUTES", "switch", "Switch merge every (minutes)", "How often the Switch merge runs.", "30", null),
            new("SWITCH_PARTS_FOLDER", "switch", "Switch parts folder", "Where Switch updates and DLC wait to be merged.", "/nas/games/switch-parts", null),
            new("SWITCH_KEYS_FILE", "switch", "Switch keys file",
                "Where the Switch keys file lies (its contents are never shown). The merge is off until it is there.", "/app/config/switch/prod.keys", null),

            // BIOS
            new("BIOS_SORT", "bios", "BIOS sorter",
                "Sort loose files and archives dropped into the BIOS folder into a folder per platform. 'dryrun' only lists it in files.log.", "false",
                new[] { "false", "dryrun", "true" }),
            new("BIOS_SORT_FOLDER", "bios", "BIOS folder", "The BIOS folder the sorter looks in.", "/nas/games/bios", null),

            // Links and AI
            new("HARDLINK_ROOT", "system", "Whole-volume mount", "A mount of the whole volume, so imports can hard link or reflink across shares.", "", null),
            new("OPENAI_MODEL", "system", "AI model", "The model the AI naming uses (the key is set in compose, never here).", "", null),
            new("AI_MIN_CONFIDENCE", "system", "AI minimum confidence", "How sure the AI must be before its name is used, 0 to 1.", "0.70", null),
        };

        private Dictionary<string, string> Load()
        {
            try
            {
                if (File.Exists(FilePath))
                    return JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(FilePath)) ?? new();
            }
            catch (Exception ex) { _logger.Warn($"[NasSettings] Could not read {FilePath}: {ex.Message}"); }
            return new();
        }

        /// <summary>Sets every saved setting as its environment variable; a setting not saved gets back what compose gave it.</summary>
        public void Apply()
        {
            lock (_lock)
            {
                var saved = Load();
                foreach (var def in Definitions)
                {
                    string? compose;
                    lock (_fromCompose) compose = _fromCompose.GetValueOrDefault(def.Key);
                    Environment.SetEnvironmentVariable(def.Key, saved.TryGetValue(def.Key, out var v) ? v : compose);
                }
            }
        }

        public List<NasSettingValue> Get()
        {
            var saved = Load();
            return Definitions.Select(d =>
            {
                string? compose;
                lock (_fromCompose) compose = _fromCompose.GetValueOrDefault(d.Key);
                var mine = saved.GetValueOrDefault(d.Key);
                var effective = mine ?? (string.IsNullOrEmpty(compose) ? d.Default : compose);
                return new NasSettingValue(d.Key, d.Group, d.Label, d.Help, d.Kind, d.Default, d.Options, mine, compose, effective);
            }).ToList();
        }

        /// <summary>Saves the settings the page sent: a known key with a value is kept, an empty one is removed.</summary>
        public List<NasSettingValue> Save(IDictionary<string, string?> values)
        {
            lock (_lock)
            {
                var known = Definitions.ToDictionary(d => d.Key, StringComparer.Ordinal);
                var saved = Load();
                foreach (var (key, raw) in values)
                {
                    if (!known.TryGetValue(key, out var def)) continue;
                    var value = (raw ?? string.Empty).Trim().Replace("\r", string.Empty).Replace("\n", " ");
                    if (value.Length == 0) { saved.Remove(key); continue; }
                    if (def.Options != null && !def.Options.Contains(value, StringComparer.OrdinalIgnoreCase))
                        throw new ArgumentException($"{def.Label}: '{value}' is not one of {string.Join(", ", def.Options)}");
                    saved[key] = value;
                }
                IO.AtomicFile.WriteAllText(FilePath, JsonSerializer.Serialize(saved, new JsonSerializerOptions { WriteIndented = true }));
                _logger.Info($"[NasSettings] Saved {saved.Count} NAS setting(s): {string.Join(", ", saved.Keys)}");
            }
            Apply();
            return Get();
        }

        /// <summary>The owner's archive password list (one per line), as the page shows and edits it.</summary>
        public string GetPasswordList()
        {
            var file = IO.ArchiveService.PasswordFile;
            try { return file != null && File.Exists(file) ? File.ReadAllText(file) : string.Empty; }
            catch (Exception) { return string.Empty; }
        }

        public void SavePasswordList(string? text)
        {
            var file = IO.ArchiveService.PasswordFile ?? Path.Combine(_config.GetConfigDirectory(), "archive-passwords.txt");
            var lines = (text ?? string.Empty).Replace("\r", string.Empty).Split('\n').Select(l => l.TrimEnd()).Where(l => l.Length > 0);
            IO.AtomicFile.WriteAllText(file, string.Join("\n", lines) + "\n");
            _logger.Info("[NasSettings] Archive password list saved");
        }
    }
}
