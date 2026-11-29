using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// The main menu: Play and Quit buttons over a dark, slowly drifting view of the corridor.
/// </summary>
public class MainMenu : MonoBehaviour
{
    [SerializeField] private string gameSceneName = "Game";
    [SerializeField] private Button playButton;
    [SerializeField] private Button quitButton;
    [SerializeField] private Transform menuCamera;   // slowly sways for atmosphere
    [SerializeField] private Image fadeImage;        // black image used to fade out when Play is pressed

    private Vector3 cameraStartPos;
    private Quaternion cameraStartRot;
    private bool loading;

    private void Start()
    {
        Time.timeScale = 1f;
        QualitySettings.vSyncCount = 1; // evenly paced frames = smooth
        AudioListener.pause = false;
        FlickerLight.GlobalFlickerBoost = 0f; // reset the horror flicker from the last game
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (playButton != null) playButton.onClick.AddListener(OnPlay);
        if (quitButton != null) quitButton.onClick.AddListener(OnQuit);

        if (menuCamera != null)
        {
            cameraStartPos = menuCamera.position;
            cameraStartRot = menuCamera.rotation;
        }
        if (fadeImage != null)
        {
            fadeImage.color = Color.black;
            StartCoroutine(Fade(0f, 2f)); // fade in from black
        }
    }

    private void Update()
    {
        // Slow, uneasy drift - like someone standing very still in the dark.
        if (menuCamera == null) return;
        float t = Time.time;
        menuCamera.position = cameraStartPos + new Vector3(0f, Mathf.Sin(t * 0.5f) * 0.03f, Mathf.Sin(t * 0.23f) * 0.12f);
        menuCamera.rotation = cameraStartRot * Quaternion.Euler(Mathf.Sin(t * 0.31f) * 0.8f, Mathf.Sin(t * 0.17f) * 2.5f, Mathf.Sin(t * 0.4f) * 0.6f);
    }

    private void OnPlay()
    {
        if (loading) return;
        loading = true;
        StartCoroutine(PlayRoutine());
    }

    private IEnumerator PlayRoutine()
    {
        if (fadeImage != null) yield return Fade(1f, 1f);
        SceneManager.LoadScene(gameSceneName);
    }

    private void OnQuit()
    {
        Application.Quit();
#if UNITY_EDITOR
        // Application.Quit does nothing inside the editor, so stop Play mode instead.
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }

    private IEnumerator Fade(float targetAlpha, float duration)
    {
        Color start = fadeImage.color;
        Color end = new Color(0f, 0f, 0f, targetAlpha);
        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / duration;
            fadeImage.color = Color.Lerp(start, end, t);
            yield return null;
        }
        fadeImage.color = end;
        fadeImage.raycastTarget = targetAlpha > 0.5f; // don't block button clicks when transparent
    }
}
