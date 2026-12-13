using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

// Studio intro: "DSAMA CREATIONS presents".
// The sakura flower spins inside its ring, the glow breathes, petals break off the flower
// and drift down with the wind together with petals falling from the sky.
// While it plays, the main menu loads in the background, so there is no black screen after it.
// Any key or mouse click skips it. Put it on the object with the UIDocument (Intro.uxml) in the Intro scene.
[RequireComponent(typeof(UIDocument))]
public class IntroController : MonoBehaviour
{
    private class Petal
    {
        public VisualElement Element;
        public Vector2 Position;
        public Vector2 Velocity;
        public float FallSpeed;
        public float SwayAmount;
        public float SwaySpeed;
        public float SwayOffset;
        public float Rotation;
        public float RotationSpeed;
        public bool FromFlower;
    }

    [Tooltip("Scene that opens after the intro.")]
    [SerializeField] private string _nextScene = "MainMenu";

    [Tooltip("How long the full logo stays on screen before the fade out, in seconds.")]
    [SerializeField] private float _holdTime = 2.8f;

    [Tooltip("Fade time, in seconds. Match it with .intro-fader in Intro.uss.")]
    [SerializeField] private float _fadeTime = 0.6f;

    [Header("Flower")]
    [Tooltip("Spin speed right after the flower appears, degrees per second.")]
    [SerializeField] private float _flowerStartSpin = 360f;

    [Tooltip("Calm spin speed it slows down to, degrees per second.")]
    [SerializeField] private float _flowerCalmSpin = 18f;

    [Tooltip("How fast the spin slows down. Bigger = calms down sooner.")]
    [SerializeField] private float _spinSlowdown = 2f;

    [Tooltip("Seconds between two petals breaking off the flower.")]
    [SerializeField] private Vector2 _petalBreakInterval = new Vector2(0.25f, 0.6f);

    [Header("Sky petals")]
    [SerializeField] private int _skyPetalCount = 18;
    [SerializeField] private Vector2 _petalSizeRange = new Vector2(18f, 38f);
    [SerializeField] private Vector2 _fallSpeedRange = new Vector2(40f, 95f);

    [Tooltip("Wind to the right, pixels per second.")]
    [SerializeField] private float _wind = 25f;

    private readonly List<Petal> _petals = new List<Petal>();

    private VisualElement _root;
    private VisualElement _petalLayer;
    private VisualElement _fader;
    private VisualElement _mark;
    private VisualElement _flower;
    private VisualElement _glow;
    private AsyncOperation _nextSceneLoad;

    private bool _isReady;
    private bool _skipRequested;
    private bool _isLeaving;
    private bool _flowerVisible;
    private float _flowerAngle;
    private float _flowerSpin;
    private float _nextBreakTime;

    private void Start()
    {
        UIDocument document = GetComponent<UIDocument>();

        if (document.panelSettings == null || document.visualTreeAsset == null)
        {
            Debug.LogError("IntroController: UIDocument needs Panel Settings and Source Asset (Intro.uxml).", this);
            SceneManager.LoadScene(_nextScene);
            return;
        }

        _root = document.rootVisualElement;
        _petalLayer = _root.Q("PetalLayer");
        _fader = _root.Q("Fader");
        _mark = _root.Q("Mark");
        _flower = _root.Q("MarkFlower");
        _glow = _root.Q("MarkGlow");
        _isReady = true;

        UnityEngine.Cursor.visible = false;

        // Load the menu in the background while the intro plays.
        Application.backgroundLoadingPriority = ThreadPriority.Low;
        _nextSceneLoad = SceneManager.LoadSceneAsync(_nextScene);
        _nextSceneLoad.allowSceneActivation = false;

        for (int i = 0; i < _skyPetalCount; i++) SpawnSkyPetal(true);

        StartCoroutine(PlayIntro());
    }

    private void Update()
    {
        if (!_isReady) return;

        float dt = Time.unscaledDeltaTime;

        UpdateFlower(dt);
        UpdatePetals(dt);

        if (!_isLeaving && WasSkipPressed()) _skipRequested = true;
    }

    // ---------- Timeline ----------

    private IEnumerator PlayIntro()
    {
        yield return null;

        _fader.AddToClassList("intro-fader--clear");
        yield return new WaitForSecondsRealtime(0.5f);

        // Each step removes the "--hidden" class, and USS animates the element.
        Reveal("Mark", "intro-mark--hidden");
        _flowerVisible = true;
        _flowerSpin = _flowerStartSpin;
        _nextBreakTime = Time.unscaledTime + 0.6f;
        yield return WaitOrSkip(0.7f);

        Reveal("Wordmark", "intro-word--hidden");
        yield return WaitOrSkip(0.45f);

        Reveal("Line", "intro-line--hidden");
        yield return WaitOrSkip(0.35f);

        Reveal("Presents", "intro-presents--hidden");
        Reveal("Credit", "intro-credit--hidden");
        yield return WaitOrSkip(_holdTime);

        yield return Leave();
    }

    private IEnumerator Leave()
    {
        _isLeaving = true;

        _fader.RemoveFromClassList("intro-fader--clear");
        yield return new WaitForSecondsRealtime(_fadeTime);

        // Wait until the menu is loaded (usually it already is).
        while (_nextSceneLoad.progress < 0.9f) yield return null;

        Application.backgroundLoadingPriority = ThreadPriority.Normal;
        _nextSceneLoad.allowSceneActivation = true;
    }

