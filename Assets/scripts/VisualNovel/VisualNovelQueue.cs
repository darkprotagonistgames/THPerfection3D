using System;
using System.Collections.Generic;
using THPerfection.Progress;

namespace THPerfection.VisualNovel
{
    /// <summary>One scene waiting to play or playing.</summary>
    public sealed class VisualNovelRequest
    {
        public string SceneId;
        public VisualNovelTrigger Trigger;
        public VisualNovelRepeat Repeat;

        /// <summary>Editor previews do not count as the player having read the scene.</summary>
        public bool IsPreview;

        /// <summary>Null in tests; the queue only looks at ids.</summary>
        public VisualNovelScene Scene;

        /// <summary>Lower plays first.</summary>
        public int Rank => Trigger switch
        {
            VisualNovelTrigger.PlayerDeath => 0,
            VisualNovelTrigger.Victory => 1,
            _ => 2,
        };

        /// <summary>Death and victory drop ordinary scenes that are still waiting.</summary>
        public bool EndsRun => Rank < 2;
    }

    /// <summary>
    /// Order and repeat rules for scenes: death, then victory, then the rest in the order they triggered.
    /// Plain C# so it can be unit tested without a Unity scene.
    /// </summary>
    public sealed class VisualNovelQueue
    {
        readonly Func<PlayerProgress> _progress;
        readonly List<VisualNovelRequest> _waiting = new();
        readonly HashSet<string> _finishedThisRun = new();

        public VisualNovelQueue(Func<PlayerProgress> progress) => _progress = progress;

        public VisualNovelRequest Current { get; private set; }
        public int WaitingCount => _waiting.Count;
        public bool IsEmpty => Current == null && _waiting.Count == 0;

        /// <summary>False when the repeat rule is used up or the scene is already playing or waiting.</summary>
        public bool CanPlay(string sceneId, VisualNovelRepeat repeat)
        {
            if (Current != null && Current.SceneId == sceneId)
                return false;
            if (_waiting.Exists(r => r.SceneId == sceneId))
                return false;

            return repeat switch
            {
                VisualNovelRepeat.OncePerRun => !_finishedThisRun.Contains(sceneId),
                VisualNovelRepeat.OnceEver => !_progress().Has(PlayerProgress.ScenesFinished, sceneId),
                _ => true,
            };
        }

        public bool Enqueue(VisualNovelRequest request)
        {
            if (!CanPlay(request.SceneId, request.Repeat))
                return false;

            if (request.EndsRun)
                _waiting.RemoveAll(r => !r.EndsRun);
            else if ((Current != null && Current.EndsRun) || _waiting.Exists(r => r.EndsRun))
                return false;

            int index = _waiting.FindIndex(r => r.Rank > request.Rank);
            _waiting.Insert(index < 0 ? _waiting.Count : index, request);
            return true;
        }

        /// <summary>Makes the next waiting scene current. Null while one is playing or none wait.</summary>
        public VisualNovelRequest StartNext()
        {
            if (Current != null || _waiting.Count == 0)
                return null;

            Current = _waiting[0];
            _waiting.RemoveAt(0);
            return Current;
        }

        /// <summary>The player read the current scene to the end.</summary>
        public void FinishCurrent()
        {
            if (Current == null)
                return;

            if (!Current.IsPreview)
            {
                _finishedThisRun.Add(Current.SceneId);
                _progress().Add(PlayerProgress.ScenesFinished, Current.SceneId);
            }

            Current = null;
        }

        /// <summary>Closes the current scene without counting it as read.</summary>
        public void AbandonCurrent() => Current = null;

        /// <summary>A run started or was cleared: drop everything and forget the once-per-run list.</summary>
        public void ResetRun()
        {
            Current = null;
            _waiting.Clear();
            _finishedThisRun.Clear();
        }
    }
}
