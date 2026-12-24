using System.Collections.Generic;
using UnityEngine;

public class BioLabController : MonoBehaviour
{
    public DnaPolymeraseVisualizer dnaVisualizer;
    public ProteinFoldingVisualizer proteinVisualizer;

    private enum Mode { DnaPolymerase, ProteinFolding }
    private Mode currentMode = Mode.DnaPolymerase;

    private float yaw = 25f;
    private float pitch = 15f;
    private float distance = 22f;
    private Vector3 currentLookTarget = Vector3.zero;
    private Vector3 manualPanOffset = Vector3.zero;
    private bool followReplicationFork = true;
    private bool show3DLabels = true;
    private bool showEverySphereLabel = true;
    private float deltaTime;

    private GUIStyle labelBoxStyle;
    private GUIStyle nodeBadgeStyle;
    private GUIStyle descBoxStyle;
    private readonly Dictionary<Color, Texture2D> swatchTextures = new();

    private void Start()
    {
        SwitchMode(Mode.DnaPolymerase);
    }

    private void LateUpdate()
    {
        deltaTime += (Time.unscaledDeltaTime - deltaTime) * 0.1f;
        UpdateCameraTarget();
        HandleCameraControls();
    }

    private void SwitchMode(Mode mode)
    {
        currentMode = mode;
        manualPanOffset = Vector3.zero;

        if (mode == Mode.DnaPolymerase)
        {
            proteinVisualizer.ClearExisting();
            proteinVisualizer.gameObject.SetActive(false);

            dnaVisualizer.gameObject.SetActive(true);
            dnaVisualizer.BuildScene();

            yaw = 20f;
            pitch = 12f;
            distance = 16f;
            currentLookTarget = dnaVisualizer.CurrentForkWorldPos;
        }
        else
        {
            dnaVisualizer.ClearExisting();
            dnaVisualizer.gameObject.SetActive(false);

            proteinVisualizer.gameObject.SetActive(true);
            proteinVisualizer.BuildScene();

            yaw = 0f;
            pitch = 18f;
            distance = 18f;
            currentLookTarget = CalculateHierarchyCenter(proteinVisualizer.transform);
        }
    }

    private void UpdateCameraTarget()
    {
        Vector3 desiredTarget;
        if (currentMode == Mode.DnaPolymerase)
        {
            desiredTarget = followReplicationFork
                ? dnaVisualizer.CurrentForkWorldPos
                : CalculateHierarchyCenter(dnaVisualizer.transform);
        }
        else
        {
            desiredTarget = CalculateHierarchyCenter(proteinVisualizer.transform);
        }

        currentLookTarget = Vector3.Lerp(currentLookTarget, desiredTarget + manualPanOffset, Time.deltaTime * 6f);
    }

