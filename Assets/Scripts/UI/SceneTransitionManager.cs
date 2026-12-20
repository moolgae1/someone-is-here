using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;
using UnityEngine.EventSystems;

public class SceneTransitionManager : MonoBehaviour
{
    private bool isTransitioning = false;
    [SerializeField] private SpriteRenderer curtainPrefab;
    private SpriteRenderer curtain;
    private EventSystem blockedEventSystem;


    private IEnumerator Transition(string sceneName, bool blackout, float duration, float delay)
    {
        try
        {
            if (blackout)
            {
                curtain = Instantiate(curtainPrefab);
                // Match the full camera viewport, including the margins on wide screens.
                var camera = Camera.main;
                if (camera && camera.orthographic && curtain.sprite)
                {
                    Vector2 size = curtain.sprite.bounds.size;
                    float height = 2 * camera.orthographicSize;
                    curtain.transform.localScale = new Vector3(height * camera.aspect / size.x, height / size.y, 1);
                    curtain.transform.position = camera.ViewportToWorldPoint(new Vector3(.5f, .5f, 1));
                }
                Color color = curtain.color;
                float startAlpha = color.a;
                float elapsed = 0f;

                while (elapsed < duration)
                {
                    color.a = Mathf.Lerp(startAlpha, 1f, elapsed / duration);
                    curtain.color = color;
                    yield return null;
                    elapsed += Time.unscaledDeltaTime;
                }

                color.a = 1f;
                curtain.color = color;
                yield return null;
            }

            if (delay > 0f)
                yield return new WaitForSecondsRealtime(delay);

            // Loading card over the black curtain. Hold the new scene until the bar has filled.
            loading = true;
            loadProgress = 0f;
            var load = SceneManager.LoadSceneAsync(sceneName);
            load.allowSceneActivation = false;
            float shown = 0f;
            while (load.progress < .9f || shown < minimumLoadingSeconds)
            {
                shown += Time.unscaledDeltaTime;
                float target = Mathf.Min(load.progress / .9f, shown / minimumLoadingSeconds);
                loadProgress = Mathf.MoveTowards(loadProgress, target, Time.unscaledDeltaTime * 1.5f);
                yield return null;
            }
            loadProgress = 1f;
            yield return null;
            load.allowSceneActivation = true;
            while (!load.isDone) yield return null;
        }
        finally
        {
            FinishTransition();
        }
    }

    public void LoadScene(string sceneName, bool blackout, float blackoutTime, float delay)
    {
        if (isTransitioning) return;
        if (blackout && curtainPrefab == null)
        {
            Debug.LogError("Curtain Prefab을 연결해 주세요.", this);
            return;
        }

        isTransitioning = true;
        blockedEventSystem = EventSystem.current;
        if (blockedEventSystem != null && blockedEventSystem.enabled)
            blockedEventSystem.enabled = false;
        else
            blockedEventSystem = null;

        StartCoroutine(Transition(sceneName, blackout, blackoutTime, delay));
    }

    [SerializeField] private float minimumLoadingSeconds = 1.2f;
    [SerializeField] private string loadingTitle = "여기 사람 있어요";
    [SerializeField] private string[] loadingTips =
    {
        "유령은 문을 열 수 없다. 흔들 수 있을 뿐이다.",
        "사람들은 서로에게 반응한다. 첫 도미노만 밀면 된다.",
        "자정이 되면 밤은 처음으로 돌아간다.",
    };
    private bool loading;
    private float loadProgress;
    private int tip = -1;
    private Font loadingFont;
    private GUIStyle loadingBig, loadingSmall;

    private static void Round(Rect r, Color c, float radius) =>
        GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, 0, radius);

    private void OnGUI()
    {
        if (!loading) return;
        if (tip < 0) tip = loadingTips.Length > 0 ? Random.Range(0, loadingTips.Length) : 0;
        if (!loadingFont) loadingFont = Resources.Load<Font>("Party/Jua-Regular");
        loadingBig ??= new GUIStyle(GUI.skin.label) { font = loadingFont, fontSize = 30, alignment = TextAnchor.MiddleCenter, wordWrap = false };
        loadingSmall ??= new GUIStyle(GUI.skin.label) { font = loadingFont, fontSize = 15, alignment = TextAnchor.MiddleCenter, wordWrap = true };
        var matrix = GUI.matrix;
        float scale = Mathf.Min(Screen.width / 960f, Screen.height / 540f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
        float w = Screen.width / scale, h = Screen.height / scale;
        GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0, Color.black, 0, 0);
        loadingBig.normal.textColor = new Color32(255, 239, 144, 255);
        GUI.Label(new Rect(0, h / 2 - 78, w, 44), loadingTitle, loadingBig);
        // Round bar in the game's wine and amber.
        var bar = new Rect(w / 2 - 150, h / 2 - 8, 300, 16);
        Round(new Rect(bar.x - 3, bar.y - 3, bar.width + 6, bar.height + 6), new Color32(26, 13, 24, 255), 11);
        Round(bar, new Color32(66, 38, 58, 255), 8);
        if (loadProgress > .03f) Round(new Rect(bar.x, bar.y, bar.width * loadProgress, bar.height), new Color32(255, 208, 92, 255), 8);
        loadingSmall.normal.textColor = new Color32(255, 186, 150, 255);
        GUI.Label(new Rect(0, h / 2 + 18, w, 22), $"불러오는 중  {Mathf.RoundToInt(loadProgress * 100)}%", loadingSmall);
        loadingSmall.normal.textColor = new Color32(190, 170, 186, 255);
        if (loadingTips.Length > 0) GUI.Label(new Rect(w / 2 - 260, h / 2 + 58, 520, 44), loadingTips[tip], loadingSmall);
        GUI.matrix = matrix;
    }

    private void FinishTransition()
    {
        loading = false;
        if (blockedEventSystem != null)
            blockedEventSystem.enabled = true;
        blockedEventSystem = null;
        isTransitioning = false;
        if (curtain != null)
        {
            Destroy(curtain.gameObject);
            curtain = null;
        }
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        FinishTransition();
    }
}