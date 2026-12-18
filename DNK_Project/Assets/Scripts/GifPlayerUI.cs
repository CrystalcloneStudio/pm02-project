using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

public class GifPlayerUI : MonoBehaviour
{
    [Header("Настройки анимации")]
    [Tooltip("Папка с кадрами внутри папки Resources")]
    public string folderPath = "MainMenuBack";

    [Tooltip("Скорость воспроизведения (кадров в секунду)")]
    public float framesPerSecond = 12f;

    [Tooltip("Зациклить анимацию")]
    public bool loop = true;

    private Image imageComponent;
    private Sprite[] frames;
    private int currentFrame = 0;
    private float timer = 0f;

    void Start()
    {
        imageComponent = GetComponent<Image>();
        if (imageComponent == null)
        {
            Debug.LogError("На объекте нет компонента Image!");
            return;
        }

        // Загружаем все спрайты из папки Resources/MainMenuBack
        frames = Resources.LoadAll<Sprite>(folderPath);

        if (frames == null || frames.Length == 0)
        {
            Debug.LogError($"Не удалось загрузить кадры из Resources/{folderPath}. Убедитесь, что папка называется Resources и кадры имеют тип Sprite.");
            return;
        }

        // Сортируем кадры по имени (0, 1, 2...), чтобы порядок был правильным
        System.Array.Sort(frames, (a, b) =>
            int.Parse(a.name).CompareTo(int.Parse(b.name))
        );

        // Устанавливаем первый кадр
        imageComponent.sprite = frames[0];
    }

    void Update()
    {
        if (frames == null || frames.Length == 0) return;

        timer += Time.deltaTime;
        float frameDuration = 1f / framesPerSecond;

        if (timer >= frameDuration)
        {
            timer -= frameDuration;
            currentFrame++;

            if (currentFrame >= frames.Length)
            {
                if (loop)
                {
                    currentFrame = 0;
                }
                else
                {
                    currentFrame = frames.Length - 1;
                }
            }

            imageComponent.sprite = frames[currentFrame];
        }
    }
}