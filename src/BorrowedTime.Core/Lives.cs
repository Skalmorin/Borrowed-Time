using System;

namespace BorrowedTime
{
    /// <summary>
    /// All of the mod's rules, in one place.
    ///
    /// How vanilla applies the death penalty (V3.5.0 b16, verified in Assembly-CSharp):
    ///   EntityPlayer.HandleClientDeath reads GameStats DeathPenalty and runs one of the game event
    ///   sequences game_on_death_none / _default / _injured / _permanent.
    ///   PlayerMoveController.updateRespawn does the same with game_on_respawn_*.
    ///   Both go through GameEventManager.HandleAction(name, requester, ...).
    /// So to "spare" a permadeath we just rename the sequence before it runs (see Patches.cs).
    ///
    /// State is stored as cvars on the player, so it saves with the character and syncs like
    /// any other cvar. The count is shown by the buff buffBorrowedTimeCounter (Config/buffs.xml).
    /// </summary>
    internal static class Lives
    {
        // '$' prefix is required for a buff's display_value to render it (kb/07 §10.3). '$' cvars
        // still save with the character and still sync (only '.' cvars are local-only).
        public const string CVarLives = "$borrowedtime_lives";    // spare lives left
        public const string CVarInit = "borrowedtime_init";       // 1 once this character has been seeded
        public const string CVarPending = "borrowedtime_pending"; // 1 between a spared death and its respawn

        // Three copies of the counter buff that differ only in color (Config/buffs.xml).
        public const string CounterBuff = "buffBorrowedTimeCounter";          // 2+ lives, green
        public const string CounterBuffLow = "buffBorrowedTimeCounterLow";    // 1 life, orange
        public const string CounterBuffLast = "buffBorrowedTimeCounterLast";  // 0 lives, red + blinking
        static readonly string[] CounterBuffs = { CounterBuff, CounterBuffLow, CounterBuffLast };

        const string DeathPermanent = "game_on_death_permanent";
        const string RespawnPermanent = "game_on_respawn_permanent";

        public static Settings S = new Settings();

        /// <summary>True when the world's Death Penalty is Permanent Death. The mod does nothing otherwise.</summary>
        public static bool PermadeathActive =>
            GameStats.GetInt(EnumGameStats.DeathPenalty) == (int)EnumDeathPenalty.Permadeath;

        public static EntityPlayerLocal LocalPlayer => GameManager.Instance?.World?.GetPrimaryPlayer();

        // ---------------------------------------------------------------- cvar helpers

        public static void EnsureInit(EntityPlayer p)
        {
            if (p?.Buffs == null) return;

            if (p.Buffs.GetCustomVar(CVarInit) < 0.5f)
            {
                p.Buffs.SetCustomVar(CVarLives, Math.Min(S.StartingLives, S.Cap));
                p.Buffs.SetCustomVar(CVarInit, 1f);
                Log.Out($"[BorrowedTime] Seeded {p.EntityName} with {S.StartingLives} lives.");
            }
        }

        public static int Get(EntityPlayer p)
        {
            EnsureInit(p);
            return (int)Math.Round(p.Buffs.GetCustomVar(CVarLives));
        }

        public static void Set(EntityPlayer p, int value)
        {
            EnsureInit(p);
            value = Math.Max(0, Math.Min(value, S.Cap));
            p.Buffs.SetCustomVar(CVarLives, value);
            SyncCounterBuff(p);
        }

        /// <summary>
        /// Keep exactly the right-colored counter buff on the player while Permanent Death is on,
        /// and none otherwise. Call after anything that changes the count.
        /// </summary>
        public static void SyncCounterBuff(EntityPlayer p)
        {
            if (p?.Buffs == null) return;
            string want = PermadeathActive ? CounterBuffFor(Get(p)) : null;
            foreach (string b in CounterBuffs)
            {
                bool has = p.Buffs.HasBuff(b);
                if (b == want && !has) p.Buffs.AddBuff(b);
                else if (b != want && has) p.Buffs.RemoveBuff(b);
            }
        }

        static string CounterBuffFor(int lives) =>
            lives <= 0 ? CounterBuffLast : lives == 1 ? CounterBuffLow : CounterBuff;

        public static string ActiveCounterBuff(EntityPlayer p)
        {
            foreach (string b in CounterBuffs) if (p.Buffs.HasBuff(b)) return b;
            return "none";
        }

        static bool Pending(EntityPlayer p) => p.Buffs.GetCustomVar(CVarPending) > 0.5f;
        static void SetPending(EntityPlayer p, bool on) => p.Buffs.SetCustomVar(CVarPending, on ? 1f : 0f);

        public static void Tell(EntityPlayerLocal p, string msg)
        {
            Log.Out("[BorrowedTime] " + msg);
            if (p != null) GameManager.ShowTooltip(p, msg);
        }

        // ---------------------------------------------------------------- hooks