    private Vector3 CalculateHierarchyCenter(Transform root)
    {
        var renderers = root.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return root.position;

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            if (renderers[i].gameObject.activeInHierarchy)
                bounds.Encapsulate(renderers[i].bounds);
        }
        return bounds.center;
    }

    private void HandleCameraControls()
    {
        if (Camera.main == null) return;

        if (Input.GetMouseButton(1) || (Input.GetMouseButton(0) && Input.mousePosition.x > 340 && Input.mousePosition.x < Screen.width - 280))
        {
            yaw += Input.GetAxis("Mouse X") * 4f;
            pitch -= Input.GetAxis("Mouse Y") * 4f;
            pitch = Mathf.Clamp(pitch, -80f, 80f);
        }

        if (Input.GetMouseButton(2))
        {
            Vector3 right = Camera.main.transform.right;
            Vector3 up = Camera.main.transform.up;
            manualPanOffset -= (right * Input.GetAxis("Mouse X") + up * Input.GetAxis("Mouse Y")) * (distance * 0.04f);
        }

        float scroll = Input.GetAxis("Mouse ScrollWheel");
        if (Mathf.Abs(scroll) > 0.001f)
            distance = Mathf.Clamp(distance - scroll * 12f, 4f, 60f);

        Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
        Camera.main.transform.position = currentLookTarget + rot * new Vector3(0f, 0f, -distance);
        Camera.main.transform.LookAt(currentLookTarget);
    }
    private void InitStyles()
    {
        if (labelBoxStyle == null)
        {
            Texture2D bg = new Texture2D(1, 1);
            bg.SetPixel(0, 0, new Color(0.08f, 0.10f, 0.14f, 0.85f));
            bg.Apply();

            labelBoxStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            labelBoxStyle.normal.background = bg;
            labelBoxStyle.normal.textColor = Color.white;
        }

        if (nodeBadgeStyle == null)
        {
            Texture2D badgeBg = new Texture2D(1, 1);
            badgeBg.SetPixel(0, 0, new Color(0f, 0f, 0f, 0.65f));
            badgeBg.Apply();

            nodeBadgeStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            nodeBadgeStyle.normal.background = badgeBg;
            nodeBadgeStyle.normal.textColor = new Color(1f, 0.96f, 0.75f);
        }

        if (descBoxStyle == null)
        {
            descBoxStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                wordWrap = true
            };
            descBoxStyle.normal.textColor = new Color(0.92f, 0.95f, 1f);
        }
    }

    private Texture2D GetSwatch(Color c)
    {
        if (!swatchTextures.TryGetValue(c, out Texture2D tex))
        {
            tex = new Texture2D(1, 1);
            tex.SetPixel(0, 0, c);
            tex.Apply();
            swatchTextures[c] = tex;
        }
        return tex;
    }

    private void DrawWorldLabel(Vector3 worldPos, string text, Vector2 pixelOffset)
    {
        if (Camera.main == null || string.IsNullOrEmpty(text)) return;
        Vector3 screenPos = Camera.main.WorldToScreenPoint(worldPos);
        if (screenPos.z <= 0f) return;

        float guiX = screenPos.x + pixelOffset.x;
        float guiY = Screen.height - screenPos.y + pixelOffset.y;

        GUIContent content = new GUIContent(text);
        Vector2 size = labelBoxStyle.CalcSize(content);
        size.x += 14f;
        size.y += 6f;

        GUI.Box(new Rect(guiX - size.x * 0.5f, guiY - size.y * 0.5f, size.x, size.y), content, labelBoxStyle);
    }

    private void DrawNodeBadge(Vector3 worldPos, string text)
    {
        if (Camera.main == null || string.IsNullOrEmpty(text)) return;
        Vector3 screenPos = Camera.main.WorldToScreenPoint(worldPos + Vector3.up * 0.42f);
        if (screenPos.z <= 0f || screenPos.z > 42f) return;

        float guiX = screenPos.x;
        float guiY = Screen.height - screenPos.y;

        GUI.Label(new Rect(guiX - 11f, guiY - 9f, 22f, 18f), text, nodeBadgeStyle);
    }

    private void DrawAll3DLabels()
    {
        if (showEverySphereLabel)
        {
            if (currentMode == Mode.DnaPolymerase)
            {
                foreach (var item in dnaVisualizer.GetAllNucleotideLabels())
                    DrawNodeBadge(item.pos, item.label);
            }
            else
            {
                foreach (var item in proteinVisualizer.GetAllResidueLabels())
                    DrawNodeBadge(item.pos, item.label);
            }
        }

        if (!show3DLabels) return;

        if (currentMode == Mode.DnaPolymerase)
        {
            DrawWorldLabel(dnaVisualizer.CurrentForkWorldPos, "Фермент ДНК-полимераза\n(вилка репликации)", new Vector2(0, -52));
            DrawWorldLabel(dnaVisualizer.Strand0LabelPos, "Материнская цепь ДНК (3' → 5')", new Vector2(-125, -28));
            DrawWorldLabel(dnaVisualizer.Strand1LabelPos, "Комплементарная цепь ДНК", new Vector2(125, -28));
            DrawWorldLabel(dnaVisualizer.UnwoundHBondPos, "Двойная спираль\n(водородные связи)", new Vector2(105, 22));

            if (dnaVisualizer.TryGetActiveFreeNucleotide(out Vector3 freePos, out string freeLabel))
                DrawWorldLabel(freePos, freeLabel, new Vector2(85, -28));
        }
        else
        {
            DrawWorldLabel(proteinVisualizer.NTerminusPos, "N-конец (начало полипептида)", new Vector2(-95, -34));
            DrawWorldLabel(proteinVisualizer.CTerminusPos, "C-конец (окончание цепи)", new Vector2(95, -34));
            DrawWorldLabel(proteinVisualizer.MidResiduePos, proteinVisualizer.MidResidueLabel + "\n(пептидный остов Cα)", new Vector2(0, 42));
        }
    }
    private string GetCurrentProcessDescription()
    {
        if (currentMode == Mode.DnaPolymerase)
        {
            float p = dnaVisualizer.progress;
            if (p < 0.25f)
                return "ЭТАП 1 (Инициация):\nФермент ДНК-полимераза связывается с началом спирали. Водородные связи между парами оснований начинают разрываться.";
            if (p < 0.75f)
                return "ЭТАП 2 (Элонгация):\nВилка репликации движется вдоль ДНК. Цепи расходятся, а свободные нуклеотиды подлетают и присоединяются по правилу комплементарности (A=T, G≡C).";
            return "ЭТАП 3 (Завершение):\nРепликация подходит к концу цепи, формируются две дочерние молекулы ДНК.";
        }
        else
        {
            float p = proteinVisualizer.progress;
            if (p < 0.20f)
                return "ЭТАП 1 (Развёрнутая цепь):\nЛинейная первичная структура полипептидной цепи, только что синтезированной на рибосоме.";
            if (p < 0.80f)
                return "ЭТАП 2 (Коллапс и сворачивание):\nВолнообразное формирование вторичной и третичной структуры (α-спирали) за счёт гидрофобных и электростатических взаимодействий.";
            return "ЭТАП 3 (Нативная конформация):\nБелок принял компактную функциональную 3D-форму из координат PDB-файла.";
        }
    }

    private void DrawLegendRow(Color color, string title)
    {
        GUILayout.BeginHorizontal();
        Rect r = GUILayoutUtility.GetRect(16, 16, GUILayout.Width(16), GUILayout.Height(16));
        GUI.DrawTexture(r, GetSwatch(color));
        GUILayout.Space(6);
        GUILayout.Label(title);
        GUILayout.EndHorizontal();
        GUILayout.Space(2);
    }

    private void DrawColorLegend()
    {
        float panelWidth = 265f;
        float panelHeight = currentMode == Mode.DnaPolymerase ? 215f : 235f;
        float x = Screen.width - panelWidth - 15f;

        GUI.Box(new Rect(x, 15f, panelWidth, panelHeight), "Цветовая легенда");
        GUILayout.BeginArea(new Rect(x + 12f, 45f, panelWidth - 24f, panelHeight - 40f));

        if (currentMode == Mode.DnaPolymerase)
        {
            DrawLegendRow(new Color(0.20f, 0.60f, 0.95f), "A — Аденин (пара с T)");
            DrawLegendRow(new Color(0.95f, 0.35f, 0.25f), "T — Тимин (пара с A)");
            DrawLegendRow(new Color(0.30f, 0.80f, 0.35f), "G — Гуанин (пара с C)");
            DrawLegendRow(new Color(0.85f, 0.75f, 0.20f), "C — Цитозин (пара с G)");
            DrawLegendRow(new Color(0.75f, 0.75f, 0.80f), "Сахаро-фосфатный остов");
            DrawLegendRow(new Color(0.95f, 0.95f, 1.00f), "Водородные связи");
            DrawLegendRow(new Color(0.55f, 0.35f, 0.85f), "Фермент ДНК-полимераза");
        }
        else
        {
            DrawLegendRow(new Color(0.85f, 0.65f, 0.20f), "Гидрофобные (A,I,L,M,F,W,V,P,G)");
            DrawLegendRow(new Color(0.25f, 0.55f, 0.95f), "Полярные (S,T,N,Q,Y)");
            DrawLegendRow(new Color(0.10f, 0.80f, 0.30f), "Положительный заряд + (K,R,H)");
            DrawLegendRow(new Color(0.90f, 0.25f, 0.30f), "Отрицательный заряд - (D,E)");
            DrawLegendRow(new Color(0.60f, 0.40f, 0.90f), "Цистеин / S-S мостики (C)");
            DrawLegendRow(new Color(0.85f, 0.85f, 0.90f), "Пептидная связь (остов Cα)");
        }

        GUILayout.EndArea();
    }

    private void OnGUI()
    {
        InitStyles();
        DrawAll3DLabels();
        DrawColorLegend();

        GUI.Box(new Rect(15, 15, 315, 375), "Визуализация биопроцессов (Unity 6)");
        GUILayout.BeginArea(new Rect(25, 45, 295, 335));

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("1. ДНК-полимераза")) SwitchMode(Mode.DnaPolymerase);
        if (GUILayout.Button("2. Фолдинг белка")) SwitchMode(Mode.ProteinFolding);
        GUILayout.EndHorizontal();

        GUILayout.Space(6);
        show3DLabels = GUILayout.Toggle(show3DLabels, " Показывать общие 3D-выноски");
        showEverySphereLabel = GUILayout.Toggle(showEverySphereLabel, " Подписи над каждым кружком");

        if (currentMode == Mode.DnaPolymerase)
        {
            GUILayout.Label($"Файл: {dnaVisualizer.fastaFileName}");
            dnaVisualizer.isPlaying = GUILayout.Toggle(dnaVisualizer.isPlaying, " Воспроизведение анимации");
            followReplicationFork = GUILayout.Toggle(followReplicationFork, " Следить за вилкой репликации");

            GUILayout.Label($"Прогресс репликации: {(dnaVisualizer.progress * 100f):F0}%");
            dnaVisualizer.progress = GUILayout.HorizontalSlider(dnaVisualizer.progress, 0f, 1f);

            GUILayout.Label($"Скорость: {dnaVisualizer.playbackSpeed:F2}");
            dnaVisualizer.playbackSpeed = GUILayout.HorizontalSlider(dnaVisualizer.playbackSpeed, 0.02f, 0.5f);

            GUILayout.Label($"Время генерации: {dnaVisualizer.lastGenerationMs:F2} мс");
        }
        else
        {
            GUILayout.Label($"Файл структуры: {proteinVisualizer.structureFileName}");
            proteinVisualizer.isPlaying = GUILayout.Toggle(proteinVisualizer.isPlaying, " Воспроизведение анимации");

            GUILayout.Label($"Прогресс фолдинга: {(proteinVisualizer.progress * 100f):F0}%");
            proteinVisualizer.progress = GUILayout.HorizontalSlider(proteinVisualizer.progress, 0f, 1f);

            GUILayout.Label($"Скорость: {proteinVisualizer.playbackSpeed:F2}");
            proteinVisualizer.playbackSpeed = GUILayout.HorizontalSlider(proteinVisualizer.playbackSpeed, 0.02f, 0.5f);

            GUILayout.Label($"Время генерации: {proteinVisualizer.lastGenerationMs:F2} мс");
        }

        if (GUILayout.Button("Сбросить фокус камеры"))
        {
            manualPanOffset = Vector3.zero;
            distance = currentMode == Mode.DnaPolymerase ? 16f : 18f;
        }

        float fps = 1.0f / Mathf.Max(deltaTime, 0.0001f);
        GUILayout.Label($"FPS: {fps:F0} | ЛКМ/ПКМ: обзор | СКМ: сдвиг");
        GUILayout.EndArea();

        GUI.Box(new Rect(15, 400, 315, 165), "Описание текущего процесса");
        GUILayout.BeginArea(new Rect(25, 430, 295, 125));
        GUILayout.Label(GetCurrentProcessDescription(), descBoxStyle);
        GUILayout.EndArea();
    }
}
