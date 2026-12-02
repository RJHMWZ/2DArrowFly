using System;
using UnityEngine;
using static HueRelay.HueEngine;

namespace HueRelay
{
    public sealed partial class HueGame
    {
        private const int RoundSaveVersion = 1;
        private string roundSaveKey;
        private bool IsResumeRound => LevelCount > 0 && LevelIndex == ResumeLevelIndex && Endless == CampaignCompleted;

        [Serializable]
        private sealed class RoundSave
        {
            public int version, levelIndex, seed, par, baseLimit, limit, taps, score, mask, chain;
            public bool endless, failed, choosingErase;
            public string boardHash;
            public LevelData endlessBoard;
            public int[] queued, undoOwners;
            public int undoSequence;
            public UndoStep[] undoSteps;
            public UndoLaunch[] undoLaunches;
        }

        private bool SaveRound()
        {
            if (roundSaveKey == null || P == null || !IsResumeRound || generating || Won || tut >= 0
                || (mainMenu && mainMenu.IsVisible)) return false;

            // Tool effects have already been paid for. Commit their final board
            // changes to the save even if Home interrupts the animation.
            int mask = Mask;
            if (IsErasing) mask &= ~(1 << erasingArrow);
            foreach (var arrow in returningArrows) mask |= 1 << arrow.arrow;

            var save = new RoundSave
            {
                version = RoundSaveVersion,
                levelIndex = LevelIndex,
                endless = Endless,
                boardHash = BoardHash(P.L),
                endlessBoard = Endless ? P.L : null,
                seed = seed,
                par = par,
                baseLimit = baseMoveLimit,
                limit = Limit,
                taps = Taps,
                score = Score,
                mask = mask,
                failed = Over,
                choosingErase = IsChoosingErase,
                chain = chainN,
                queued = q.ToArray(),
                undoSequence = undoSequence,
                undoOwners = undoOwners,
                undoSteps = undoSteps.ToArray(),
                undoLaunches = undoLaunches.ToArray()
            };
            // Inventory already has its own persistent balance, including menu rewards.
            try
            {
                PlayerPrefs.SetString(roundSaveKey, JsonUtility.ToJson(save));
                PlayerPrefs.Save();
            }
            catch (PlayerPrefsException error)
            {
                Debug.LogWarning("Unable to save the current round: " + error.Message, this);
            }
            return true;
        }

        private bool TryResumeRound()
        {
            if (!PlayerPrefs.HasKey(roundSaveKey)) return false;
            RoundSave save;
            try { save = JsonUtility.FromJson<RoundSave>(PlayerPrefs.GetString(roundSaveKey)); }
            catch (ArgumentException) { save = null; }
            var level = save != null && save.endless ? save.endlessBoard : levels[ResumeLevelIndex];
            if (!IsValidRoundSave(save, level))
            {
                ClearRoundSave();
                return false;
            }

            LevelIndex = save.levelIndex;
            Endless = save.endless;
            seed = save.seed;
            P = Prep(level);
            par = save.par;
            baseMoveLimit = save.baseLimit;
            ResetGame();
            Mask = save.mask;
            Score = save.score;
            ds = Score;
            Taps = save.taps;
            Limit = save.limit;
            IsChoosingErase = save.choosingErase;
            undoSequence = save.undoSequence;
            Array.Copy(save.undoOwners, undoOwners, undoOwners.Length);
            undoSteps.AddRange(save.undoSteps);
            undoLaunches.AddRange(save.undoLaunches);
            chainN = save.chain;
            foreach (int id in save.queued)
            {
                q.Enqueue(id);
                charged.Add(id);
            }
            busy = q.Count > 0;
            if (busy) nextChain = now + .4f;

            built = now - P.n * .026f - .31f;
            progress = progressFrom = progressTarget = (P.n - PC(Mask)) / (float)P.n;
            if (save.failed)
            {
                Over = sheetVisible = true;
                endAt = modalAt = now;
            }
            Render();
            return true;
        }

        private bool IsValidRoundSave(RoundSave save, LevelData level)
        {
            if (save == null || save.version != RoundSaveVersion || save.levelIndex != ResumeLevelIndex
                || save.endless != CampaignCompleted || (save.endless && !IsValidEndlessBoard(level))
                || save.boardHash != BoardHash(level)) return false;

            int arrows = level.a.Length;
            int full = (1 << arrows) - 1;
            if ((save.mask & ~full) != 0 || save.limit < save.baseLimit || save.baseLimit <= 0
                || save.taps < 0 || save.taps > save.limit || save.score < 0
                || save.chain < 0 || save.chain > arrows || save.undoSequence < 0
                || save.undoOwners?.Length != undoOwners.Length || save.undoSteps == null
                || save.undoSteps.Length > UndoCapacity || save.undoLaunches == null
                || save.undoLaunches.Length > arrows || save.queued == null
                || (save.failed && (save.mask == 0 || save.taps != save.limit || save.queued.Length != 0)))
                return false;

            int queued = 0;
            foreach (int id in save.queued)
            {
                if (id < 0 || id >= arrows || (save.mask & (1 << id)) == 0 || (queued & (1 << id)) != 0)
                    return false;
                queued |= 1 << id;
            }
            foreach (var launch in save.undoLaunches)
                if (launch.arrow < 0 || launch.arrow >= arrows || (save.mask & (1 << launch.arrow)) != 0)
                    return false;
            return true;
        }

        private static bool IsValidEndlessBoard(LevelData level)
        {
            if (level == null || level.w < 1 || level.w > 64 || level.h < 1 || level.h > 64
                || level.a == null || level.a.Length < 1 || level.a.Length > 30) return false;
            foreach (var arrow in level.a)
            {
                if (arrow?.cells == null || arrow.cells.Length < 2 || arrow.cells.Length > level.w * level.h
                    || (arrow.d != "u" && arrow.d != "d" && arrow.d != "l" && arrow.d != "r")) return false;
                foreach (var cell in arrow.cells)
                    if (cell == null || cell.x < 0 || cell.x >= level.w || cell.y < 0 || cell.y >= level.h) return false;
            }
            return true;
        }

        private static string BoardHash(LevelData level) => Hash128.Compute(JsonUtility.ToJson(level)).ToString();

        private void ClearRoundSave()
        {
            if (roundSaveKey == null || !PlayerPrefs.HasKey(roundSaveKey)) return;
            PlayerPrefs.DeleteKey(roundSaveKey);
            PlayerPrefs.Save();
        }
    }
}
