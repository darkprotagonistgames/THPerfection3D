using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using THPerfection.Progress;
using UnityEngine;
using UnityEngine.TestTools;

namespace THPerfection.VisualNovel.Tests
{
    sealed class MemoryStorage : IProgressStorage
    {
        public string Text;
        public string Read() => Text;
        public void Write(string text) => Text = text;
        public void Clear() => Text = null;
        public void SetAsideDamaged() { }
    }

    public sealed class VisualNovelQueueTests
    {
        PlayerProgress _progress;
        VisualNovelQueue _queue;

        [SetUp]
        public void SetUp()
        {
            _progress = new PlayerProgress(new MemoryStorage());
            _queue = new VisualNovelQueue(() => _progress);
        }

        static VisualNovelRequest Request(
            string id,
            VisualNovelTrigger trigger = VisualNovelTrigger.Custom,
            VisualNovelRepeat repeat = VisualNovelRepeat.EveryTime,
            bool preview = false) =>
            new() { SceneId = id, Trigger = trigger, Repeat = repeat, IsPreview = preview };

        void PlayThrough(VisualNovelRequest request)
        {
            Assert.IsTrue(_queue.Enqueue(request));
            Assert.AreSame(request, _queue.StartNext());
            _queue.FinishCurrent();
        }

        [Test]
        public void OrdinaryScenes_PlayInTriggerOrder()
        {
            _queue.Enqueue(Request("a"));
            _queue.Enqueue(Request("b"));

            Assert.AreEqual("a", _queue.StartNext().SceneId);
            Assert.IsNull(_queue.StartNext(), "one at a time");
            _queue.FinishCurrent();
            Assert.AreEqual("b", _queue.StartNext().SceneId);
        }

        [Test]
        public void Death_GoesBeforeVictory_AndDropsWaitingScenes()
        {
            _queue.Enqueue(Request("room", VisualNovelTrigger.RoomEntered));
            _queue.Enqueue(Request("win", VisualNovelTrigger.Victory));
            _queue.Enqueue(Request("death", VisualNovelTrigger.PlayerDeath));

            Assert.AreEqual(2, _queue.WaitingCount);
            Assert.AreEqual("death", _queue.StartNext().SceneId);
            _queue.FinishCurrent();
            Assert.AreEqual("win", _queue.StartNext().SceneId);
        }

        [Test]
        public void OrdinaryScene_IsRefusedWhileDeathWaitsOrPlays()
        {
            _queue.Enqueue(Request("death", VisualNovelTrigger.PlayerDeath));
            Assert.IsFalse(_queue.Enqueue(Request("enemy", VisualNovelTrigger.EnemySeen)));
            _queue.StartNext();
            Assert.IsFalse(_queue.Enqueue(Request("enemy", VisualNovelTrigger.EnemySeen)));
        }

        [Test]
        public void SameScene_IsNotQueuedTwice()
        {
            Assert.IsTrue(_queue.Enqueue(Request("a")));
            Assert.IsFalse(_queue.Enqueue(Request("a")));
            _queue.StartNext();
            Assert.IsFalse(_queue.Enqueue(Request("a")));
        }

        [Test]
        public void OncePerRun_PlaysAgainAfterRunReset()
        {
            PlayThrough(Request("a", repeat: VisualNovelRepeat.OncePerRun));
            Assert.IsFalse(_queue.CanPlay("a", VisualNovelRepeat.OncePerRun));

            _queue.ResetRun();
            Assert.IsTrue(_queue.CanPlay("a", VisualNovelRepeat.OncePerRun));
        }

        [Test]
        public void OnceEver_SurvivesRunReset()
        {
            PlayThrough(Request("a", repeat: VisualNovelRepeat.OnceEver));
            _queue.ResetRun();
            Assert.IsFalse(_queue.CanPlay("a", VisualNovelRepeat.OnceEver));
        }

        [Test]
        public void DroppedOrAbandonedScene_IsNotRecorded()
        {
            _queue.Enqueue(Request("dropped", repeat: VisualNovelRepeat.OnceEver));
            _queue.Enqueue(Request("death", VisualNovelTrigger.PlayerDeath));
            _queue.StartNext();
            _queue.AbandonCurrent();

            Assert.IsTrue(_queue.CanPlay("dropped", VisualNovelRepeat.OnceEver));
            Assert.IsFalse(_progress.Has(PlayerProgress.ScenesFinished, "death"));
        }

