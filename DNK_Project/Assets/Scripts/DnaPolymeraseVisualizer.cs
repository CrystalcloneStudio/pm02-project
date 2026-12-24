using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEngine;

public class DnaPolymeraseVisualizer : MonoBehaviour
{
    [Header("Входные данные")]
    public string fastaFileName = "dna_seq.fasta";
    [Range(10, 200)] public int maxBases = 45;

    [Header("Параметры спирали")]
    public float helixRadius = 2.0f;
    public float rise = 0.55f;
    public float turnDegrees = 36.0f;
    public float baseSphereRadius = 0.32f;

    [Header("Анимация")]
    [Range(0f, 1f)] public float progress = 0f;
    public bool isPlaying = true;
    public float playbackSpeed = 0.12f;

    [Header("Шаблоны материалов (перетащить из Assets)")]
    public Material opaqueMaterialTemplate;
    public Material transparentMaterialTemplate;


    [Header("Оптимизация")]
    public bool enableGpuInstancing = true;
    public float lastGenerationMs { get; private set; }
    public Vector3 CurrentForkWorldPos => polymeraseObj != null ? polymeraseObj.position : transform.position;

    public Vector3 Strand0LabelPos => strand0.Count > 2 ? strand0[Mathf.Clamp((int)(progress * (strand0.Count - 4)), 0, strand0.Count - 1)].position : transform.position;
    public Vector3 Strand1LabelPos => strand1.Count > 2 ? strand1[Mathf.Clamp((int)(progress * (strand1.Count - 4)), 0, strand1.Count - 1)].position : transform.position;
    public Vector3 UnwoundHBondPos => hBonds.Count > 0 ? hBonds[hBonds.Count - 1].position : transform.position;

    public bool TryGetActiveFreeNucleotide(out Vector3 worldPos, out string label)
    {
        foreach (var fn in freeNucleotides)
        {
            if (fn.transform != null && fn.transform.gameObject.activeInHierarchy)
            {
                worldPos = fn.transform.position;
                label = $"Свободный нуклеотид ({fn.transform.name.Split('_')[2]})";
                return true;
            }
        }
        worldPos = Vector3.zero;
        label = "";
        return false;
    }

    public IEnumerable<(Vector3 pos, string label)> GetAllNucleotideLabels()
    {
        for (int i = 0; i < strand0.Count; i++)
        {
            if (strand0[i] != null)
            {
                string[] parts = strand0[i].name.Split('_');
                yield return (strand0[i].position, parts.Length > 2 ? parts[2] : "");
            }
            if (strand1[i] != null)
            {
                string[] parts = strand1[i].name.Split('_');
                yield return (strand1[i].position, parts.Length > 2 ? parts[2] : "");
            }
        }
        foreach (var fn in freeNucleotides)
        {
            if (fn.transform != null && fn.transform.gameObject.activeInHierarchy)
            {
                string[] parts = fn.transform.name.Split('_');
                yield return (fn.transform.position, parts.Length > 2 ? parts[2] : "");
            }
        }
    }



    private string sequence;
    private readonly List<Transform> strand0 = new();
    private readonly List<Transform> strand1 = new();
    private readonly List<Transform> backbone0 = new();
    private readonly List<Transform> backbone1 = new();
    private readonly List<Transform> hBonds = new();
    private readonly List<FreeNucleotide> freeNucleotides = new();
    private Transform polymeraseObj;

    private Mesh sharedSphereMesh;
    private Mesh sharedCylinderMesh;
    private readonly Dictionary<char, Material> baseMaterials = new();
    private Material backboneMat;
    private Material hBondMat;
    private Material polymeraseMat;

    private struct FreeNucleotide
    {
        public Transform transform;
        public int targetIndex;
        public float startNormalizedTime;
    }

    private static readonly Dictionary<char, char> Complement = new()
    {
        { 'A', 'T' }, { 'T', 'A' }, { 'G', 'C' }, { 'C', 'G' }
    };

