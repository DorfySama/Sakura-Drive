using System;
using UnityEngine;
using UnityEngine.UIElements;

// Logic of the settings window (Settings.uxml). It is not a MonoBehaviour:
// the HUD and the main menu create it and give it the settings root element.
public class SettingsPanel
{
    // One volume slider with its number and colored fill.
    private class VolumeSlider
    {
        public Slider Slider;
        public Label Value;
        public VisualElement Fill;
        public Func<float> Get;
    }

    private readonly VisualElement _root;
    private readonly VolumeSlider _music;
    private readonly VolumeSlider _sound;
    private readonly Label _cameraValue;
    private readonly Label _skyValue;
    private readonly Label _qualityValue;
    private readonly Button _qualityLeft;
    private readonly Button _qualityRight;

    // Fired when the player presses Back.
    public event Action Closed;

    public bool IsOpen => !_root.ClassListContains("hidden");

    public SettingsPanel(VisualElement root)
    {
        _root = root;

        _music = CreateVolumeSlider(root, "MusicSlider", "MusicValue", () => GameSettings.MusicVolume, GameSettings.SetMusicVolume);
        _sound = CreateVolumeSlider(root, "SoundSlider", "SoundValue", () => GameSettings.SoundVolume, GameSettings.SetSoundVolume);

        _cameraValue = root.Q<Label>("CameraValue");
        _skyValue = root.Q<Label>("SkyValue");
        _qualityValue = root.Q<Label>("QualityValue");
        _qualityLeft = root.Q<Button>("BtnQualityLeft");
        _qualityRight = root.Q<Button>("BtnQualityRight");

        root.Q<Button>("BtnCameraLeft").clicked += () => GameSettings.ChangeCameraMode(-1);
        root.Q<Button>("BtnCameraRight").clicked += () => GameSettings.ChangeCameraMode(1);
        root.Q<Button>("BtnSkyLeft").clicked += () => GameSettings.ChangeSky(-1);
        root.Q<Button>("BtnSkyRight").clicked += () => GameSettings.ChangeSky(1);
        _qualityLeft.clicked += () => GameSettings.ChangeQuality(-1);
        _qualityRight.clicked += () => GameSettings.ChangeQuality(1);
        root.Q<Button>("BtnSettingsBack").clicked += Close;

        GameSettings.Changed += Refresh;
        Refresh();
    }

    public void Open()
    {
        Refresh();
        _root.RemoveFromClassList("hidden");
    }

    public void Close()
    {
        _root.AddToClassList("hidden");
        Closed?.Invoke();
    }

    // Call this when the owner is destroyed, so the static event does not keep it alive.
    public void Dispose()
    {
        GameSettings.Changed -= Refresh;
    }

    private static VolumeSlider CreateVolumeSlider(VisualElement root, string sliderName, string valueName, Func<float> get, Action<float> set)
    {
        VolumeSlider volume = new VolumeSlider
        {
            Slider = root.Q<Slider>(sliderName),
            Value = root.Q<Label>(valueName),
            Fill = new VisualElement(),
            Get = get
        };

        // Colored fill inside the slider track (UI Toolkit sliders have no fill by default).
        volume.Fill.AddToClassList("settings-slider__fill");
        volume.Fill.pickingMode = PickingMode.Ignore;
        volume.Slider.Q(className: "unity-base-slider__tracker").Add(volume.Fill);

        volume.Slider.RegisterValueChangedCallback(evt => set(evt.newValue / 100f));

        return volume;
    }

    private static void RefreshVolume(VolumeSlider volume)
    {
        float percent = volume.Get() * 100f;

        volume.Slider.SetValueWithoutNotify(percent);
        volume.Value.text = Mathf.RoundToInt(percent).ToString();
        volume.Fill.style.width = Length.Percent(percent);
    }

    private void Refresh()
    {
        RefreshVolume(_music);
        RefreshVolume(_sound);

        _cameraValue.text = GameSettings.CameraModeName;
        _skyValue.text = GameSettings.SkyName;
        _qualityValue.text = GameSettings.QualityName.ToUpperInvariant();
        _qualityLeft.SetEnabled(!GameSettings.IsLowestQuality);
        _qualityRight.SetEnabled(!GameSettings.IsHighestQuality);
    }
}
