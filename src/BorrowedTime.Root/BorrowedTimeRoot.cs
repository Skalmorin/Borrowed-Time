using System;
using System.IO;
using System.Linq;
using System.Reflection;

namespace BorrowedTimeRoot
{
    /// <summary>
    /// The game loads this DLL (it sits beside ModInfo.xml). It does as little as possible:
    ///  - If Hot Reload is installed, Hot Reload boots Reloadable/BorrowedTimeCore.dll for us. Do nothing.
    ///  - Otherwise (a normal player install), load the core the same way Hot Reload would and boot it.
    /// Either way, the same code runs, so what you test in dev is what players get.
    /// </summary>
    public class BorrowedTimeRoot : IModApi
    {
        public void InitMod(Mod _modInstance)
        {
            if (ModManager.ModLoaded("HotReload"))
            {
                Log.Out("[BorrowedTime] Hot Reload is installed; it will boot the core.");
                return;
            }
            CoreBridge.BootFromDisk(_modInstance.Path);
        }
    }

    /// <summary>Talks to the core by name only - never by compile-time type (Hot Reload rule #2).</summary>
    internal static class CoreBridge
    {
        const string EntryTypeName = "BorrowedTime.CoreEntry";

        public static void BootFromDisk(string modPath)
        {
            string dll = Path.Combine(modPath, "Reloadable", "BorrowedTimeCore.dll");
            try
            {
                var asm = Assembly.Load(File.ReadAllBytes(dll));
                var boot = asm.GetType(EntryTypeName, true).GetMethod("Boot", BindingFlags.Public | BindingFlags.Static);
                Log.Out("[BorrowedTime] Booted core: " + boot.Invoke(null, new object[] { modPath }));
            }
            catch (Exception e)
            {
                Log.Error($"[BorrowedTime] Could not boot {dll}: {e}");
            }
        }

        /// <summary>Like Invoke, but silent if the core isn't loaded yet (used by the Gears hook).</summary>
        public static void TryInvoke(string command)
        {
            try
            {
                if (FindEntry() == null) return;
                Log.Out("[BorrowedTime] " + Invoke(command));
            }
            catch (Exception e) { Log.Error("[BorrowedTime] " + command.Split(' ')[0] + " failed: " + e); }
        }

        static Type FindEntry() => AppDomain.CurrentDomain.GetAssemblies()
            .Reverse()
            .Select(a => a.GetType(EntryTypeName, false))
            .FirstOrDefault(t => t != null);

        /// <summary>Forward a text command to the newest loaded core.</summary>
        public static string Invoke(string command)
        {
            // After a hot reload there are several copies; the last one loaded is the live one.
            var entry = FindEntry();
            if (entry == null) return "BorrowedTime core is not loaded. Check Player.log for [BorrowedTime] / [HotReload].";

            var invoke = entry.GetMethod("Invoke", BindingFlags.Public | BindingFlags.Static);
            return (string)invoke.Invoke(null, new object[] { command });
        }
    }
}
