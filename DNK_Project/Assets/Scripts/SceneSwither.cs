using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

public class UiClickSceneLoader : MonoBehaviour, IPointerClickHandler
{
    [Header("Точное название сцены для перехода")]
    public string targetSceneName;

    [Header("Какой кнопкой мыши кликать")]
    public PointerEventData.InputButton mouseButton = PointerEventData.InputButton.Left;

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == mouseButton && !string.IsNullOrEmpty(targetSceneName))
        {
            SceneManager.LoadScene(targetSceneName);
        }
    }
}

