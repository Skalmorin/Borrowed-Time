using System;
using System.Text;
using HarmonyLib;

namespace BorrowedTime
{
    /// <summary>
    /// Hot Reload's contract: a type whose full name ends in ".CoreEntry" with public static
    /// Boot(string) and Shutdown(). Optional Invoke(string) is our command surface - the root
    /// DLL's `lives` console command forwards to it by name.
    ///
    /// Rules this file must keep (from Mods/HotReload/docs/HOT_RELOAD.md):
    ///  - no MonoBehaviours anywhere in this assembly
    ///  - Shutdown must undo everything Boot did, because the next Boot runs in the same process
    /// </summary>
    public static class CoreEntry
    {
        const string HarmonyId = "com.marshall.borrowedtime";

        static Harmony harmony;
        static string modFolder;
        // Keep the exact delegate instance so Unregister removes the same one we added.
        static readonly ModEvents.ModEventHandlerDelegate<ModEvents.SPlayerSpawnedInWorldData> spawnHandler = Lives.OnPlayerSpawned;

        public static string Boot(string folder)
        {
            modFolder = folder;
            Lives.S = Settings.LoadEffective(folder);

            harmony = new Harmony(HarmonyId);
            harmony.PatchAll(typeof(CoreEntry).Assembly);
            ModEvents.PlayerSpawnedInWorld.RegisterHandler(spawnHandler);

            Lives.OnCoreBooted();

            Log.Out($"[BorrowedTime] Core booted. {Lives.S}");
            return "ok";
        }

        public static string Shutdown()
        {
            ModEvents.PlayerSpawnedInWorld.UnregisterHandler(spawnHandler);
            harmony?.UnpatchSelf();
            harmony = null;
            Log.Out("[BorrowedTime] Core shut down.");
            return "ok";
        }

        /// <summary>Text commands: "", "status", "set N", "add N", "reload".</summary>
        public static string Invoke(string command)
        {
            string[] parts = (command ?? "").Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            string verb = parts.Length > 0 ? parts[0].ToLowerInvariant() : "status";

            if (verb == "reload")
            {
                Lives.S = Settings.LoadEffective(modFolder);
                SyncLocal();
                return "Settings reloaded: " + Lives.S;
            }

            // Sent by the root DLL's Gears hook: "applysettings Key=Value;Key=Value;..."
            if (verb == "applysettings")
            {
                var s = Settings.Load(modFolder);
                s.ApplyText(parts.Length > 1 ? string.Join(" ", parts, 1, parts.Length - 1) : "", "Gears world settings");
                Lives.S = s;
                SyncLocal();
                return "Applied " + Lives.S;
            }

            var p = Lives.LocalPlayer;
            if (p == null) return "No local player (are you in a world, and not on a dedicated server console?).";

            switch (verb)
            {
                case "status":
                    return Status(p);

                case "set":
                case "add":
                    if (parts.Length < 2 || !int.TryParse(parts[1], out int n))
                        return $"Usage: lives {verb} <number>";
                    Lives.Set(p, verb == "set" ? n : Lives.Get(p) + n);
                    return Status(p);

                default:
                    return "Unknown. Try: lives | lives set <n> | lives add <n> | lives reload";
            }
        }

        // Settings can change the cap, so re-clamp and re-color for the player already in the world (if any).
        static void SyncLocal()
        {
            var p = Lives.LocalPlayer;
            if (p == null || !Lives.PermadeathActive) return;
            Lives.Set(p, Lives.Get(p));
        }

        static string Status(EntityPlayerLocal p)
        {
            var sb = new StringBuilder();
            sb.Append($"Spare lives: {Lives.Get(p)}");
            if (Lives.S.MaxLives > 0) sb.Append($" / {Lives.S.MaxLives}");
            sb.Append(Lives.PermadeathActive
                ? "   (Permanent Death is on - lives are active)"
                : "   (Death Penalty is NOT Permanent Death - the mod is idle)");
            sb.Append($"\nSettings: {Lives.S}");
            sb.Append($"\nBlood moon participation right now: {p.BloodMoonParticipation}");
            sb.Append($"\nCounter buff shown: {Lives.ActiveCounterBuff(p)}");
            return sb.ToString();
        }
    }
}
