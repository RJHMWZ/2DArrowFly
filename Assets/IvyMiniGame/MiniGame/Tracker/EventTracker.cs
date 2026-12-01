using System;
using System.Collections.Generic;
using UnityEngine;


namespace IvySdk.Tracker
{
    internal interface TrackInterface
    {
        void Init();
        void report(string eventKey, Dictionary<string, object> paramMap);
    }

    public static class EventTracker
    {

        private static Action<string, Dictionary<string, object>> tracker;
        private static Action trackerInit;

        private static Dictionary<string, object> user_property = new Dictionary<string, object>();

#if IVY_SDK_WX || IVY_SDK_DY || IVY_SDK_TT
        private static Attribute.GravityTracker gravity_tracker;
#endif

        private static bool initialized;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetRuntime()
        {
            tracker = null;
            trackerInit = null;
            user_property.Clear();
            initialized = false;
#if IVY_SDK_WX || IVY_SDK_DY || IVY_SDK_TT
            gravity_tracker = null;
#endif
        }

        static void OnRuntimeInit()
        {
            if (initialized) return;
            initialized = true;
#if IVY_SDK_DY
            var byteInstance = new ByteTracker();
            tracker += byteInstance.report;
            trackerInit += byteInstance.Init;
#elif IVY_SDK_WX
            var wechatInstance = new WeChatTrack();
            tracker += wechatInstance.report;
            trackerInit += wechatInstance.Init;

#elif  IVY_SDK_TT
            var tiktokInstance = new TiktokTracker();
            tracker += tiktokInstance.report;
            trackerInit += tiktokInstance.Init;
#endif

            var ivy_tracker = new IvyTracker();
            tracker += ivy_tracker.report;
            trackerInit += ivy_tracker.Init;

        }

        internal static void InitTrack()
        {
            OnRuntimeInit();
            trackerInit?.Invoke();
        }

        public static void AddUserProperty(string key, object value)
        {
            try
            {
                user_property[key] = value;
            }catch{ }
        }

        public static void RemoveUserProperty(string key)
        {
            try
            {
                user_property.Remove(key);
            }
            catch { }
        }

        public static void TrackEvent(string eventKey, Dictionary<string, object> paramMap)
        {
            if (!TryGetCompanyParameters(eventKey, paramMap, out var merged)) return;
#if IVY_SDK_WX || IVY_SDK_DY || IVY_SDK_TT
#if !UNITY_EDITOR && !UNITY_LUNA
            if (gravity_tracker == null) gravity_tracker = new Attribute.GravityTracker();
            gravity_tracker.Report(eventKey, merged);
#endif
#endif
            // One destination failing must not block another or duplicate its event.
            if (tracker != null)
                foreach (Action<string, Dictionary<string, object>> destination in tracker.GetInvocationList())
                    try { destination(eventKey, new Dictionary<string, object>(merged)); }
                    catch { Debug.LogWarning("[Analytics] A secondary destination failed; Gravity event is retained."); }
        }

        public static bool TryGetCompanyParameters(string name, Dictionary<string, object> source,
            out Dictionary<string, object> parameters)
        {
            parameters = null;
            string key;
            switch (name)
            {
                case "round_start": case "round_fail": case "round_pass": case "ingame_restart": key = "level"; break;
                case "reward_shown": key = "ad_reward_type"; break;
                default: return false;
            }
            if (source == null || !source.TryGetValue(key, out var raw) || !(raw is string value)
                || string.IsNullOrWhiteSpace(value)) return false;
            parameters = new Dictionary<string, object> { { key, value } };
            return true;
        }

        public static void Flush()
        {
#if IVY_SDK_WX || IVY_SDK_DY || IVY_SDK_TT
            gravity_tracker?.Flush();
#endif
        }

        public static void TrackEvent(string eventKey, string paramContent)
        {
            var ss = paramContent.Split(",");
            var dict = new Dictionary<string, object>();
            if (ss != null && ss.Length > 0)
            {
                for (int i = 0; i < ss.Length - 1; i += 2)
                {
                    var key = ss[i];
                    var value = ss[i + 1];
                    if (!string.IsNullOrEmpty(key))
                    {
                        dict[key] = value;
                    }
                }
            }
            TrackEvent(eventKey, dict);
        }

        public static void InitGravityWithOpenId(string openId, IvySDKConfig.PlatformConfig platformConfig)
        {
#if IVY_SDK_WX || IVY_SDK_DY || IVY_SDK_TT
            if (gravity_tracker == null)
            {
                gravity_tracker = new Attribute.GravityTracker();
            }
            gravity_tracker.InitWithOpenId(openId, platformConfig);
#endif
        }

        public static void ReportRegister()
        {
#if IVY_SDK_WX || IVY_SDK_DY || IVY_SDK_TT
            gravity_tracker?.ReportRegister();
#endif
        }

        public static void ReportPayment(int payAmount, string payType, string orderId, string payReason, string payMethod)
        {
#if IVY_SDK_WX || IVY_SDK_DY || IVY_SDK_TT
            gravity_tracker?.ReportPayment(payAmount, payType, orderId, payReason, payMethod);
#endif
#if IVY_SDK_WX
            Event.ADQDataTrack.Instance.TrackPurchase(payAmount);
            Event.OceanDataTrack.Instance.Event(Event.OceanEventType.ActivePay, payAmount);
#endif
        }



    }
}
