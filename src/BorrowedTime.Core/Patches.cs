using System;
using HarmonyLib;

namespace BorrowedTime
{
    // Both patches are thin: catch everything, hand off to Lives. An exception escaping a patch on
    // GameEventManager.HandleAction would break every game event in the game, not just ours.

    /// <summary>
    /// Every death/respawn penalty runs through this overload (the 10-parameter one).
    /// Prefix with `ref string name` lets us rename the sequence before vanilla looks it up.
    /// </summary>
    [HarmonyPatch(typeof(GameEventManager), nameof(GameEventManager.HandleAction), new[]
    {
        typeof(string), typeof(EntityPlayer), typeof(Entity), typeof(bool), typeof(string),
        typeof(string), typeof(bool), typeof(bool), typeof(string), typeof(GameEventActionSequence),
    })]
    internal static class Patch_GameEventManager_HandleAction
    {
        static void Prefix(ref string name, EntityPlayer requester)
        {
            try { Lives.OnGameEvent(ref name, requester); }
            catch (Exception e) { Log.Error("[BorrowedTime] HandleAction prefix failed: " + e); }
        }
    }

    /// <summary>Vanilla's own "you made it through the blood moon" signal (also drives the challenge).</summary>
    [HarmonyPatch(typeof(QuestEventManager), nameof(QuestEventManager.BloodMoonSurvived))]
    internal static class Patch_QuestEventManager_BloodMoonSurvived
    {
        static void Postfix()
        {
            try { Lives.OnBloodMoonSurvived(); }
            catch (Exception e) { Log.Error("[BorrowedTime] BloodMoonSurvived postfix failed: " + e); }
        }
    }
}
