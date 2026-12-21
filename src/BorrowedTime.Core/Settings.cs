using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml;

namespace BorrowedTime
{
    /// <summary>Which vanilla penalty a spared death uses instead of the permadeath wipe.</summary>
    public enum FallbackPenalty
    {
        None,
        XPOnly,
        Injured,
    }

    /// <summary>Values read from Mods/BorrowedTime/settings.xml. Defaults apply when the file or a value is missing.</summary>
    public sealed class Settings
    {
        public int StartingLives = 2;
        public int MaxLives = 5;          // 0 = no cap
        public bool RefillOnBloodMoon = false;
        public int LivesPerBloodMoon = 1;
        public int SkillPointsAtMaxLives = 1;  // per blood-moon life that couldn't be banked; 0 = off
        public FallbackPenalty Fallback = FallbackPenalty.Injured;

        public string Source = "defaults";

        public int Cap => MaxLives > 0 ? MaxLives : int.MaxValue;

        /// <summary>What "Refill" refills to: MaxLives, or StartingLives when there is no cap.</summary>
        public int RefillTarget => MaxLives > 0 ? MaxLives : StartingLives;

        /// <summary>
        /// Effective settings: settings.xml, then Gears world settings on top when the Gears mod
        /// has delivered some (it saves them per world and sends the host's values to clients).
        /// </summary>
        public static Settings LoadEffective(string modFolder)
        {
            var s = Load(modFolder);
            string gears = GearsLatest();
            if (!string.IsNullOrEmpty(gears)) s.ApplyText(gears, "Gears world settings");
            return s;
        }

        /// <summary>Reads BorrowedTimeRoot.GearsBridge.GetLatest() by name (the root DLL owns the Gears hook).</summary>
        static string GearsLatest()
        {
            try
            {
                var t = AppDomain.CurrentDomain.GetAssemblies()
                    .Select(a => a.GetType("BorrowedTimeRoot.GearsBridge", false))
                    .FirstOrDefault(x => x != null);
                return t?.GetMethod("GetLatest", BindingFlags.Public | BindingFlags.Static)?.Invoke(null, null) as string;
            }
            catch { return null; }
        }

        /// <summary>Apply "Key=Value;Key=Value" (names as in settings.xml). Unknown keys are logged and skipped.</summary>
        public void ApplyText(string text, string source)
        {
            foreach (string pair in (text ?? "").Split(';'))
            {
                int eq = pair.IndexOf('=');
                if (eq <= 0) continue;
                string key = pair.Substring(0, eq).Trim();
                string val = pair.Substring(eq + 1).Trim();
                bool ok = true;
                switch (key)
                {
                    case "StartingLives": ok = TryNonNeg(val, ref StartingLives); break;
                    case "MaxLives": ok = TryNonNeg(val, ref MaxLives); break;
                    case "LivesPerBloodMoon": ok = TryNonNeg(val, ref LivesPerBloodMoon); break;
                    case "SkillPointsAtMaxLives": ok = TryNonNeg(val, ref SkillPointsAtMaxLives); break;
                    case "RefillOnBloodMoon": ok = bool.TryParse(val, out RefillOnBloodMoon); break;
                    case "FallbackPenalty": ok = Enum.TryParse(val, true, out Fallback); break;
                    default: Log.Warning($"[BorrowedTime] Unknown setting '{key}' from {source}."); continue;
                }
                if (!ok) Log.Warning($"[BorrowedTime] Bad value {key}='{val}' from {source}; kept {key} as it was.");
            }
            Clamp();
            Source = source;
        }

        static bool TryNonNeg(string raw, ref int field)
        {
            if (!int.TryParse(raw, out int v) || v < 0) return false;
            field = v;
            return true;
        }

        void Clamp()
        {
            if (MaxLives > 0 && StartingLives > MaxLives)
            {
                Log.Warning($"[BorrowedTime] StartingLives ({StartingLives}) is above MaxLives ({MaxLives}); clamping.");
                StartingLives = MaxLives;
            }
        }

        public static Settings Load(string modFolder)
        {
            var s = new Settings();
            string path = Path.Combine(modFolder ?? "", "settings.xml");
            s.Source = "settings.xml";
            if (!File.Exists(path))
            {
                Log.Warning($"[BorrowedTime] {path} not found, using defaults.");
                return s;
            }

            try
            {
                var doc = new XmlDocument();
                doc.Load(path);
                s.StartingLives = ReadInt(doc, "StartingLives", s.StartingLives, 0);
                s.MaxLives = ReadInt(doc, "MaxLives", s.MaxLives, 0);
                s.LivesPerBloodMoon = ReadInt(doc, "LivesPerBloodMoon", s.LivesPerBloodMoon, 0);
                string refill = ReadString(doc, "RefillOnBloodMoon");
                if (refill != null && !bool.TryParse(refill, out s.RefillOnBloodMoon))
                    Log.Warning($"[BorrowedTime] RefillOnBloodMoon '{refill}' is not true or false. Using false.");
                s.SkillPointsAtMaxLives = ReadInt(doc, "SkillPointsAtMaxLives", s.SkillPointsAtMaxLives, 0);

                string fb = ReadString(doc, "FallbackPenalty");
                if (fb != null)
                {
                    if (Enum.TryParse(fb, true, out FallbackPenalty parsed)) s.Fallback = parsed;
                    else Log.Warning($"[BorrowedTime] FallbackPenalty '{fb}' is not None, XPOnly or Injured. Using {s.Fallback}.");
                }
            }
            catch (Exception e)
            {
                Log.Error($"[BorrowedTime] Could not read {path}: {e.Message}. Using defaults.");
                return new Settings();
            }

            s.Clamp();
            return s;
        }

        public override string ToString() =>
            $"StartingLives={StartingLives}, MaxLives={(MaxLives > 0 ? MaxLives.ToString() : "none")}, " +
            $"BloodMoonReward={(RefillOnBloodMoon ? $"Refill (to {RefillTarget})" : $"+{LivesPerBloodMoon}")}, " +
            $"SkillPointsAtMaxLives={SkillPointsAtMaxLives}, FallbackPenalty={Fallback}  [from {Source}]";

        static string ReadString(XmlDocument doc, string element)
        {
            var node = doc.SelectSingleNode($"/BorrowedTime/{element}") as XmlElement;
            return node?.GetAttribute("value");
        }

        static int ReadInt(XmlDocument doc, string element, int fallback, int min)
        {
            string raw = ReadString(doc, element);
            if (string.IsNullOrEmpty(raw)) return fallback;
            if (int.TryParse(raw, out int v) && v >= min) return v;
            Log.Warning($"[BorrowedTime] {element}='{raw}' is not a whole number >= {min}. Using {fallback}.");
            return fallback;
        }
    }
}
