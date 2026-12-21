using GearsAPI.Attributes;
using GearsAPI.Settings;
using GearsAPI.Settings.Global;
using GearsAPI.Settings.World;

namespace BorrowedTimeRoot
{
    /// <summary>
    /// Values for the "Spared Death Penalty" selector. Gears shows them as
    /// borrowedTimeGearsPrefixPenalty + name (Config/Localization.csv). The names must match
    /// BorrowedTime.FallbackPenalty in the core, because they are passed over as text.
    /// </summary>
    public enum GearsPenalty
    {
        None,
        XPOnly,
        Injured,
    }

    /// <summary>
    /// Gears entry point. Gears finds it by scanning the DLLs the game loaded for this mod (so it has
    /// to live here in the root, not in the reloadable core) and creates it with `new`.
    ///
    /// World settings flow: host picks values -> Gears saves them in the world -> joining clients
    /// receive them -> OnWorldSettingsLoaded fires (it can fire more than once, and fires BEFORE the
    /// world exists, so nothing here touches the world). We turn the values into text and hand them
    /// to the core, which applies them on top of settings.xml.
    ///
    /// Without Gears installed, nothing in this class ever runs. We ship GearsAPI.dll next to
    /// BorrowedTime.dll so this type still loads cleanly (the Gears docs' "optional dependency" setup).
    /// </summary>
    public class BorrowedTimeGears : IGearsModApi
    {
        public void InitMod(IGearsMod modInstance)
        {
            modInstance.WorldSettings?.BindSettingsClass(typeof(WorldBindings));
        }

        public void OnGlobalSettingsLoaded(IModGlobalSettings modSettings) { }

        public void OnWorldSettingsLoaded(IModWorldSettings worldSettings)
        {
            string text =
                $"StartingLives={Read(WorldBindings.StartingLives, 2)};" +
                $"MaxLives={Read(WorldBindings.MaxLives, 5)};" +
                $"RefillOnBloodMoon={Read(WorldBindings.RefillOnBloodMoon, false)};" +
                $"LivesPerBloodMoon={Read(WorldBindings.LivesPerBloodMoon, 1)};" +
                $"SkillPointsAtMaxLives={Read(WorldBindings.SkillPointsAtMaxLives, 1)};" +
                $"FallbackPenalty={Read(WorldBindings.FallbackPenalty, GearsPenalty.Injured)}";

            GearsBridge.Latest = text;
            Log.Out("[BorrowedTime] Gears world settings: " + text);
            CoreBridge.TryInvoke("applysettings " + text); // core may not be booted yet; it pulls GearsBridge.Latest on boot
        }

        static T Read<T>(IValueModSetting<T> setting, T fallback) => setting != null ? setting.SettingValue : fallback;

        /// <summary>
        /// Paths are "Category.Setting" for world settings; they match Mod/ModSettings.xml.
        /// Gears assigns these fields by reflection in BindSettingsClass, hence CS0649 is disabled.
        /// </summary>
#pragma warning disable CS0649
        static class WorldBindings
        {
            [Setting("Lives.StartingLives")] public static ISliderWorldSetting<int> StartingLives;
            [Setting("Lives.MaxLives")] public static ISliderWorldSetting<int> MaxLives;
            [Setting("Lives.RefillOnBloodMoon")] public static ISwitchWorldSetting<bool> RefillOnBloodMoon;
            [Setting("Lives.LivesPerBloodMoon")] public static ISliderWorldSetting<int> LivesPerBloodMoon;
            [Setting("Lives.SkillPointsAtMaxLives")] public static ISliderWorldSetting<int> SkillPointsAtMaxLives;
            [Setting("Lives.FallbackPenalty")] public static ISelectorWorldSetting<GearsPenalty> FallbackPenalty;
        }
#pragma warning restore CS0649
    }

    /// <summary>
    /// Holds the last Gears values as plain text. Deliberately has no Gears types in it, so the core
    /// can read it by reflection (BorrowedTimeRoot.GearsBridge.GetLatest) without touching GearsAPI.
    /// Null when Gears is not installed or no world has loaded yet.
    /// </summary>
    public static class GearsBridge
    {
        public static string Latest;
        public static string GetLatest() => Latest;
    }
}
