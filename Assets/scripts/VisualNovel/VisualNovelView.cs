using System.Collections.Generic;
using THPerfection.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace THPerfection.VisualNovel
{
    /// <summary>
    /// Shows one page at a time in the HUD's scene panel (GameHud.uxml, inside game-view, so it always
    /// fills exactly the space between the side panels). Owned and ticked by <see cref="VisualNovelDirector"/>.
    /// </summary>
    public sealed class VisualNovelView
    {
        VisualElement _root;
        VisualElement _gameView;
        VisualElement _panel;
        VisualElement _image;
        Label _speaker;
        Label _text;

        VisualNovelScene _scene;
        int _page;
        float _pageTime;
        List<Sprite> _images;
        int _shownImage;

        /// <summary>Set when the panel is clicked; the director reads and clears it.</summary>
        public bool Clicked { get; set; }

        /// <summary>
        /// Finds the panel. False when the HUD is missing. Rebinds after the UIDocument rebuilds its tree.
        /// </summary>
        public bool TryBind()
        {
            if (_panel != null && _panel.panel != null)
                return true;

            _panel = null;
            var hud = Object.FindAnyObjectByType<GameHudController>();
            UIDocument document = hud != null ? hud.GetComponent<UIDocument>() : null;
            VisualElement root = document != null ? document.rootVisualElement : null;
            VisualElement panel = root?.Q<VisualElement>("scene-panel");
            if (panel == null || panel.panel == null)
                return false;

            _root = root.Q<VisualElement>("hud-root");
            _gameView = root.Q<VisualElement>("game-view");
            _image = panel.Q<VisualElement>("scene-image");
            _speaker = panel.Q<Label>("scene-speaker");
            _text = panel.Q<Label>("scene-text");
            panel.RegisterCallback<ClickEvent>(_ => Clicked = true);
            _panel = panel;

            if (_scene != null)
                ShowPage(_page);
            return true;
        }

        public void Open(VisualNovelScene scene)
        {
            _scene = scene;
            _images = null;
            Clicked = false;
            ShowPage(0);
        }

        /// <summary>Goes to the next page. False when the last page was showing.</summary>
        public bool NextPage()
        {
            if (_scene == null || _page + 1 >= _scene.Pages.Count)
                return false;

            ShowPage(_page + 1);
            return true;
        }

        public void Close()
        {
            _scene = null;
            _images = null;
            Clicked = false;
            if (_panel == null)
                return;

            _panel.style.display = DisplayStyle.None;
            _image.style.backgroundImage = StyleKeyword.None;
        }

        /// <summary>Plays a page's image series. Uses unscaled time because the game is paused.</summary>
        public void Tick(float unscaledDeltaTime)
        {
            if (_scene == null || _images == null || _images.Count < 2)
                return;

            _pageTime += unscaledDeltaTime;
            float seconds = Mathf.Max(0.05f, _scene.Pages[_page].SecondsPerImage);
            int index = Mathf.Min((int)(_pageTime / seconds), _images.Count - 1);
            if (index != _shownImage)
                ShowImage(index);
        }

        /// <summary>
        /// The space between the side panels as a fraction of the screen, in camera viewport terms.
        /// The whole screen when there is no HUD.
        /// </summary>
        public Rect GameAreaViewport()
        {
            var full = new Rect(0f, 0f, 1f, 1f);
            if (!TryBind())
                return full;

            Rect root = _root.worldBound;
            Rect area = _gameView.worldBound;
            if (!(root.width > 0f) || !(area.width > 0f))
                return full;

            return new Rect((area.x - root.x) / root.width, 0f, area.width / root.width, 1f);
        }

        void ShowPage(int page)
        {
            _page = page;
            _pageTime = 0f;
            VisualNovelScene.Page content = _scene.Pages[page];

            _panel.style.display = DisplayStyle.Flex;
            _speaker.text = content.Speaker;
            _speaker.style.display = string.IsNullOrWhiteSpace(content.Speaker) ? DisplayStyle.None : DisplayStyle.Flex;
            _text.text = content.Text;

            List<Sprite> images = content.Images?.FindAll(sprite => sprite != null);
            if (images is { Count: > 0 })
            {
                _images = images;
                ShowImage(0);
            }
            else if (_images is { Count: > 0 })
            {
                // No image on this page: keep the last one from the page before.
                _images = new List<Sprite> { _images[^1] };
                ShowImage(0);
            }
            else
            {
                _image.style.backgroundImage = StyleKeyword.None;
            }
        }

        void ShowImage(int index)
        {
            _shownImage = index;
            _image.style.backgroundImage = new StyleBackground(_images[index]);
        }
    }
}
