using System;
using UnityEngine;

namespace HueRelay
{
    public sealed partial class HueGame
    {
        public bool IsPaused { get; private set; }
        private HuePauseMenu pauseMenu;
        private float pauseStarted, pausedDuration;
        private int resumedFrame = -1;
        private float GameTime => Time.unscaledTime - pausedDuration;

        public void OpenPause()
        {
            if (!enabled || !root || P == null || generating || Over || Mask == 0 || IsPaused || refillOpen || adBreakActive
                || (mainMenu && mainMenu.IsVisible)) return;
            if (!pauseMenu) pauseMenu = sceneView.canvas.GetComponentInChildren<HuePauseMenu>(true);
            if (!pauseMenu || !pauseMenu.ResolveBindings()) return;
            pauseStarted = Time.unscaledTime;
            IsPaused = true;
            TrackGameEvent("pause_open");
            pauseMenu.Show(this);
            RunActionAd("game_pause", () => { });
        }

        public void ResumePause()
        {
            if (!IsPaused || adBreakActive || (mainMenu && mainMenu.IsPauseSettingsOpen)) return;
            pausedDuration += Time.unscaledTime - pauseStarted;
            IsPaused = false;
            TrackGameEvent("pause_close", "pause_sec", Math.Round(Time.unscaledTime - pauseStarted, 2));
            resumedFrame = Time.frameCount;
            if (pauseMenu) pauseMenu.Hide();
        }

        public void RetryFromPause()
        {
            if (!IsPaused || adBreakActive || (mainMenu && mainMenu.IsPauseSettingsOpen)) return;
            ResumePause();
            if (tut >= 0) EndTutorial();
            Retry();
        }

        public void OpenSettingsFromPause()
        {
            if (!IsPaused || adBreakActive) return;
            if (!mainMenu) mainMenu = FindObjectOfType<HueMainMenu>(true);
            if (!mainMenu) return;
            mainMenu.gameObject.SetActive(true);
            mainMenu.OpenSettingsFromPause();
        }
    }
}