    // Waits, but stops early if the player pressed a key.
    private IEnumerator WaitOrSkip(float seconds)
    {
        for (float t = 0f; t < seconds && !_skipRequested; t += Time.unscaledDeltaTime) yield return null;
    }

    private void Reveal(string elementName, string hiddenClass)
    {
        VisualElement element = _root.Q(elementName);
        if (element != null) element.RemoveFromClassList(hiddenClass);
    }

    private static bool WasSkipPressed()
    {
        bool key = Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame;
        bool click = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
        return key || click;
    }

    // ---------- Flower: spin, glow and breaking petals ----------

    private void UpdateFlower(float dt)
    {
        // Fast spin at the start that smoothly calms down.
        _flowerSpin = Mathf.Lerp(_flowerSpin, _flowerCalmSpin, 1f - Mathf.Exp(-_spinSlowdown * dt));
        _flowerAngle += _flowerSpin * dt;
        _flower.style.rotate = new Rotate(new Angle(_flowerAngle, AngleUnit.Degree));

        // Glow breathes slowly.
        float breath = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 2.2f);
        _glow.style.opacity = _flowerVisible ? breath : 0f;
        _glow.style.scale = new Scale(Vector2.one * (0.95f + 0.1f * breath));

        if (!_flowerVisible || Time.unscaledTime < _nextBreakTime) return;

        _nextBreakTime = Time.unscaledTime + Random.Range(_petalBreakInterval.x, _petalBreakInterval.y);
        SpawnFlowerPetal();
    }

    // ---------- Petals ----------

    private void SpawnSkyPetal(bool anywhere)
    {
        Petal petal = CreatePetal(Random.Range(_petalSizeRange.x, _petalSizeRange.y));

        petal.Position = anywhere ? new Vector2(Random.Range(0f, 1920f), Random.Range(-100f, 1080f)) : new Vector2(Random.Range(-100f, 1920f), -50f);
        petal.FallSpeed = Random.Range(_fallSpeedRange.x, _fallSpeedRange.y);
    }

    // A petal breaks off the edge of the spinning flower and flies out, then the wind takes it.
    private void SpawnFlowerPetal()
    {
        Rect bounds = _mark.worldBound;
        if (bounds.width <= 0f) return;

        Vector2 center = _petalLayer.WorldToLocal(bounds.center);
        float radius = bounds.width * 0.26f;
        float angle = Random.Range(0f, Mathf.PI * 2f);
        Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

        Petal petal = CreatePetal(Random.Range(24f, 36f));
        petal.FromFlower = true;
        petal.Position = center + direction * radius - Vector2.one * 15f;

        // Thrown out along the spin, a little upward.
        Vector2 spinDirection = new Vector2(-direction.y, direction.x);
        petal.Velocity = direction * Random.Range(60f, 120f) + spinDirection * Random.Range(40f, 90f) + Vector2.down * 40f;
        petal.FallSpeed = Random.Range(55f, 90f);
        petal.Element.style.opacity = 1f;
    }

    private Petal CreatePetal(float size)
    {
        VisualElement element = new VisualElement();
        element.AddToClassList("intro-petal");
        element.pickingMode = PickingMode.Ignore;
        element.style.width = size;
        element.style.height = size;
        element.style.opacity = Mathf.InverseLerp(_petalSizeRange.x, _petalSizeRange.y, size) * 0.5f + 0.4f;
        _petalLayer.Add(element);

        Petal petal = new Petal
        {
            Element = element,
            SwayAmount = Random.Range(20f, 60f),
            SwaySpeed = Random.Range(0.6f, 1.4f),
            SwayOffset = Random.Range(0f, 10f),
            Rotation = Random.Range(0f, 360f),
            RotationSpeed = Random.Range(-120f, 120f)
        };

        _petals.Add(petal);
        return petal;
    }

    private void UpdatePetals(float dt)
    {
        float width = _petalLayer.resolvedStyle.width;
        float height = _petalLayer.resolvedStyle.height;
        if (float.IsNaN(width) || width <= 0f) return;

        float time = Time.unscaledTime;

        for (int i = _petals.Count - 1; i >= 0; i--)
        {
            Petal petal = _petals[i];

            // The throw from the flower fades away, then the petal just falls with the wind.
            petal.Velocity = Vector2.Lerp(petal.Velocity, Vector2.zero, 1f - Mathf.Exp(-1.5f * dt));
            petal.Position += (petal.Velocity + new Vector2(_wind, petal.FallSpeed)) * dt;
            petal.Rotation += petal.RotationSpeed * dt;

            bool offScreen = petal.Position.y > height + 60f || petal.Position.x > width + 60f;

            if (offScreen && petal.FromFlower)
            {
                petal.Element.RemoveFromHierarchy();
                _petals.RemoveAt(i);
                continue;
            }

            if (offScreen)
            {
                petal.Position = new Vector2(Random.Range(-150f, width), -50f);
            }

            float sway = Mathf.Sin(time * petal.SwaySpeed + petal.SwayOffset) * petal.SwayAmount;

            petal.Element.style.left = petal.Position.x + sway;
            petal.Element.style.top = petal.Position.y;
            petal.Element.style.rotate = new Rotate(new Angle(petal.Rotation, AngleUnit.Degree));
        }
    }
}
