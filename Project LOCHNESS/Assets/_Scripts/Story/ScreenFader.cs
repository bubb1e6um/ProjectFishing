using System;
using Lochness.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Lochness.Story
{
    /// <summary>
    /// Full-screen black overlay that survives scene loads (DontDestroyOnLoad), so a fade-out in one scene and
    /// the fade-in in the next one are one continuous black screen. Created on first use (<see cref="Instance"/>).
    /// Also fades <see cref="AudioListener.volume"/> (times the volume setting) with the picture. Runs on unscaled time but
    /// holds while the pause menu is open; Update only while fading.
    /// Normally black; <see cref="Flash"/> covers the screen with another colour (back to black once it is clear again).
    /// </summary>
    [DisallowMultipleComponent]
    public class ScreenFader : MonoBehaviour
    {
        private const int SortingOrder = 1000;

        private static ScreenFader _instance;

        private Image _image;
        private float _alpha;
        private Color _color = Color.black;
        private float _from;
        private float _to;
        private float _duration;
        private float _t;
        private Action _onDone;

        /// <summary>The overlay, created (transparent) on first access.</summary>
        public static ScreenFader Instance
        {
            get
            {
                if (_instance == null) Create();
                return _instance;
            }
        }

        /// <summary>0 = clear, 1 = black.</summary>
        public float Alpha => _alpha;

        /// <summary>How much sound the fade lets through: 1 - alpha (1 if there is no fader yet).</summary>
        public static float AudioFactor => _instance != null ? 1f - _instance._alpha : 1f;
        public bool IsFading => enabled;

        private static void Create()
        {
            var go = new GameObject("[ScreenFader]");
            DontDestroyOnLoad(go);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;

            var imageGo = new GameObject("Black", typeof(RectTransform));
            imageGo.transform.SetParent(go.transform, false);
            var rect = (RectTransform)imageGo.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;

            _instance = go.AddComponent<ScreenFader>();
            _instance._image = imageGo.AddComponent<Image>();
            _instance._image.color = Color.black;
            _instance._image.raycastTarget = false;
            _instance.Apply(0f);
            _instance.enabled = false;
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
            AudioListener.volume = GameSettings.Volume; // don't leave the sound muted (e.g. Play Mode stopped while black)
        }

        /// <summary>Black at once (e.g. a scene opened directly in the editor, before its fade-in).</summary>
        public void SetBlack()
        {
            _color = Color.black;
            Stop(1f);
        }

        /// <summary>Cover the screen with <paramref name="color"/> at once (e.g. a white flash before a cut).</summary>
        public void Flash(Color color)
        {
            _color = color;
            Stop(1f);
        }

        /// <summary>Clear at once.</summary>
        public void SetClear() => Stop(0f);

        /// <summary>Fade to black over <paramref name="duration"/> seconds, then call <paramref name="onDone"/>.</summary>
        public void FadeOut(float duration, Action onDone = null) => FadeTo(1f, duration, onDone);

        /// <summary>Fade from the current alpha to clear.</summary>
        public void FadeIn(float duration, Action onDone = null) => FadeTo(0f, duration, onDone);

        public void FadeTo(float target, float duration, Action onDone = null)
        {
            _from = _alpha;
            _to = Mathf.Clamp01(target);
            _duration = Mathf.Max(0f, duration) * Mathf.Abs(_to - _from);
            _t = 0f;
            _onDone = onDone;
            if (_duration <= 0f)
            {
                Finish();
                return;
            }
            enabled = true;
        }

        private void Update()
        {
            if (PauseMenu.IsPaused) return; // the fade waits for the game
            _t += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(_t / _duration);
            u = u * u * (3f - 2f * u); // smoothstep: soft at both ends
            Apply(Mathf.Lerp(_from, _to, u));
            if (_t >= _duration) Finish();
        }

        private void Finish()
        {
            Apply(_to);
            enabled = false;
            Action done = _onDone;
            _onDone = null;
            done?.Invoke();
        }

        private void Stop(float alpha)
        {
            _onDone = null;
            enabled = false;
            _to = alpha;
            Apply(alpha);
        }

        private void Apply(float alpha)
        {
            _alpha = alpha;
            if (alpha <= 0f) _color = Color.black;
            _image.color = new Color(_color.r, _color.g, _color.b, alpha);
            _image.enabled = alpha > 0.001f;
            AudioListener.volume = GameSettings.Volume * (1f - alpha);
        }
    }
}
