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

            yield return SceneManager.LoadSceneAsync(sceneName);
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

    private void FinishTransition()
    {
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