        [Test]
        public void Preview_IsNotRecorded()
        {
            PlayThrough(Request("a", preview: true));
            Assert.IsTrue(_queue.CanPlay("a", VisualNovelRepeat.OnceEver));
            Assert.IsTrue(_queue.CanPlay("a", VisualNovelRepeat.OncePerRun));
        }
    }

    public sealed class PlayerProgressTests
    {
        [Test]
        public void Progress_ReloadsFromStorage_WithListsKeptApart()
        {
            var storage = new MemoryStorage();
            var first = new PlayerProgress(storage);
            Assert.IsTrue(first.Add(PlayerProgress.EnemiesSeen, "zombi"));
            Assert.IsFalse(first.Add(PlayerProgress.EnemiesSeen, "zombi"));
            Assert.IsTrue(first.Add("cards_unlocked", "long_bat"));

            var second = new PlayerProgress(storage);
            Assert.IsTrue(second.Has(PlayerProgress.EnemiesSeen, "zombi"));
            Assert.IsTrue(second.Has("cards_unlocked", "long_bat"));
            Assert.IsFalse(second.Has(PlayerProgress.ScenesFinished, "zombi"));
        }

        [Test]
        public void Reset_ForgetsEverything()
        {
            var storage = new MemoryStorage();
            var progress = new PlayerProgress(storage);
            progress.Add(PlayerProgress.ScenesFinished, "a");
            progress.Reset();

            Assert.IsFalse(progress.Has(PlayerProgress.ScenesFinished, "a"));
            Assert.IsFalse(new PlayerProgress(storage).Has(PlayerProgress.ScenesFinished, "a"));
        }
    }

    public sealed class FileProgressStorageTests
    {
        string _folder;
        string _path;

        [SetUp]
        public void SetUp()
        {
            _folder = Path.Combine(Path.GetTempPath(), "THPerfectionProgressTest_" + Path.GetRandomFileName());
            _path = Path.Combine(_folder, FileProgressStorage.FileName);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_folder))
                Directory.Delete(_folder, true);
        }

        [Test]
        public void File_KeepsProgressAcrossSaves_AndLeavesNoTemporaryFile()
        {
            var first = new PlayerProgress(new FileProgressStorage(_path));
            first.Add(PlayerProgress.EnemiesSeen, "zombi");
            first.Add(PlayerProgress.ScenesFinished, "a");

            var second = new PlayerProgress(new FileProgressStorage(_path));
            Assert.IsTrue(second.Has(PlayerProgress.EnemiesSeen, "zombi"));
            Assert.IsTrue(second.Has(PlayerProgress.ScenesFinished, "a"));
            Assert.AreEqual(1, Directory.GetFiles(_folder).Length);
        }

        [Test]
        public void Clear_DeletesTheFile()
        {
            var progress = new PlayerProgress(new FileProgressStorage(_path));
            progress.Add(PlayerProgress.ScenesFinished, "a");
            progress.Reset();
            Assert.IsFalse(File.Exists(_path));
        }

        [Test]
        public void DamagedFile_StartsFresh_AndKeepsACopy()
        {
            Directory.CreateDirectory(_folder);
            File.WriteAllText(_path, "{ not json");
            LogAssert.Expect(LogType.Warning, new Regex("could not be read"));
            LogAssert.Expect(LogType.Warning, new Regex("Kept a copy"));

            var storage = new FileProgressStorage(_path);
            var progress = new PlayerProgress(storage);
            progress.Add(PlayerProgress.ScenesFinished, "a");

            Assert.AreEqual("{ not json", File.ReadAllText(storage.DamagedPath));
            Assert.IsTrue(new PlayerProgress(new FileProgressStorage(_path)).Has(PlayerProgress.ScenesFinished, "a"));
        }

        [Test]
        public void LockedFile_IsNotOverwritten()
        {
            new PlayerProgress(new FileProgressStorage(_path)).Add(PlayerProgress.ScenesFinished, "a");
            string before = File.ReadAllText(_path);

            PlayerProgress locked;
            using (new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                LogAssert.Expect(LogType.Error, new Regex("Could not read"));
                locked = new PlayerProgress(new FileProgressStorage(_path));
            }

            locked.Add(PlayerProgress.ScenesFinished, "b");
            Assert.AreEqual(before, File.ReadAllText(_path));
        }
    }
}
