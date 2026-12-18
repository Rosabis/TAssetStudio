using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace AssetStudio
{
    public static class UnityCNManager
    {
        public const string KeysFileName = "Keys.json";

        private static List<UnityCN.Entry> Entries = new List<UnityCN.Entry>();

        static UnityCNManager()
        {
            try
            {
                var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, KeysFileName);
                if (File.Exists(path))
                    Entries = JsonSerializer.Deserialize<List<UnityCN.Entry>>(File.ReadAllText(path)) ?? new List<UnityCN.Entry>();
            }
            catch (Exception e)
            {
                Logger.Warning($"[UnityCN] Failed to load {KeysFileName}: {e.Message}");
            }
        }

        public static void SetKey(int index)
        {
            if (TryGetEntry(index, out var entry) && UnityCN.SetKey(entry))
                Logger.Info($"[UnityCN] Selected Key is {entry.Name}");
            else
                Logger.Error("[UnityCN] Invalid Key !!");
        }

        public static bool TryGetEntry(int index, out UnityCN.Entry entry)
        {
            if (index >= 0 && index < Entries.Count)
            {
                entry = Entries[index];
                return true;
            }
            entry = null;
            Logger.Error($"[UnityCN] Invalid Index {index}. Available keys:\n{ToString()}");
            return false;
        }

        public static UnityCN.Entry[] GetEntries() => Entries.ToArray();

        public new static string ToString() => string.Join("\n", Entries.Select((x, i) => $"{i}: {x.Name}"));
    }
}