    public void BuildScene()
    {
        var sw = Stopwatch.StartNew();
        ClearExisting();
        InitSharedResources();
        LoadFastaSequence();

        int n = sequence.Length;
        for (int i = 0; i < n; i++)
        {
            char b0 = sequence[i];
            char b1 = Complement.ContainsKey(b0) ? Complement[b0] : 'T';

            Vector3 p0 = GetHelixPos(i, 0);
            Vector3 p1 = GetHelixPos(i, 1);

            strand0.Add(SpawnSphere($"S0_{i}_{b0}", p0, baseSphereRadius * 2f, baseMaterials[b0]));
            strand1.Add(SpawnSphere($"S1_{i}_{b1}", p1, baseSphereRadius * 2f, baseMaterials[b1]));
            hBonds.Add(SpawnCylinder($"HBond_{i}", p0, p1, 0.04f, hBondMat));
        }

        for (int i = 0; i < n - 1; i++)
        {
            backbone0.Add(SpawnCylinder($"BB0_{i}", strand0[i].localPosition, strand0[i + 1].localPosition, 0.12f, backboneMat));
            backbone1.Add(SpawnCylinder($"BB1_{i}", strand1[i].localPosition, strand1[i + 1].localPosition, 0.12f, backboneMat));
        }

        GameObject polyGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        polyGo.name = "DNA_Polymerase";
        polyGo.transform.SetParent(transform, false);
        polyGo.transform.localScale = new Vector3(4.6f, 0.7f, 4.6f);
        Destroy(polyGo.GetComponent<Collider>());
        polyGo.GetComponent<Renderer>().sharedMaterial = polymeraseMat;
        polymeraseObj = polyGo.transform;

        for (int k = 0; k < 8; k++)
        {
            int idx = 4 + k * 4;
            if (idx >= n) break;
            char needed = Complement[sequence[idx]];
            var fnObj = SpawnSphere($"Free_{k}_{needed}", Vector3.zero, baseSphereRadius * 1.6f, baseMaterials[needed]);
            freeNucleotides.Add(new FreeNucleotide
            {
                transform = fnObj,
                targetIndex = idx,
                startNormalizedTime = Mathf.Clamp01((float)(idx - 4) / Mathf.Max(1, n - 4))
            });
        }

        UpdateAnimation(progress);
        sw.Stop();
        lastGenerationMs = (float)sw.Elapsed.TotalMilliseconds;
    }

    private void Update()
    {
        if (sequence == null) return;
        if (isPlaying)
        {
            progress += Time.deltaTime * playbackSpeed;
            if (progress > 1f) progress = 0f;
        }
        UpdateAnimation(progress);
    }


    public void UpdateAnimation(float t)
    {
        if (strand0.Count == 0) return;
        int n = strand0.Count;
        float forkIndex = Mathf.Lerp(2f, n - 2f, t);

        if (polymeraseObj != null)
            polymeraseObj.localPosition = new Vector3(0f, forkIndex * rise, 0f);

        float openWidth = helixRadius * 2.2f;

        for (int i = 0; i < n; i++)
        {
            float openFactor = Mathf.Clamp01((forkIndex - i + 2f) / 4f);
            openFactor = Mathf.SmoothStep(0f, 1f, openFactor);

            Vector3 base0 = GetHelixPos(i, 0);
            Vector3 base1 = GetHelixPos(i, 1);

            strand0[i].localPosition = base0 + new Vector3(-openWidth * openFactor, 0f, 0f);
            strand1[i].localPosition = base1 + new Vector3(openWidth * openFactor, 0f, 0f);

            UpdateCylinderBetween(hBonds[i], strand0[i].localPosition, strand1[i].localPosition, 0.04f * (1f - openFactor));
            hBonds[i].gameObject.SetActive(openFactor < 0.85f);
        }

        for (int i = 0; i < n - 1; i++)
        {
            UpdateCylinderBetween(backbone0[i], strand0[i].localPosition, strand0[i + 1].localPosition, 0.12f);
            UpdateCylinderBetween(backbone1[i], strand1[i].localPosition, strand1[i + 1].localPosition, 0.12f);
        }

        foreach (var fn in freeNucleotides)
        {
            float localT = Mathf.InverseLerp(fn.startNormalizedTime - 0.12f, fn.startNormalizedTime + 0.02f, t);
            Vector3 target = strand1[fn.targetIndex].localPosition;
            Vector3 start = target + new Vector3(5f, -3f, 6f);

            if (localT <= 0f || localT >= 1f)
            {
                fn.transform.gameObject.SetActive(false);
            }
            else
            {
                fn.transform.gameObject.SetActive(true);
                fn.transform.localPosition = Vector3.Lerp(start, target, Mathf.SmoothStep(0f, 1f, localT));
            }
        }
    }