        /// <summary>
        /// Called (via Harmony prefix) for every GameEventManager.HandleAction. Swaps the permadeath
        /// sequences for the configured fallback while the player still has spare lives.
        /// Only acts on the machine that owns the player (EntityPlayerLocal), so it runs once.
        /// </summary>
        public static void OnGameEvent(ref string name, EntityPlayer requester)
        {
            if (name != DeathPermanent && name != RespawnPermanent) return;
            if (!(requester is EntityPlayerLocal local) || !PermadeathActive) return;

            if (name == DeathPermanent)
            {
                int lives = Get(local);
                if (lives > 0)
                {
                    Set(local, lives - 1);
                    SetPending(local, true);
                    name = DeathSequence(S.Fallback);
                    Tell(local, lives - 1 == 0
                        ? "You lost a life. That was your last spare - the next death is permanent."
                        : $"You lost a life. {lives - 1} spare {(lives - 1 == 1 ? "life" : "lives")} left.");
                }
                else
                {
                    SetPending(local, false);
                    Tell(local, "No spare lives left. Permadeath.");
                }
            }
            else // RespawnPermanent
            {
                if (Pending(local))
                {
                    SetPending(local, false);
                    name = RespawnSequence(S.Fallback);
                }
                else
                {
                    // A real permadeath just happened: the character was wiped, so start them
                    // over with a fresh set of lives. (Reseed instead of trusting the old cvar,
                    // in case the wipe left it at 0.)
                    local.Buffs.SetCustomVar(CVarInit, 0f);
                    EnsureInit(local);
                    SyncCounterBuff(local);
                    Tell(local, $"New character: {Get(local)} spare lives.");
                }
            }
        }

        /// <summary>
        /// Called (via Harmony postfix) when vanilla decides the local player survived a blood moon:
        /// World.WorldEventUpdateTime sets EntityPlayerLocal.BloodMoonParticipation at dusk,
        /// EntityPlayerLocal.OnEntityDeath clears it, and at dawn it calls
        /// QuestEventManager.BloodMoonSurvived() if it is still set.
        /// </summary>
        public static void OnBloodMoonSurvived()
        {
            var p = LocalPlayer;
            if (p == null || p.IsDead() || !PermadeathActive) return;
            if (!S.RefillOnBloodMoon && S.LivesPerBloodMoon <= 0) return;

            int before = Get(p);
            int overflow;
            if (S.RefillOnBloodMoon)
            {
                // Refill: back up to the target. Already full counts as one overflowed life.
                int target = Math.Min(S.RefillTarget, S.Cap);
                if (before < target) { Set(p, target); overflow = 0; }
                else overflow = 1;
            }
            else
            {
                Set(p, before + S.LivesPerBloodMoon);
                overflow = S.LivesPerBloodMoon - (Get(p) - before);
            }
            int after = Get(p);
            int gained = after - before;

            // Lives that didn't fit under MaxLives become skill points instead, so surviving
            // is always rewarded. Same as vanilla's quest reward / AddSkillPoints action:
            // Progression.SkillPoints += n on the owning client (RewardSkillPoints.GiveReward).
            int points = overflow > 0 ? overflow * S.SkillPointsAtMaxLives : 0;
            if (points > 0 && p.Progression != null) p.Progression.SkillPoints += points;

            string pts = $"+{points} skill point{(points == 1 ? "" : "s")}";
            string lives = $"{after} spare {(after == 1 ? "life" : "lives")}";
            if (gained > 0 && points > 0)
                Tell(p, $"You survived the blood moon! +{gained} ({lives}, now at max) and {pts}.");
            else if (gained > 0)
                Tell(p, $"You survived the blood moon! +{gained} ({lives}).");
            else if (points > 0)
                Tell(p, $"You survived the blood moon! Lives are already full ({lives}), so {pts} instead.");
            else
                Tell(p, $"You survived the blood moon! Lives are already full ({lives}).");
        }

        /// <summary>Make sure a freshly spawned local player has lives, so the count is right from the start.</summary>
        public static void OnPlayerSpawned(ref ModEvents.SPlayerSpawnedInWorldData data)
        {
            if (!data.IsLocalPlayer) return;
            var p = LocalPlayer;
            if (PermadeathActive) EnsureInit(p);
            SyncCounterBuff(p); // also removes it if the world isn't Permanent Death
        }

        /// <summary>After a (hot) boot mid-game, catch up the player who is already in the world.</summary>
        public static void OnCoreBooted()
        {
            var p = LocalPlayer;
            if (p == null) return;
            if (PermadeathActive) EnsureInit(p);
            SyncCounterBuff(p);
        }

        // ---------------------------------------------------------------- sequence names

        static string DeathSequence(FallbackPenalty p) => p switch
        {
            FallbackPenalty.None => "game_on_death_none",
            FallbackPenalty.XPOnly => "game_on_death_default",
            _ => "game_on_death_injured",
        };

        static string RespawnSequence(FallbackPenalty p) => p switch
        {
            FallbackPenalty.None => "game_on_respawn_none",
            FallbackPenalty.XPOnly => "game_on_respawn_default",
            _ => "game_on_respawn_injured",
        };
    }
}
