using Lochness.Story;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Lochness.UI
{
    /// <summary>
    /// Main menu (scene MainMenu): Start fades to black and loads <see cref="firstScene"/>, Settings swaps the
    /// buttons for the <see cref="SettingsPanel"/> (Back or Esc returns), Exit quits the game.
    /// Coming back from the game the scene fades in from black.
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        [Tooltip("Scene loaded by Start (name in Build Settings).")]
        [SerializeField] private string firstScene = "Game1_Camp";
        [SerializeField] private GameObject mainPanel;
        [SerializeField] private GameObject settingsPanel;
        [SerializeField] private Button startButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button exitButton;
        [SerializeField] private Button backButton;
        [Tooltip("Blocks clicks while the game is loading.")]
        [SerializeField] private CanvasGroup group;
        [SerializeField, Min(0f)] private float fadeOutDuration = 1.2f;
        [SerializeField, Min(0f)] private float fadeInDuration = 1.5f;

        private bool _starting;

        private void Awake()
        {
            UiEventSystem.Ensure();
            if (startButton != null) startButton.onClick.AddListener(StartGame);
            if (settingsButton != null) settingsButton.onClick.AddListener(ShowSettings);
            if (exitButton != null) exitButton.onClick.AddListener(Quit);
            if (backButton != null) backButton.onClick.AddListener(ShowMain);
        }

        private void Start()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            ShowMain();
            if (ScreenFader.AudioFactor < 1f) ScreenFader.Instance.FadeIn(fadeInDuration);
        }

        private void Update()
        {
            if (_starting || settingsPanel == null || !settingsPanel.activeSelf) return;
            bool back = (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                        || (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame);
            if (back) ShowMain();
        }

        public void StartGame()
        {
            if (_starting) return;
            _starting = true;
            if (group != null) group.interactable = false;
            ScreenFader.Instance.FadeOut(fadeOutDuration, () => SceneManager.LoadScene(firstScene));
        }

        public void ShowSettings()
        {
            if (mainPanel != null) mainPanel.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(true);
        }

        public void ShowMain()
        {
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (mainPanel != null) mainPanel.SetActive(true);
        }

        public static void Quit()
        {
            GameSettings.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