    private Vector3 GetHelixPos(int i, int strand)
    {
        float angle = (i * turnDegrees + (strand == 1 ? 180f : 0f)) * Mathf.Deg2Rad;
        return new Vector3(
            helixRadius * Mathf.Cos(angle),
            i * rise,
            helixRadius * Mathf.Sin(angle)
        );
    }

    private void LoadFastaSequence()
    {
        string path = Path.Combine(Application.streamingAssetsPath, fastaFileName);
        if (File.Exists(path))
        {
            var lines = File.ReadAllLines(path);
            string raw = "";
            foreach (var line in lines)
            {
                if (line.StartsWith(">")) continue;
                raw += line.Trim().ToUpper();
            }
            if (raw.Length > 0)
            {
                sequence = raw.Length > maxBases ? raw.Substring(0, maxBases) : raw;
                return;
            }
        }
        string fallback = "ATGCGTACGTTAGCGATCGATCGTACGATCGATATGCGTACGTTAG";
        sequence = fallback.Substring(0, Mathf.Min(maxBases, fallback.Length));
    }

    private void InitSharedResources()
    {
        if (sharedSphereMesh == null)
        {
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sharedSphereMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
            Destroy(tmp);
        }
        if (sharedCylinderMesh == null)
        {
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            sharedCylinderMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
            Destroy(tmp);
        }

        baseMaterials['A'] = CreateUrpMaterial(new Color(0.20f, 0.60f, 0.95f));
        baseMaterials['T'] = CreateUrpMaterial(new Color(0.95f, 0.35f, 0.25f));
        baseMaterials['G'] = CreateUrpMaterial(new Color(0.30f, 0.80f, 0.35f));
        baseMaterials['C'] = CreateUrpMaterial(new Color(0.85f, 0.75f, 0.20f));
        backboneMat = CreateUrpMaterial(new Color(0.75f, 0.75f, 0.80f));
        hBondMat = CreateUrpMaterial(new Color(0.95f, 0.95f, 1.0f));
        polymeraseMat = CreateUrpMaterial(new Color(0.55f, 0.35f, 0.85f, 0.38f), transparent: true);
    }

    private Material CreateUrpMaterial(Color color, bool transparent = false)
    {
        Material source = transparent ? transparentMaterialTemplate : opaqueMaterialTemplate;
        Material mat;

        if (source != null)
        {
            mat = new Material(source);
        }
        else
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
            mat = new Material(shader);
        }

        mat.color = color;
        mat.enableInstancing = enableGpuInstancing;
        return mat;
    }


    private Transform SpawnSphere(string objName, Vector3 localPos, float diameter, Material mat)
    {
        GameObject go = new GameObject(objName);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = Vector3.one * diameter;
        go.AddComponent<MeshFilter>().sharedMesh = sharedSphereMesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        return go.transform;
    }

    private Transform SpawnCylinder(string objName, Vector3 p1, Vector3 p2, float thickness, Material mat)
    {
        GameObject go = new GameObject(objName);
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = sharedCylinderMesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        UpdateCylinderBetween(go.transform, p1, p2, thickness);
        return go.transform;
    }

    private void UpdateCylinderBetween(Transform cyl, Vector3 p1, Vector3 p2, float thickness)
    {
        Vector3 dir = p2 - p1;
        float dist = dir.magnitude;
        cyl.localPosition = (p1 + p2) * 0.5f;
        if (dist > 0.0001f)
            cyl.localRotation = Quaternion.FromToRotation(Vector3.up, dir.normalized);
        cyl.localScale = new Vector3(thickness, dist * 0.5f, thickness);
    }

    public void ClearExisting()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
            Destroy(transform.GetChild(i).gameObject);

        strand0.Clear();
        strand1.Clear();
        backbone0.Clear();
        backbone1.Clear();
        hBonds.Clear();
        freeNucleotides.Clear();
    }
}

