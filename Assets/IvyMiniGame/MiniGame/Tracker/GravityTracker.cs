#if IVY_SDK_WX || IVY_SDK_DY || IVY_SDK_TT
using System;
using System.Collections;
using System.Collections.Generic;
using GravityEngine;
using GravitySDK.PC.Constant;
using IvySdk.Utils;
using Newtonsoft.Json;
using UnityEngine;

namespace IvySdk.Attribute
{
    public class GravityTracker
    {
        [Serializable]
        private sealed class PendingEvent
        {
            public string name;
            public Dictionary<string, object> properties;
            public DateTime utc;
        }

        private readonly string storageKey;
        private readonly Queue<PendingEvent> pending = new Queue<PendingEvent>();
        private bool ready, started, workerRunning, loginReported;
        private int generation;
        private string openId;
        private IvySDKConfig.PlatformConfig config;
        public bool IsReady => ready;
        public int PendingCount => pending.Count;

        public GravityTracker(string queueKey = "ivy_gravity_pending_v1")
        {
            storageKey = queueKey;
            try
            {
                var saved = JsonConvert.DeserializeObject<List<PendingEvent>>(PlayerPrefs.GetString(storageKey, "[]"));
                if (saved != null)
                    foreach (var item in saved)
                        if (item != null && !string.IsNullOrEmpty(item.name) && pending.Count < 512) pending.Enqueue(item);
            }
            catch { Debug.LogWarning("[Gravity] Pending event cache could not be read."); }
        }

        public void InitWithOpenId(string id, IvySDKConfig.PlatformConfig platformConfig)
        {
            if (ready || workerRunning) return;
            if (platformConfig == null || string.IsNullOrEmpty(platformConfig.gravityAccessToken) || string.IsNullOrEmpty(id))
            {
                Debug.LogError("[Gravity] Initialization requires an Access Token and platform OpenID.");
                return;
            }
            openId = id;
            config = platformConfig;
#if !UNITY_EDITOR && !UNITY_LUNA
            workerRunning = true;
            HttpUtil.I.StartCoroutine(InitializeAndDrain());
#endif
        }

        private IEnumerator InitializeAndDrain()
        {
            float delay = 2;
            while (!ready)
            {
                int attempt = ++generation;
                bool finished = false;
                try
                {
                    if (!started)
                    {
                        var token = new GravityEngineAPI.Token(config.gravityAccessToken, openId, config.channel);
                        token.foregroundSessionThreshold = 10;
                        token.mode = GravityEngineAPI.SDKRunMode.NORMAL;
#if IVY_SDK_TT
                        token.isChina = false;
#endif
                        GravityEngineAPI.StartGravityEngine(token);
                        GravityEngineAPI.EnableAutoTrack(AUTO_TRACK_EVENTS.MINI_GAME_ALL);
                        started = true;
                    }
                    int version;
                    if (!int.TryParse(config.versionCode, out version)) version = 1;
                    GravityEngineAPI.Initialize(openId, openId, version, openId, false,
                        new InitializeCallback(() =>
                        {
                            if (attempt != generation) return;
                            ready = true;
                            finished = true;
                            Debug.Log("[Gravity] Initialization succeeded; draining pending events.");
                        }, () =>
                        {
                            if (attempt != generation) return;
                            finished = true;
                            Debug.LogWarning("[Gravity] Initialization failed; events retained for retry.");
                        }));
                }
                catch { finished = true; Debug.LogWarning("[Gravity] Initialization deferred; events retained."); }
                float deadline = Time.realtimeSinceStartup + 35;
                while (!finished && Time.realtimeSinceStartup < deadline) yield return null;
                if (!ready)
                {
                    generation++; // Ignore late responses from a timed-out request.
                    yield return new WaitForSecondsRealtime(delay);
                    delay = Mathf.Min(delay * 2, 30);
                }
            }
            ReportRegister();
            while (true)
            {
                Drain();
                yield return new WaitForSecondsRealtime(5);
            }
        }

        private sealed class InitializeCallback : IInitializeCallback
        {
            private readonly Action success, failure;
            public InitializeCallback(Action success, Action failure) { this.success = success; this.failure = failure; }
            public void onSuccess(Dictionary<string, object> responseJson) { success(); }
            public void onFailed(string errorMsg) { failure(); }
        }

        public void Login(string id) { if (ready) GravityEngineAPI.Login(id); }

        public void ReportRegister()
        {
            if (!ready || loginReported) return;
            string key = "ivy_gravity_registered_v1_" + openId;
            if (PlayerPrefs.GetInt(key, 0) == 0)
            {
                GravityEngineAPI.TrackMPRegister();
                PlayerPrefs.SetInt(key, 1);
                PlayerPrefs.Save();
            }
            GravityEngineAPI.TrackMPLogin();
            loginReported = true;
        }

        public void ReportPayment(int amount, string type, string orderId, string reason, string method)
        {
            if (ready) GravityEngineAPI.TrackPayEvent(amount, type, orderId, reason, method);
        }

        public void ReportAdShow(string union, string placement, string source, string type, string adn, float ecpm)
        {
            if (ready) GravityEngineAPI.TrackMiniGameAdShowEvent(union, placement);
        }

        public void Report(string eventKey, Dictionary<string, object> paramMap)
        {
            var properties = paramMap == null ? new Dictionary<string, object>() : new Dictionary<string, object>(paramMap);
            if (!properties.ContainsKey("event_id")) properties["event_id"] = Guid.NewGuid().ToString("N");
            if (!properties.ContainsKey("timestamp_utc")) properties["timestamp_utc"] = DateTime.UtcNow.ToString("o");
            if (pending.Count >= 512)
            {
                pending.Dequeue();
                Debug.LogWarning("[Gravity] Pending queue full; oldest event removed.");
            }
            DateTime occurred = DateTime.UtcNow;
            if (properties.TryGetValue("timestamp_utc", out var timestamp)
                && DateTime.TryParse(Convert.ToString(timestamp), null, System.Globalization.DateTimeStyles.RoundtripKind, out var parsed))
                occurred = parsed.ToUniversalTime();
            pending.Enqueue(new PendingEvent { name = eventKey, properties = properties, utc = occurred });
            Save();
            if (ready) Drain();
        }

        private void Save()
        {
            try
            {
                PlayerPrefs.SetString(storageKey, JsonConvert.SerializeObject(pending));
                PlayerPrefs.Save();
            }
            catch { Debug.LogWarning("[Gravity] Local storage unavailable; events remain in memory."); }
        }

        private void Drain()
        {
            if (!ready) return;
            try
            {
                while (pending.Count > 0)
                {
                    var item = pending.Peek();
                    GravityEngineAPI.Track(item.name, item.properties, item.utc, TimeZoneInfo.Utc);
                    pending.Dequeue();
                    Save(); // SDK owns its event cache after handoff.
                }
                GravityEngineAPI.Flush();
            }
            catch { Debug.LogWarning("[Gravity] Event handoff deferred; pending events retained."); }
        }

        public void Flush() { if (ready) Drain(); else Save(); }
    }
}
#endif
