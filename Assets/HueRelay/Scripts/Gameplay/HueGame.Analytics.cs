using UnityEngine;

namespace HueRelay
{
    public sealed partial class HueGame
    {
        private HueTelemetry telemetry;
        private bool analyticsPaused, analyticsHostVisible = true;
        private string AnalyticsLevelId => Endless ? "level_endless_" + seed : "level_" + (LevelIndex + 1);

        private void TickTelemetry()
        {
            if (telemetry == null || P == null) return;
            bool playing = tut < 0 && !Over && !generating && !(mainMenu && mainMenu.IsVisible);
            if (playing) telemetry.BeginRound(AnalyticsLevelId);
        }

        public void TrackRewardVideoTriggered(string placement) { telemetry?.RewardShown(placement); }
        private void RefreshTelemetryVisibility() { telemetry?.Flush(); ResetIdleMoveGuide(); }
        public void TelemetryHostVisibility(bool visible)
        {
            analyticsHostVisible = visible;
            if (!visible) SaveRound();
            RefreshTelemetryVisibility();
        }

        private void OnApplicationQuit()
        {
            SaveRound();
            telemetry?.EndSession();
        }
    }
}
