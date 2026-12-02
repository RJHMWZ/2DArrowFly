using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HueRelay.Editor
{
    [InitializeOnLoad]
    public static class HueFeatureChecks
    {
        private const string BatchKey = "HueFeatureChecks.pending";
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static double entered;
        static HueFeatureChecks()
        {
            if (SessionState.GetBool(BatchKey, false)) EditorApplication.update += BatchTick;
        }
        private static void Require(bool value, string message) { if (!value) throw new Exception(message); }
        public static void BatchRun()
        {
            PlayerSettings.companyName = "HueRelayValidation";
            PlayerSettings.productName = "FeatureChecks";
            EditorSceneManager.OpenScene(HueMiniGameTools.ScenePath);
            SessionState.SetBool(BatchKey, true);
            EditorApplication.update -= BatchTick;
            EditorApplication.update += BatchTick;
            EditorApplication.EnterPlaymode();
        }
        private static void BatchTick()
        {
            if (!EditorApplication.isPlaying) return;
            if (entered == 0) entered = EditorApplication.timeSinceStartup;
            if (EditorApplication.timeSinceStartup - entered < 1) return;
            EditorApplication.update -= BatchTick;
            SessionState.SetBool(BatchKey, false);
            try { Run(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
        [MenuItem("Tools/Hue Relay/Debug/Check new gameplay and analytics")]
        public static void Run()
        {
            if (!Application.isPlaying) throw new InvalidOperationException("Run in Play mode.");
            HueAdChecks.PolicyChecks();
            HueAdChecks.RuntimeChecks();
            HueUndoChecks.Run();
            HuePanelEntranceChecks.Run();
            MoveCountFeedbackChecks();
            var game = UnityEngine.Object.FindObjectOfType<HueGame>();
            var view = UnityEngine.Object.FindObjectOfType<HueView>();
            Require(game.PowerUpSettings.initialHints == 0 && game.PowerUpSettings.initialErasers == 0
                && game.PowerUpSettings.initialExtraMoves == 0 && game.PowerUpSettings.rewardedAmount == 1,
                "Production power-up configuration is incorrect.");
            var tick = typeof(HueGame).GetMethod("TickIdleMoveGuide", Private);
            var guide = typeof(HueGame).GetField("idleMoveGuide", Private);
            var originalScale = view.extraMovesButton.transform.localScale;
            var originalRotation = view.extraMovesButton.transform.localRotation;
            var moveRect = (RectTransform)view.extraMovesButton.transform;
            Require(moveRect.pivot == new Vector2(.5f, .5f), "Move button must rotate around its center.");
            Vector3 originalCenter = moveRect.TransformPoint(moveRect.rect.center);
            var hapticCycle = typeof(HueGame).GetField("moveGuideHapticCycle", Private);
            for (int i = 0; i < 19; i++) tick.Invoke(game, new object[] { true, false, .25f });
            Require(!(bool)guide.GetValue(game), "Guide started before five seconds.");
            tick.Invoke(game, new object[] { true, false, .25f });
            tick.Invoke(game, new object[] { true, false, .25f });
            Require((bool)guide.GetValue(game) && view.extraMovesButton.transform.localScale.x > originalScale.x,
                "Move guide did not animate after five seconds.");
            Require(Vector3.Distance(originalCenter, moveRect.TransformPoint(moveRect.rect.center)) < .001f,
                "Move animation displaced its center.");
            Require((int)hapticCycle.GetValue(game) == 0, "First shake did not schedule its haptic pulse.");
            var feedback = view.extraMovesButton.GetComponent<HueButtonFeedback>();
            if (feedback)
            {
                var animatedScale = moveRect.localScale;
                typeof(HueButtonFeedback).GetMethod("Update", Private).Invoke(feedback, null);
                Require(moveRect.localScale == animatedScale, "Press feedback overwrote the idle animation.");
            }
            tick.Invoke(game, new object[] { true, false, 1.6f });
            Require((int)hapticCycle.GetValue(game) == 1, "Repeated shake did not schedule its next haptic pulse.");
            tick.Invoke(game, new object[] { true, true, .01f });
            Require(!(bool)guide.GetValue(game) && view.extraMovesButton.transform.localScale == originalScale
                && view.extraMovesButton.transform.localRotation == originalRotation, "Input did not restore the button.");
            Require((int)hapticCycle.GetValue(game) == -1 && (!feedback || !feedback.ExternalAnimation),
                "Input did not release idle haptics/press feedback.");
            for (int i = 0; i < 30; i++) tick.Invoke(game, new object[] { false, false, .25f });
            Require(!(bool)guide.GetValue(game), "Unavailable gameplay accumulated idle time.");
            AnalyticsChecks();
            Directory.CreateDirectory("Logs/Features");
            File.WriteAllText("Logs/Features/checks.txt", "PASS: ad pacing and runtime integration; one-item rewards; step-by-step move feedback; rewarded-only formats; every-win videos from level 3 without rewards or time cooldown; sequential path-return undo and overlapping-chain accounting; no automatic failure-panel ad; per-click Settings/Pause/failure Retry/Home video continuations; rewarded revive and victory delay; idle guide threshold/input restoration; company-standard analytics (five events), string levels, round deduplication/revive/restart semantics, exact parameter schema; reward_shown video trigger placement/deduplication and no-fill/show-exception exclusion.\n");
        }
        private static void MoveCountFeedbackChecks()
        {
            var game = UnityEngine.Object.FindObjectOfType<HueGame>();
            var view = UnityEngine.Object.FindObjectOfType<HueView>();
            var inventory = typeof(HueGame).GetField("inventory", Private);
            var original = inventory.GetValue(game);
            const string key = "cc_move_count_feedback_checks";
            bool had = PlayerPrefs.HasKey(key); string saved = PlayerPrefs.GetString(key, "");
            var now = typeof(HueGame).GetField("now", Private);
            var render = typeof(HueGame).GetMethod("Render", Private);
            try
            {
                PlayerPrefs.SetString(key, "{\"version\":1,\"hints\":0,\"erasers\":0,\"extraMoves\":3}");
                inventory.SetValue(game, new HuePowerUpInventory(game.PowerUpSettings, key));
                game.StartLevel(3);
                float start = (float)now.GetValue(game);
                int initial = game.Limit;
                game.AddMoves();
                Require(game.Limit == initial + 3 && view.moves.text == "Left " + initial,
                    "Move tool must immediately grant its budget while starting the displayed count at the previous value.");
                for (int step = 1; step <= 3; step++)
                {
                    now.SetValue(game, start + step * .16f + .01f); render.Invoke(game, null);
                    Require(view.moves.text == "Left " + (initial + step), "Move count skipped its +" + step + " step.");
                }
                now.SetValue(game, start + .7f); render.Invoke(game, null);
                Require(Mathf.Abs(view.moves.rectTransform.localScale.x - 1) < .001f, "Move count pulse did not settle.");
                game.AddMoves(); game.AddMoves();
                Require(game.Limit == initial + 9 && game.ExtraMovesRemaining == 0, "Repeated tool uses lost or duplicated steps.");
                game.Retry();
                now.SetValue(game, start + 3); render.Invoke(game, null);
                Require(game.Limit == initial && view.moves.text == "Left " + initial, "Retry retained a previous count animation.");
            }
            finally
            {
                game.ResetGame(); inventory.SetValue(game, original);
                if (had) PlayerPrefs.SetString(key, saved); else PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
            }
        }

        // Offline checks: no platform login and no production analytics requests.
        public static void BatchAnalyticsValidation()
        {
            PlayerSettings.companyName = "HueRelayValidation";
            PlayerSettings.productName = "AnalyticsChecks";
            try
            {
                AnalyticsChecks();
#if IVY_SDK_TT
                string key = "ivy_gravity_validation_" + Guid.NewGuid().ToString("N");
                try
                {
                    var queue = new IvySdk.Attribute.GravityTracker(key);
                    var fields = new Dictionary<string, object> { { "level", "level_3" }, { "old_extra_property", 1 } };
                    queue.Report("round_fail", fields);
                    fields["level"] = "level_99";
                    queue.Report("reward_shown", new Dictionary<string, object> { { "ad_reward_type", "undo" } });
                    queue.Report("session_background", null);
                    Require(!queue.IsReady && queue.PendingCount == 2, "Pre-login events must wait for initialization.");
                    var restored = new IvySdk.Attribute.GravityTracker(key);
                    Require(restored.PendingCount == 2, "Pending events did not survive restart.");
                    var saved = Newtonsoft.Json.Linq.JArray.Parse(PlayerPrefs.GetString(key));
                    Require((string)saved[0]["properties"]["level"] == "level_3", "Queued properties changed after collection.");
                    Require(((Newtonsoft.Json.Linq.JObject)saved[0]["properties"]).Count == 1, "Nonstandard property was queued.");
                    Require(saved.All(e => e["utc"] != null), "Missing internal queued event time.");
                    saved.Add(Newtonsoft.Json.Linq.JObject.Parse("{\"name\":\"level_end\",\"properties\":{\"level\":3}}"));
                    PlayerPrefs.SetString(key, saved.ToString());
                    Require(new IvySdk.Attribute.GravityTracker(key).PendingCount == 2, "Legacy event was restored.");
                }
                finally { PlayerPrefs.DeleteKey(key); PlayerPrefs.Save(); }
                var trackerType = typeof(IvySdk.Tracker.EventTracker);
                var sinkField = trackerType.GetField("tracker", BindingFlags.Static | BindingFlags.NonPublic);
                var original = sinkField.GetValue(null);
                int received = 0;
                Action<string, Dictionary<string, object>> failing = (_, __) => { throw new Exception("Expected test failure"); };
                Action<string, Dictionary<string, object>> succeeding = (_, fields) => { received++; Require(!fields.ContainsKey("mutated"), "Sinks share mutable data."); };
                Action<string, Dictionary<string, object>> mutating = (_, fields) => { fields["mutated"] = true; };
                try
                {
                    sinkField.SetValue(null, failing + mutating + succeeding);
                    IvySdk.Tracker.EventTracker.TrackEvent("round_start", new Dictionary<string, object> { { "level", "level_1" } });
                    Require(received == 1, "Failing secondary sink blocked the next destination.");
                }
                finally { sinkField.SetValue(null, original); }
                var parser = typeof(GravitySDK.PC.GravityTurbo.GravityHelper).GetMethod("GetInitializeResponseError",
                    BindingFlags.Static | BindingFlags.NonPublic);
                Require(parser != null, "Initialization response diagnostics missing.");
                object[] successArgs = { 200L, "{\"code\":0,\"data\":{}}", null };
                Require(parser.Invoke(null, successArgs) == null && successArgs[2] != null, "Successful response was rejected.");
                object[] unauthorizedArgs = { 200L, "{\"code\":2001,\"msg\":\"application not authorized\"}", null };
                Require(((string)parser.Invoke(null, unauthorizedArgs)).Contains("code=2001"), "Authorization error code was lost.");
                object[] networkArgs = { 0L, "", null };
                Require(((string)parser.Invoke(null, networkArgs)).Contains("http=0"), "Transport failure has no diagnostic.");
                object[] invalidArgs = { 502L, "<html>gateway error</html>", null };
                Require(parser.Invoke(null, invalidArgs) != null, "Non-JSON response should fail without throwing.");
                string diagnosticKey = "ivy_gravity_diagnostic_validation_" + Guid.NewGuid().ToString("N");
                try
                {
                    var diagnosticTracker = new IvySdk.Attribute.GravityTracker(diagnosticKey);
                    diagnosticTracker.InitWithOpenId("private_test_user", new IvySDKConfig.PlatformConfig { gravityAccessToken = "private_test_token" });
                    var sanitize = diagnosticTracker.GetType().GetMethod("SafeDiagnostic", BindingFlags.Instance | BindingFlags.NonPublic);
                    string safe = (string)sanitize.Invoke(diagnosticTracker, new object[] { "http=200; code=2001; access_token=private_test_token&client_id=private_test_user" });
                    Require(safe.Contains("code=2001") && !safe.Contains("private_test_token") && !safe.Contains("private_test_user"),
                        "Diagnostics leaked credentials or removed the business code.");
                }
                finally { PlayerPrefs.DeleteKey(diagnosticKey); PlayerPrefs.Save(); }
                var config = Resources.Load<IvySDKConfig>("IvySDKConfig");
                Require(config != null && config.tt.enable && !string.IsNullOrEmpty(config.tt.gravityAccessToken), "Missing active TikTok Gravity config.");
                Require(config.tt.gravityAccessToken == GravityEngineAutoConfig.accessToken && !GravityEngineAutoConfig.isChina,
                    "Gravity runtime/auto config do not match.");
#endif
                Directory.CreateDirectory("Logs/MiniGameValidation");
                File.WriteAllText("Logs/MiniGameValidation/analytics.txt",
                    "PASS: five company events only; string level IDs; restart/next-level/revive semantics; one event per round result; exact property schema; persistent pre-login queue; legacy events excluded; independent destinations; correct TikTok config; HTTP/business diagnostics and credential redaction. Offline only; no server delivery claim.");
                EditorApplication.Exit(0);
            }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        private static void AnalyticsChecks()
        {
            var events = new List<KeyValuePair<string, Dictionary<string, object>>>();
            Action<string, Dictionary<string, object>> observer = (name, fields) =>
                events.Add(new KeyValuePair<string, Dictionary<string, object>>(name, fields));
            HueTelemetry.Observed += observer;
            try
            {
                var telemetry = new HueTelemetry();
                Require(events.Count == 0, "Startup emitted an obsolete session event.");
                telemetry.BeginRound("level_10"); telemetry.BeginRound("level_10");
                telemetry.Finish(false); telemetry.Finish(false);
                telemetry.Revive(); telemetry.Finish(true); telemetry.Finish(true);
                telemetry.Restart(); // A resolved result is not an in-game restart.
                telemetry.BeginRound("level_10"); telemetry.Restart(); telemetry.Restart();
                telemetry.BeginRound("level_11"); telemetry.Leave(); // Next level/home is not restart.
                foreach (var placement in new[] { "undo", "eraser", "extra_moves", "revive", "result_win", "pause_retry" })
                    telemetry.RewardShown(placement);
                telemetry.Flush(); telemetry.EndSession();
                Require(events.Count(e => e.Key == "round_start") == 3, "Round starts duplicated or lost.");
                Require(events.Count(e => e.Key == "round_fail") == 1 && events.Count(e => e.Key == "round_pass") == 1,
                    "Round result/revive semantics incorrect.");
                Require(events.Count(e => e.Key == "ingame_restart") == 1, "Restart counted on result retry/home/navigation.");
                Require(events.Count(e => e.Key == "reward_shown") == 6, "Video triggers not recorded individually.");
                foreach (var item in events)
                {
                    Require(IvySdk.Tracker.EventTracker.TryGetCompanyParameters(item.Key, item.Value, out var validated), "Invalid event emitted.");
                    Require(item.Value.Count == 1 && item.Value.Values.All(value => value is string), "Company property schema violated.");
                }
                Require(events.Where(e => e.Key != "reward_shown").All(e => ((string)e.Value["level"]).StartsWith("level_")),
                    "Level ID must be a string with the level_ prefix.");
                Require(!IvySdk.Tracker.EventTracker.TryGetCompanyParameters("level_start", new Dictionary<string, object> { { "level", 10 } }, out _),
                    "Obsolete event was accepted.");
                Require(!IvySdk.Tracker.EventTracker.TryGetCompanyParameters("round_start", new Dictionary<string, object> { { "level", 10 } }, out _),
                    "Numeric level was accepted.");
            }
            finally { HueTelemetry.Observed -= observer; }
        }
    }
}
