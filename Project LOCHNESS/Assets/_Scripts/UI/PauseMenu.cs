using Lochness.Player;
using Lochness.Story;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Lochness.UI
{
    /// <summary>
    /// Esc (gamepad Start) during the game: the game stops (timeScale 0, all sound paused, player controls blocked,
    /// cursor free) and a menu with the settings, Resume, Main Menu and Quit opens over it. Esc again resumes.
    /// Spawned automatically from <c>Resources/UI/PauseMenu</c> in every scene that has a player
    /// (<see cref="PlayerInputReader"/>), so the game scenes need no setup.
    /// </summary>
    public class PauseMenu : MonoBehaviour
    {
        private const string PrefabPath = "UI/PauseMenu";

        [Tooltip("The visible part (overlay + panel), hidden while playing.")]
        [SerializeField] private GameObject root;
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button mainMenuButton;
        [SerializeField] private Button quitButton;
        [Tooltip("Scene loaded by Main Menu (name in Build Settings).")]
        [SerializeField] private string mainMenuScene = "MainMenu";

        private static int _resumedFrame = -1;

        private PlayerInputReader _input;
        private float _savedTimeScale = 1f;

        /// <summary>True while the pause menu is open (the game is stopped).</summary>
        public static bool IsPaused { get; private set; }

        /// <summary>
        /// A mouse click now belongs to the menu, not the game: the menu is open, or it was closed by a click this frame.
        /// For code that reads the mouse directly instead of through <see cref="PlayerInputReader"/>.
        /// </summary>
        public static bool SwallowsClicks => IsPaused || Time.frameCount == _resumedFrame;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            IsPaused = false;
            _resumedFrame = -1;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (FindAnyObjectByType<PauseMenu>() != null) return;
            if (FindAnyObjectByType<PlayerInputReader>() == null) return; // menus, empty scenes
            var prefab = Resources.Load<PauseMenu>(PrefabPath);
            if (prefab == null)
            {
                Debug.LogWarning($"{nameof(PauseMenu)}: prefab Resources/{PrefabPath} not found (Tools → Lochness → Setup Menus).");
                return;
            }
            PauseMenu menu = Instantiate(prefab);
            menu.name = prefab.name;
            SceneManager.MoveGameObjectToScene(menu.gameObject, scene);
        }

        private void Awake()
        {
            UiEventSystem.Ensure();
            if (root != null) root.SetActive(false);
            if (resumeButton != null) resumeButton.onClick.AddListener(Resume);
            if (mainMenuButton != null) mainMenuButton.onClick.AddListener(ToMainMenu);
            if (quitButton != null) quitButton.onClick.AddListener(MainMenu.Quit);
        }

        private void OnDestroy()
        {
            // Scene unloaded while paused: don't leave the next scene frozen and silent.
            if (!IsPaused) return;
            IsPaused = false;
            Time.timeScale = _savedTimeScale;
            AudioListener.pause = false;
        }

        private void Update()
        {
            bool toggle = (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                          || (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);
            if (!toggle) return;
            if (IsPaused) Resume();
            else Pause();
        }

        public void Pause()
        {
            if (IsPaused) return;
            IsPaused = true;
            _savedTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            AudioListener.pause = true;

            _input = FindAnyObjectByType<PlayerInputReader>();
            if (_input != null) _input.AddInputBlocker();

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (root != null) root.SetActive(true);
        }

        public void Resume()
        {
            if (!IsPaused) return;
            IsPaused = false;
            _resumedFrame = Time.frameCount;
            Time.timeScale = _savedTimeScale;
            AudioListener.pause = false;

            if (_input != null) _input.RemoveInputBlocker();
            _input = null;

            if (root != null) root.SetActive(false);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);

            PlayerLook look = FindAnyObjectByType<PlayerLook>();
            bool lockCursor = look != null && look.WantsCursorLocked;
            Cursor.lockState = lockCursor ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !lockCursor;
        }

        public void ToMainMenu()
        {
            Resume();
            ScreenFader.Instance.SetBlack(); // the menu fades in from black
            SceneManager.LoadScene(mainMenuScene);
        }
    }
}
