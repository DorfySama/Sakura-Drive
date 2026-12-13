using UnityEngine;
using UnityEngine.SceneManagement;

// Opens any scene behind the loading screen: SceneLoader.Load("Game").
// The loading screen is a prefab (Assets/Resources/LoadingScreen.prefab) that lives above all scenes,
// so there is never a black frame between the old scene and the new one.
public static class SceneLoader
{
    private const string PrefabPath = "LoadingScreen";

    private static LoadingController _screen;

    public static bool IsLoading => _screen != null && _screen.IsBusy;

    // Creates the loading screen in advance (hidden), so the first Load() has no hitch.
    public static void Prepare()
    {
        if (_screen != null) return;

        LoadingController prefab = Resources.Load<LoadingController>(PrefabPath);

        if (prefab == null)
        {
            Debug.LogError("SceneLoader: put the loading screen prefab at Assets/Resources/LoadingScreen.prefab.");
            return;
        }

        _screen = Object.Instantiate(prefab);
        _screen.name = "LoadingScreen";
    }

    public static void Load(string sceneName)
    {
        if (IsLoading) return;

        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError($"SceneLoader: scene '{sceneName}' is not in File > Build Profiles > Scene List.");
            return;
        }

        // Undo the pause, in case we leave from the pause menu.
        Time.timeScale = 1f;
        AudioListener.pause = false;

        Prepare();

        if (_screen == null)
        {
            SceneManager.LoadScene(sceneName);
            return;
        }

        _screen.Begin(sceneName);
    }
}
