using UnityEngine;
using UnityEngine.EventSystems;

public class StartButton : MonoBehaviour, IPointerClickHandler
{
    [SerializeField] private SceneTransitionManager transitionManager;
    [SerializeField] private float blackoutTime = 0.5f;
    [SerializeField] private float delay = 0.5f;
    
    public void OnPointerClick(PointerEventData eventData) 
    {
        if (eventData.button == PointerEventData.InputButton.Left) 
        {
            transitionManager.LoadScene("SampleScene", true, blackoutTime, delay);
        }
    }
}
