using System;
using Lochness.Story;
using UnityEngine;

namespace Lochness.UI
{
    /// <summary>
    /// Player settings kept in PlayerPrefs: master volume, mouse sensitivity, fullscreen / windowed.
    /// Applied at startup and on every change. Read by <see cref="Lochness.Player.PlayerLook"/> (sensitivity) and
    /// <see cref="ScreenFader"/> (volume is multiplied by the fade).
    /// </summary>
    public static class GameSettings
    {
        public const float MinSensitivity = 0.1f;
        public const float MaxSensitivity = 3f;

        private const string VolumeKey = "settings.volume";
        private const string SensitivityKey = "settings.mouseSensitivity";
        private const string FullscreenKey = "settings.fullscreen";

        private const int WindowedWidth = 1280;
        private const int WindowedHeight = 720;

        private static bool _loaded;
        private static float _volume;
        private static float _sensitivity;
        private static bool _fullscreen;

        /// <summary>Raised after any setting changes.</summary>
        public static event Action Changed;

        /// <summary>Master volume, 0…1.</summary>
        public static float Volume
        {
            get { Load(); return _volume; }
            set
            {
                Load();
                _volume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(VolumeKey, _volume);
                ApplyVolume();
                Changed?.Invoke();
            }
        }

        /// <summary>Multiplier on the look speed (mouse and stick), <see cref="MinSensitivity"/>…<see cref="MaxSensitivity"/>.</summary>
        public static float MouseSensitivity
        {
            get { Load(); return _sensitivity; }
            set
            {
                Load();
                _sensitivity = Mathf.Clamp(value, MinSensitivity, MaxSensitivity);
                PlayerPrefs.SetFloat(SensitivityKey, _sensitivity);
                Changed?.Invoke();
            }
        }

        /// <summary>True = borderless fullscreen, false = window.</summary>
        public static bool Fullscreen
        {
            get { Load(); return _fullscreen; }
            set
            {
                Load();
                if (_fullscreen == value) return;
                _fullscreen = value;
                PlayerPrefs.SetInt(FullscreenKey, value ? 1 : 0);
                ApplyDisplay();
                Changed?.Invoke();
            }
        }

        /// <summary>Write the settings to disk (they are also saved on quit).</summary>
        public static void Save() => PlayerPrefs.Save();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Init()
        {
            _loaded = false;
            Load();
            ApplyVolume();
            ApplyDisplay();
        }

        private static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            _volume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, 0.8f));
            _sensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(SensitivityKey, 1f), MinSensitivity, MaxSensitivity);
            _fullscreen = PlayerPrefs.GetInt(FullscreenKey, 1) == 1;
        }

        /// <summary>Master volume times the current screen fade (the fader mutes the sound with the picture).</summary>
        public static void ApplyVolume() => AudioListener.volume = Volume * ScreenFader.AudioFactor;

        private static void ApplyDisplay()
        {
            if (Application.isEditor) return; // the Game view can't change modes
            if (_fullscreen)
            {
                Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, FullScreenMode.FullScreenWindow);
            }
            else
            {
                int w = Mathf.Min(WindowedWidth, Display.main.systemWidth);
                int h = Mathf.Min(WindowedHeight, Display.main.systemHeight);
                Screen.SetResolution(w, h, FullScreenMode.Windowed);
            }
        }
    }
}
