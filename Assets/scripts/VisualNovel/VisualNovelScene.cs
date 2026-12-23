using System;
using System.Collections.Generic;
using UnityEngine;

namespace THPerfection.VisualNovel
{
    /// <summary>
    /// One visual novel scene: pages read in order while the game is paused.
    /// <see cref="VisualNovelCatalog"/> decides what triggers it.
    /// </summary>
    [CreateAssetMenu(menuName = "THPerfection/Visual Novel/Scene", fileName = "VisualNovelScene")]
    public sealed class VisualNovelScene : ScriptableObject
    {
        [Serializable]
        public sealed class Page
        {
            [Tooltip("Shown whole in the top half. Draw at 1200 x 540. Several images play in order and stay on the last one. Empty keeps the previous page's image.")]
            public List<Sprite> Images = new();

            [Tooltip("How long each image stays before the next one. Only used with several images.")]
            [Min(0.05f)] public float SecondsPerImage = 1.5f;

            [Tooltip("Optional name above the text.")]
            public string Speaker;

            [TextArea(3, 10)] public string Text;
        }

        [Tooltip("Fixed id stored in the player's progress. Filled in from the asset name once; do not change it after release.")]
        public string SceneId;

        public List<Page> Pages = new();

        public string Id => string.IsNullOrWhiteSpace(SceneId) ? name : SceneId;

#if UNITY_EDITOR
        void OnValidate()
        {
            if (!string.IsNullOrWhiteSpace(SceneId) || string.IsNullOrWhiteSpace(name))
                return;

            SceneId = name;
            UnityEditor.EditorUtility.SetDirty(this);
        }
#endif
    }
}
