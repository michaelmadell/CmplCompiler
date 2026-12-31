using System.Text.Json;

namespace CmplPiler.Core
{
    /// <summary>
    /// Persists a bounded MRU list of recently opened <c>.cmpl</c> project files.
    /// </summary>
    public sealed class RecentProjectsStore
    {
        private readonly string _storePath;
        private readonly int _maxEntries;

        public RecentProjectsStore(string? storePath = null, int maxEntries = 10)
        {
            _storePath = storePath ?? GetDefaultStorePath();
            _maxEntries = Math.Max(1, maxEntries);
        }

        public static string GetDefaultStorePath()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(appData, "CmplCompiler", "recent-projects.json");
        }

        public IReadOnlyList<string> Load()
        {
            try
            {
                if (!File.Exists(_storePath))
                    return [];

                var items = JsonSerializer.Deserialize<List<string>>(File.ReadAllText(_storePath));
                if (items == null)
                    return [];

                return items
                    .Where(p => !string.IsNullOrWhiteSpace(p))
                    .Take(_maxEntries)
                    .ToList();
            }
            catch
            {
                return [];
            }
        }

        public IReadOnlyList<string> Record(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                return Load();

            string normalized = Path.GetFullPath(filePath);
            StringComparison comparison = OperatingSystem.IsWindows()
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal;

            var entries = Load()
                .Where(existing => !string.Equals(existing, normalized, comparison))
                .Prepend(normalized)
                .Take(_maxEntries)
                .ToList();

            Save(entries);
            return entries;
        }

        public void Clear()
        {
            Save([]);
        }

        private void Save(List<string> entries)
        {
            try
            {
                string? dir = Path.GetDirectoryName(_storePath);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);

                string json = JsonSerializer.Serialize(entries, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(_storePath, json);
            }
            catch
            {
                // Best-effort persistence: never crash the UI over settings IO.
            }
        }
    }
}
