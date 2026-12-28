using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace WaypointTeleport
{
    public partial class Mod
    {
        float unlockConfirmUntil, unlockResultUntil;
        string unlockResult;

        string UnlockLabel() =>
            Time.unscaledTime < unlockConfirmUntil ? "Press again" :
            Time.unscaledTime < unlockResultUntil ? unlockResult : "Unlock";

        void UnlockAchievements()
        {
            
            if (Time.unscaledTime >= unlockConfirmUntil)
            {
                unlockConfirmUntil = Time.unscaledTime + 3f;
                return;
            }
            unlockConfirmUntil = 0f;
            try
            {
                int count = UnlockThroughSteam();
                unlockResult = count < 0 ? "No Steam" : count == 0 ? "None set" : $"Sent {count}";
                LoggerInstance.Msg($"Achievements: {unlockResult}");
            }
            catch (Exception e)
            {
                unlockResult = "Failed";
                LoggerInstance.Warning($"Unlock achievements failed: {e}");
            }
            unlockResultUntil = Time.unscaledTime + 4f;
        }

      
        int UnlockThroughSteam()
        {
            var stats = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("Steamworks.SteamUserStats")).FirstOrDefault(t => t != null);
            if (stats == null) return -1;
            const BindingFlags Static = BindingFlags.Public | BindingFlags.Static;
            int done = 0;

          
            var list = stats.GetProperty("Achievements", Static);
            if (list != null)
            {
                foreach (var achievement in (IEnumerable)list.GetValue(null))
                {
                    var trigger = achievement.GetType().GetMethod("Trigger", new[] { typeof(bool) });
                    if ((bool)trigger.Invoke(achievement, new object[] { true })) done++;
                }
                return done;
            }

           
            var total = stats.GetMethod("GetNumAchievements", Static);
            var nameOf = stats.GetMethod("GetAchievementName", Static);
            var set = stats.GetMethod("SetAchievement", Static);
            var store = stats.GetMethod("StoreStats", Static);
            if (total == null || nameOf == null || set == null || store == null) return -1;
            uint count = (uint)total.Invoke(null, null);
            for (uint i = 0; i < count; i++)
            {
                var name = (string)nameOf.Invoke(null, new object[] { i });
                if ((bool)set.Invoke(null, new object[] { name })) done++;
            }
            if (done > 0 && !(bool)store.Invoke(null, null))
                throw new InvalidOperationException("Steam did not accept StoreStats");
            return done;
        }
    }
}
