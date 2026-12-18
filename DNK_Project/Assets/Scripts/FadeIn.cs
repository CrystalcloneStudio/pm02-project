using UnityEngine;
using UnityEngine.UI;
using System.Collections;

public class FadeIn : MonoBehaviour
{
    [Header("Настройки появления")]
    [Tooltip("Изображение чёрного экрана")]
    public Image blackScreen;

    [Tooltip("Длительность исчезновения в секундах")]
    public float fadeDuration = 2f;

    void Start()
    {
        if (blackScreen == null)
        {
            Debug.LogError("Black Screen не назначен!");
            return;
        }

        // Убедимся, что экран полностью чёрный в начале
        Color color = blackScreen.color;
        color.a = 1f;
        blackScreen.color = color;

        // Запускаем плавное исчезновение
        StartCoroutine(FadeOut());
    }

    IEnumerator FadeOut()
    {
        float elapsed = 0f;

        while (elapsed < fadeDuration)
        {
            elapsed += Time.deltaTime;
            float alpha = Mathf.Lerp(1f, 0f, elapsed / fadeDuration);

            Color color = blackScreen.color;
            color.a = alpha;
            blackScreen.color = color;

            yield return null;
        }

        // Гарантированно делаем экран прозрачным в конце
        Color finalColor = blackScreen.color;
        finalColor.a = 0f;
        blackScreen.color = finalColor;
        Destroy(blackScreen);

        // Можно отключить объект, чтобы он не мешал
        blackScreen.gameObject.SetActive(false);
    }
}