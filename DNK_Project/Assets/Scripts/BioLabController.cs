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
    private float deltaTime;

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

        if (Input.GetMouseButton(1) || (Input.GetMouseButton(0) && Input.mousePosition.x > 330))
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

    private void OnGUI()
    {
        GUI.Box(new Rect(15, 15, 305, 335), "Визуализация биопроцессов (Unity 6)");

        GUILayout.BeginArea(new Rect(25, 45, 285, 295));

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("1. ДНК-полимераза")) SwitchMode(Mode.DnaPolymerase);
        if (GUILayout.Button("2. Фолдинг белка")) SwitchMode(Mode.ProteinFolding);
        GUILayout.EndHorizontal();

        GUILayout.Space(8);

        if (currentMode == Mode.DnaPolymerase)
        {
            GUILayout.Label($"Файл: {dnaVisualizer.fastaFileName}");
            dnaVisualizer.isPlaying = GUILayout.Toggle(dnaVisualizer.isPlaying, " Воспроизведение анимации");
            followReplicationFork = GUILayout.Toggle(followReplicationFork, " Следить за вилкой репликации");

            GUILayout.Label($"Прогресс репликации: {(dnaVisualizer.progress * 100f):F0}%");
            dnaVisualizer.progress = GUILayout.HorizontalSlider(dnaVisualizer.progress, 0f, 1f);

            GUILayout.Label($"Скорость: {dnaVisualizer.playbackSpeed:F2}");
            dnaVisualizer.playbackSpeed = GUILayout.HorizontalSlider(dnaVisualizer.playbackSpeed, 0.02f, 0.5f);

            GUILayout.Space(6);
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

            GUILayout.Space(6);
            GUILayout.Label($"Время генерации: {proteinVisualizer.lastGenerationMs:F2} мс");
        }

        if (GUILayout.Button("Сбросить фокус камеры"))
        {
            manualPanOffset = Vector3.zero;
            distance = currentMode == Mode.DnaPolymerase ? 16f : 18f;
        }

        float fps = 1.0f / Mathf.Max(deltaTime, 0.0001f);
        GUILayout.Label($"Производительность: {fps:F0} FPS (GPU Instancing)");
        GUILayout.Label("ЛКМ/ПКМ: вращение | СКМ: сдвиг | Колесо: зум");

        GUILayout.EndArea();
    }
}

