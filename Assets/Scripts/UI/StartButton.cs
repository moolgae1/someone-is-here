using UnityEngine;

public sealed class StartButton : MonoBehaviour
{
    [SerializeField] SceneTransitionManager transitionManager;
    [SerializeField] float blackoutTime = 0.5f;
    [SerializeField] float delay = 0.5f;

    // Button.onClick handles both pointer clicks and keyboard/controller submit.
    public void Play() => transitionManager.LoadScene("SampleScene", true, blackoutTime, delay);
}
