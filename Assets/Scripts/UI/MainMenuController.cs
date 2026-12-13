using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

// Main menu: Play, Settings, Quit, plus a small intro animation.
// Put it on the object with the UIDocument (MainMenu.uxml).
[RequireComponent(typeof(UIDocument))]
public class MainMenuController : MonoBehaviour
{
    [Tooltip("Name of the game scene (your island). It must be in File > Build Profiles > Scene List.")]
    [SerializeField] private string _gameScene = "Island";

    [Tooltip("Delay between the intro of two elements, in seconds.")]
    [SerializeField] private float _introStep = 0.08f;

    private VisualElement _root;
    private VisualElement _fader;
    private SettingsPanel _settings;
    private bool _isLeaving;
    private bool _isReady;

    // Built in Start, not OnEnable: UIDocument creates its elements in its own OnEnable, which may run later.
    private bool Initialize()
    {
        UIDocument document = GetComponent<UIDocument>();

        if (document.panelSettings == null || document.visualTreeAsset == null)
        {
            Debug.LogError($"{GetType().Name}: UIDocument needs Panel Settings and Source Asset (MainMenu.uxml).", this);
            return false;
        }

        _root = document.rootVisualElement;
        _fader = _root.Q("Fader");

        if (_fader == null || _root.Q("SettingsOverlay") == null)
        {
            Debug.LogError("MainMenuController: elements not found. Check that Source Asset is MainMenu.uxml.", this);
            return false;
        }

        _settings = new SettingsPanel(_root.Q("SettingsOverlay"));

        _root.Q<Button>("BtnPlay").clicked += Play;
        _root.Q<Button>("BtnSettings").clicked += _settings.Open;
        _root.Q<Button>("BtnQuit").clicked += Quit;

        _root.Q<Label>("Version").text = "v" + Application.version;

        // The menu needs a free mouse cursor.
        UnityEngine.Cursor.visible = true;
        UnityEngine.Cursor.lockState = CursorLockMode.None;
        Time.timeScale = 1f;

        PlayIntro();
        return true;
    }

    private void Start()
    {
        _isReady = Initialize();

        // Create the loading screen now (hidden), so pressing Play has no hitch.
        SceneLoader.Prepare();
    }

    private void OnDisable()
    {
        _settings?.Dispose();
    }

    private void Update()
    {
        if (!_isReady || Keyboard.current == null) return;

        if (Keyboard.current.escapeKey.wasPressedThisFrame && _settings.IsOpen) _settings.Close();
    }

    private void PlayIntro()
    {
        var items = _root.Query(className: "intro").ToList();

        foreach (VisualElement item in items) item.AddToClassList("intro--hidden");

        // Wait one frame so the hidden state is drawn first, then start the transitions.
        _root.schedule.Execute(() =>
        {
            _fader.AddToClassList("fader--clear");

            for (int i = 0; i < items.Count; i++)
            {
                VisualElement item = items[i];
                long delay = (long)((0.25f + i * _introStep) * 1000f);
                _root.schedule.Execute(() => item.RemoveFromClassList("intro--hidden")).StartingIn(delay);
            }
        }).StartingIn(50);
    }

    private void Play()
    {
        if (_isLeaving) return;
        _isLeaving = true;

        SceneLoader.Load(_gameScene);
    }

    private void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
