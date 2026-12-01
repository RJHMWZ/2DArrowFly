using System;
using System.Collections.Generic;
using UnityEngine;

namespace HueRelay
{
    /// <summary>The five company-standard custom events; SDK lifecycle events are separate.</summary>
    public sealed class HueTelemetry
    {
        public static event Action<string, Dictionary<string, object>> Observed;
        private string level;
        private bool active, resolved;

        public void BeginRound(string levelId)
        {
            if (active) return;
            level = levelId;
            active = true;
            resolved = false;
            Emit("round_start", "level", level);
        }

        public void Finish(bool won)
        {
            if (!active || resolved) return;
            resolved = true;
            Emit(won ? "round_pass" : "round_fail", "level", level);
        }

        public void Restart()
        {
            // Only a restart while playing, not retrying an already resolved result.
            if (active && !resolved) Emit("ingame_restart", "level", level);
            Leave();
        }

        public void Leave() { active = false; resolved = false; }
        public void Revive() { if (active && resolved) resolved = false; }
        public void RewardShown(string placement) { Emit("reward_shown", "ad_reward_type", placement); }

        private static void Emit(string name, string key, string value)
        {
            var data = new Dictionary<string, object> { { key, value } };
            try { Observed?.Invoke(name, new Dictionary<string, object>(data)); }
            catch (Exception error) { Debug.LogWarning("Analytics observer failed: " + error.Message); }
#if UNITY_EDITOR || UNITY_LUNA
            Debug.Log("[HueAnalytics] " + name + " " + Newtonsoft.Json.JsonConvert.SerializeObject(data));
#else
            // EventTracker/GravityTracker retain a persistent queue until initialization succeeds.
            IvySdk.Tracker.EventTracker.TrackEvent(name, data);
#endif
        }

        public void Flush()
        {
#if !UNITY_EDITOR && !UNITY_LUNA
            IvySdk.Tracker.EventTracker.Flush();
#endif
        }
        public void EndSession() { Flush(); Leave(); }
    }
}
