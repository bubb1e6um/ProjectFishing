using UnityEngine;
using UnityEngine.UI;

namespace Lochness.UI
{
    /// <summary>
    /// Settings controls shared by the main menu and the pause menu: volume and mouse sensitivity sliders,
    /// fullscreen / windowed switch. Reads <see cref="GameSettings"/> when shown and writes on every change.
    /// The volume slider works in whole percent (0…100), the sensitivity slider in tenths (1…30 = x0.1…x3.0).
    /// </summary>
    public class SettingsPanel : MonoBehaviour
    {
        [SerializeField] private Slider volumeSlider;
        [SerializeField] private Text volumeValue;
        [SerializeField] private Slider sensitivitySlider;
        [SerializeField] private Text sensitivityValue;
        [Tooltip("Click switches between fullscreen and windowed.")]
        [SerializeField] private Button displayButton;
        [SerializeField] private Text displayValue;

        private bool _refreshing;

        private void Awake()
        {
            if (volumeSlider != null)
            {
                volumeSlider.minValue = 0f;
                volumeSlider.maxValue = 100f;
                volumeSlider.wholeNumbers = true;
                volumeSlider.onValueChanged.AddListener(OnVolume);
            }
            if (sensitivitySlider != null)
            {
                sensitivitySlider.minValue = Mathf.Round(GameSettings.MinSensitivity * 10f);
                sensitivitySlider.maxValue = Mathf.Round(GameSettings.MaxSensitivity * 10f);
                sensitivitySlider.wholeNumbers = true;
                sensitivitySlider.onValueChanged.AddListener(OnSensitivity);
            }
            if (displayButton != null) displayButton.onClick.AddListener(OnDisplay);
        }

        private void OnEnable() => Refresh();

        private void OnDisable() => GameSettings.Save();

        /// <summary>Show the current values.</summary>
        public void Refresh()
        {
            _refreshing = true;
            if (volumeSlider != null) volumeSlider.value = Mathf.Round(GameSettings.Volume * 100f);
            if (sensitivitySlider != null) sensitivitySlider.value = Mathf.Round(GameSettings.MouseSensitivity * 10f);
            _refreshing = false;
            UpdateLabels();
        }

        private void OnVolume(float v)
        {
            if (!_refreshing) GameSettings.Volume = v / 100f;
            UpdateLabels();
        }

        private void OnSensitivity(float v)
        {
            if (!_refreshing) GameSettings.MouseSensitivity = v / 10f;
            UpdateLabels();
        }

        private void OnDisplay()
        {
            GameSettings.Fullscreen = !GameSettings.Fullscreen;
            UpdateLabels();
        }

        private void UpdateLabels()
        {
            if (volumeValue != null) volumeValue.text = $"{Mathf.RoundToInt(GameSettings.Volume * 100f)}%";
            if (sensitivityValue != null) sensitivityValue.text = $"x{GameSettings.MouseSensitivity:0.0}";
            if (displayValue != null) displayValue.text = GameSettings.Fullscreen ? "< FULLSCREEN >" : "< WINDOWED >";
        }
    }
}
