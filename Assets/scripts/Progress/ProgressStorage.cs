using System;
using System.IO;
using UnityEngine;

namespace THPerfection.Progress
{
    /// <summary>Where <see cref="PlayerProgress"/> keeps its text.</summary>
    public interface IProgressStorage
    {
        /// <summary>The stored text, or null / empty when there is none.</summary>
        string Read();

        void Write(string text);

        void Clear();

        /// <summary>The stored text made no sense. Keep a copy before it is replaced.</summary>
        void SetAsideDamaged();
    }

    /// <summary>
    /// One readable JSON file, by default <c>progress.json</c> in Unity's save folder for the game
    /// (Windows: AppData/LocalLow/company/product). A disk problem is logged and never stops the game.
    /// </summary>
    public sealed class FileProgressStorage : IProgressStorage
    {
        public const string FileName = "progress.json";

        readonly string _path;
        bool _unreadable;

        public FileProgressStorage(string path) => _path = path;

        public static string DefaultPath => Path.Combine(Application.persistentDataPath, FileName);

        public string DamagedPath => _path + ".damaged";

        public string Read()
        {
            try
            {
                return File.Exists(_path) ? File.ReadAllText(_path) : null;
            }
            catch (Exception e) when (IsDiskProblem(e))
            {
                // The file may be fine but locked, so do not overwrite it with an empty record.
                _unreadable = true;
                Debug.LogError($"[PlayerProgress] Could not read {_path}. Progress will not be saved this session. {e.Message}");
                return null;
            }
        }

        public void Write(string text)
        {
            if (_unreadable)
                return;

            try
            {
                // Write beside the real file and swap, so a crash halfway cannot leave a broken save.
                Directory.CreateDirectory(Path.GetDirectoryName(_path));
                string temporary = _path + ".tmp";
                File.WriteAllText(temporary, text);
                if (File.Exists(_path))
                    File.Replace(temporary, _path, null);
                else
                    File.Move(temporary, _path);
            }
            catch (Exception e) when (IsDiskProblem(e))
            {
                Debug.LogError($"[PlayerProgress] Could not save {_path}. {e.Message}");
            }
        }

        public void Clear()
        {
            try
            {
                if (File.Exists(_path))
                    File.Delete(_path);
                _unreadable = false;
            }
            catch (Exception e) when (IsDiskProblem(e))
            {
                Debug.LogError($"[PlayerProgress] Could not delete {_path}. {e.Message}");
            }
        }

        public void SetAsideDamaged()
        {
            try
            {
                File.Copy(_path, DamagedPath, true);
                Debug.LogWarning($"[PlayerProgress] Kept a copy of the damaged file at {DamagedPath}.");
            }
            catch (Exception e) when (IsDiskProblem(e))
            {
                _unreadable = true;
                Debug.LogError($"[PlayerProgress] Could not copy the damaged file. Progress will not be saved this session. {e.Message}");
            }
        }

        static bool IsDiskProblem(Exception e) => e is IOException or UnauthorizedAccessException;
    }
}
