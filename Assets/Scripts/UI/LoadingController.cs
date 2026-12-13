using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

// Loading screen that lives above all scenes (DontDestroyOnLoad).
// It is a prefab in Assets/Resources/LoadingScreen.prefab: UIDocument (Loading.uxml) + this script.
// SceneLoader creates it and calls Begin(). It fades in over the old scene, loads the new scene
// in the background, then fades out over the new scene. There is no black screen in between.
[RequireComponent(typeof(UIDocument))]
public class LoadingController : MonoBehaviour
{
    [Tooltip("The loading screen stays at least this long, so the player can read the tip, in seconds.")]
    [SerializeField] private float _minimumTime = 2.5f;

    [Tooltip("Spinner speed in degrees per second.")]
    [SerializeField] private float _spinSpeed = 120f;

    [Tooltip("Fade in and fade out time, in seconds. Match it with .loading-root in Loading.uss.")]
    [SerializeField] private float _fadeTime = 0.25f;

    [Tooltip("Draw order. Must be higher than the HUD and the menu.")]
    [SerializeField] private int _sortingOrder = 1000;

    [SerializeField, TextArea]
    private string[] _tips =
    {
        "Hold SPACE in a turn to start a drift.",
        "Press SHIFT for nitro. It refills by itself when you let go.",
        "Stuck? Press R to go back to the road.",
        "Hold the right mouse button to look around the car.",
        "Scroll the mouse wheel to move the camera closer or farther.",
        "Press H to hide the controls panel.",
        "Press ESC to pause the game and open the settings.",
        "If the game feels slow, lower the quality in Settings.",
        "The best views are on the mountain road at sunset."
    };

    // Bar picture: segments start at 2% and end at 98% of its width.
    private const float BarEmptyPercent = 2f;
    private const float BarFullPercent = 98f;

    private VisualElement _screen;
    private VisualElement _background;
    private VisualElement _spinner;
    private VisualElement _barFillMask;
    private Label _percentText;
    private Label _tipText;

    private float _shownProgress;
    private float _spinAngle;
    private bool _isReady;

    public bool IsBusy { get; private set; }

    private void Awake()
    {
        DontDestroyOnLoad(gameObject);
        GetComponent<UIDocument>().sortingOrder = _sortingOrder;
    }

    private void Start()
    {
        EnsureReady();
    }

    private void Update()
    {
        if (!_isReady || !IsBusy) return;

        _spinAngle += _spinSpeed * Time.unscaledDeltaTime;
        _spinner.style.rotate = new Rotate(new Angle(_spinAngle, AngleUnit.Degree));
    }

    public void Begin(string sceneName)
    {
        if (IsBusy) return;

        StartCoroutine(LoadRoutine(sceneName));
    }

    // Finds the elements once. Called from Start and Begin, after UIDocument has built its tree.
    private bool EnsureReady()
    {
        if (_isReady) return true;

        UIDocument document = GetComponent<UIDocument>();

        if (document.panelSettings == null || document.visualTreeAsset == null)
        {
            Debug.LogError("LoadingController: UIDocument needs Panel Settings and Source Asset (Loading.uxml).", this);
            return false;
        }

        VisualElement root = document.rootVisualElement;

        _screen = root.Q("Loading");
        _background = root.Q("Background");
        _spinner = root.Q("Spinner");
        _barFillMask = root.Q("BarFillMask");
        _percentText = root.Q<Label>("PercentText");
        _tipText = root.Q<Label>("TipText");

        if (_screen == null || _background == null || _spinner == null || _barFillMask == null || _percentText == null || _tipText == null)
        {
            Debug.LogError("LoadingController: elements not found. Check that Source Asset is Loading.uxml.", this);
            return false;
        }

        _isReady = true;
        return true;
    }

    private IEnumerator LoadRoutine(string sceneName)
    {
        IsBusy = true;

        if (!EnsureReady())
        {
            SceneManager.LoadScene(sceneName);
            IsBusy = false;
            yield break;
        }

        PrepareContent();
        yield return FadeIn();

        // Low priority = the scene loads a bit slower, but the loading screen stays smooth.
        Application.backgroundLoadingPriority = ThreadPriority.Low;

        AsyncOperation operation = SceneManager.LoadSceneAsync(sceneName);
        operation.allowSceneActivation = false;

        float timer = 0f;

        // Unity stops the progress at 0.9 until the scene is allowed to open.
        while (operation.progress < 0.9f || timer < _minimumTime)
        {
            timer += Time.unscaledDeltaTime;

            float realProgress = Mathf.Clamp01(operation.progress / 0.9f);
            float timeProgress = Mathf.Clamp01(timer / _minimumTime);
            SetProgress(Mathf.Min(realProgress, timeProgress));

            yield return null;
        }

        while (_shownProgress < 0.999f)
        {
            SetProgress(1f);
            yield return null;
        }

        Application.backgroundLoadingPriority = ThreadPriority.Normal;
        operation.allowSceneActivation = true;

        while (!operation.isDone) yield return null;

        // Let the new scene draw its first frames under the loading screen.
        yield return null;
        yield return null;

        yield return FadeOut();

        IsBusy = false;
    }

    private void PrepareContent()
    {
        _background.EnableInClassList("bg--drift", Random.value < 0.5f);
        _background.EnableInClassList("bg--night", !_background.ClassListContains("bg--drift"));

        if (_tips.Length > 0) _tipText.text = _tips[Random.Range(0, _tips.Length)];

        _shownProgress = 0f;
        SetProgress(0f);

        UnityEngine.Cursor.visible = false;
    }

    private IEnumerator FadeIn()
    {
        // display: flex first, then opacity 1 on the next frame, so the transition plays.
        _screen.AddToClassList("loading-root--shown");
        yield return null;

        _screen.AddToClassList("loading-root--visible");
        yield return new WaitForSecondsRealtime(_fadeTime);
    }

    private IEnumerator FadeOut()
    {
        _screen.RemoveFromClassList("loading-root--visible");
        yield return new WaitForSecondsRealtime(_fadeTime);

        _screen.RemoveFromClassList("loading-root--shown");
    }

    private void SetProgress(float target)
    {
        _shownProgress = Mathf.MoveTowards(_shownProgress, target, Time.unscaledDeltaTime * 1.5f);

        float width = Mathf.Lerp(BarEmptyPercent, BarFullPercent, _shownProgress);
        _barFillMask.style.width = Length.Percent(width);
        _percentText.text = Mathf.RoundToInt(_shownProgress * 100f) + "%";
    }
}
