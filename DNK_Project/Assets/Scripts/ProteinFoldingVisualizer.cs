using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using UnityEngine;

public class ProteinFoldingVisualizer : MonoBehaviour
{
    [Header("Входные данные (.pdb или .txt)")]
    public string structureFileName = "protein.pdb";
    public float residueRadius = 0.35f;
    public float unfoldedStep = 1.1f;

    [Header("Анимация")]
    [Range(0f, 1f)] public float progress = 0f;
    public bool isPlaying = true;
    public float playbackSpeed = 0.15f;

    [Header("Шаблон материала (перетащить из Assets)")]
    public Material opaqueMaterialTemplate;


    [Header("Оптимизация")]
    public bool enableGpuInstancing = true;
    public float lastGenerationMs { get; private set; }

    public Vector3 NTerminusPos => residueTransforms.Count > 0 ? residueTransforms[0].position : transform.position;
    public Vector3 CTerminusPos => residueTransforms.Count > 0 ? residueTransforms[residueTransforms.Count - 1].position : transform.position;
    public Vector3 MidResiduePos => residueTransforms.Count > 2 ? residueTransforms[residueTransforms.Count / 2].position : transform.position;

    public string MidResidueLabel
    {
        get
        {
            if (residues.Count <= 2) return "Аминокислота";
            char code = residues[residues.Count / 2].code;
            return $"Остаток {code} ({GetGroupRuName(code)})";
        }
    }

    private string GetGroupRuName(char aa)
    {
        if ("AILMFWVPG".Contains(aa)) return "гидрофобный";
        if ("STNQY".Contains(aa)) return "полярный";
        if ("KRH".Contains(aa)) return "положит. заряд";
        if ("DE".Contains(aa)) return "отрицат. заряд";
        if (aa == 'C') return "цистеин / S-S";
        return "нейтральный";
    }

    public IEnumerable<(Vector3 pos, string label)> GetAllResidueLabels()
    {
        for (int i = 0; i < residueTransforms.Count; i++)
        {
            if (residueTransforms[i] != null && i < residues.Count)
            {
                yield return (residueTransforms[i].position, $"{residues[i].code}");
            }
        }
    }


    private struct ResidueData
    {
        public char code;
        public Vector3 unfoldedPos;
        public Vector3 foldedPos;
    }

    private readonly List<ResidueData> residues = new();
    private readonly List<Transform> residueTransforms = new();
    private readonly List<Transform> backboneSegments = new();

    private Mesh sharedSphereMesh;
    private Mesh sharedCylinderMesh;
    private readonly Dictionary<string, Material> groupMaterials = new();
    private Material backboneMat;

    private static readonly Dictionary<string, char> ThreeToOne = new()
    {
        {"ALA",'A'}, {"ARG",'R'}, {"ASN",'N'}, {"ASP",'D'}, {"CYS",'C'},
        {"GLN",'Q'}, {"GLU",'E'}, {"GLY",'G'}, {"HIS",'H'}, {"ILE",'I'},
        {"LEU",'L'}, {"LYS",'K'}, {"MET",'M'}, {"PHE",'F'}, {"PRO",'P'},
        {"SER",'S'}, {"THR",'T'}, {"TRP",'W'}, {"TYR",'Y'}, {"VAL",'V'}
    };

    public void BuildScene()
    {
        var sw = Stopwatch.StartNew();
        ClearExisting();
        InitSharedResources();
        LoadProteinStructure();

        int n = residues.Count;
        for (int i = 0; i < n; i++)
        {
            var r = residues[i];
            Material mat = GetMaterialForAminoAcid(r.code);

            GameObject go = new GameObject($"AA_{i:D3}_{r.code}");
            go.transform.SetParent(transform, false);
            go.transform.localScale = Vector3.one * (residueRadius * 2f);
            go.AddComponent<MeshFilter>().sharedMesh = sharedSphereMesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            residueTransforms.Add(go.transform);
        }

        for (int i = 0; i < n - 1; i++)
        {
            GameObject cyl = new GameObject($"PeptideBond_{i}");
            cyl.transform.SetParent(transform, false);
            cyl.AddComponent<MeshFilter>().sharedMesh = sharedCylinderMesh;
            cyl.AddComponent<MeshRenderer>().sharedMaterial = backboneMat;
            backboneSegments.Add(cyl.transform);
        }

        UpdateAnimation(progress);
        sw.Stop();
        lastGenerationMs = (float)sw.Elapsed.TotalMilliseconds;
    }

    private void Update()
    {
        if (residues.Count == 0) return;
        if (isPlaying)
        {
            progress += Time.deltaTime * playbackSpeed;
            if (progress > 1f) progress = 0f;
        }
        UpdateAnimation(progress);
    }

    public void UpdateAnimation(float t)
    {
        int n = residueTransforms.Count;
        if (n == 0) return;

        for (int i = 0; i < n; i++)
        {
            float startT = (float)i / Mathf.Max(1, n - 1) * 0.35f;
            float endT = 0.35f + (float)i / Mathf.Max(1, n - 1) * 0.65f;
            float localT = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(startT, endT, t));

            residueTransforms[i].localPosition = Vector3.Lerp(residues[i].unfoldedPos, residues[i].foldedPos, localT);
        }

        for (int i = 0; i < n - 1; i++)
        {
            Vector3 p1 = residueTransforms[i].localPosition;
            Vector3 p2 = residueTransforms[i + 1].localPosition;
            Vector3 dir = p2 - p1;
            float dist = dir.magnitude;

            Transform cyl = backboneSegments[i];
            cyl.localPosition = (p1 + p2) * 0.5f;
            if (dist > 0.0001f)
                cyl.localRotation = Quaternion.FromToRotation(Vector3.up, dir.normalized);
            cyl.localScale = new Vector3(0.11f, dist * 0.5f, 0.11f);
        }
    }

    private void LoadProteinStructure()
    {
        residues.Clear();
        string path = Path.Combine(Application.streamingAssetsPath, structureFileName);

        if (File.Exists(path) && structureFileName.ToLower().EndsWith(".pdb"))
        {
            var rawCoords = new List<(char code, Vector3 pos)>();
            Vector3 center = Vector3.zero;

            foreach (var line in File.ReadAllLines(path))
            {
                if (line.StartsWith("ATOM") && line.Length >= 54)
                {
                    string atomName = line.Substring(12, 4).Trim();
                    if (atomName != "CA") continue;

                    string resName = line.Substring(17, 3).Trim();
                    char code = ThreeToOne.TryGetValue(resName, out char c) ? c : 'A';

                    float x = float.Parse(line.Substring(30, 8).Trim(), CultureInfo.InvariantCulture);
                    float y = float.Parse(line.Substring(38, 8).Trim(), CultureInfo.InvariantCulture);
                    float z = float.Parse(line.Substring(46, 8).Trim(), CultureInfo.InvariantCulture);

                    Vector3 pos = new Vector3(x, y, z) * 0.45f;
                    rawCoords.Add((code, pos));
                    center += pos;
                }
            }

            if (rawCoords.Count > 0)
            {
                center /= rawCoords.Count;
                float totalWidth = (rawCoords.Count - 1) * unfoldedStep;
                for (int i = 0; i < rawCoords.Count; i++)
                {
                    residues.Add(new ResidueData
                    {
                        code = rawCoords[i].code,
                        unfoldedPos = new Vector3(i * unfoldedStep - totalWidth * 0.5f, 0f, 0f),
                        foldedPos = rawCoords[i].pos - center
                    });
                }
                return;
            }
        }

        string seq = "MKTIIALSYIFCLVFADYKDDDDK";
        if (File.Exists(path))
        {
            string txt = File.ReadAllText(path).Trim().ToUpper();
            if (txt.Length > 0) seq = txt;
        }

        float width = (seq.Length - 1) * unfoldedStep;
        var rng = new System.Random(42);
        for (int i = 0; i < seq.Length; i++)
        {
            float angle = i * 100f * Mathf.Deg2Rad;
            float r = 2.0f;
            Vector3 folded = new Vector3(
                (i - seq.Length * 0.5f) * 0.25f,
                r * Mathf.Cos(angle) + (float)(rng.NextDouble() * 0.8 - 0.4),
                r * Mathf.Sin(angle) + (float)(rng.NextDouble() * 0.8 - 0.4)
            );

            residues.Add(new ResidueData
            {
                code = seq[i],
                unfoldedPos = new Vector3(i * unfoldedStep - width * 0.5f, 0f, 0f),
                foldedPos = folded
            });
        }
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

        groupMaterials["hydrophobic"] = CreateLitMat(new Color(0.85f, 0.65f, 0.20f));
        groupMaterials["polar"] = CreateLitMat(new Color(0.25f, 0.55f, 0.95f));
        groupMaterials["positive"] = CreateLitMat(new Color(0.10f, 0.80f, 0.30f));
        groupMaterials["negative"] = CreateLitMat(new Color(0.90f, 0.25f, 0.30f));
        groupMaterials["special"] = CreateLitMat(new Color(0.60f, 0.40f, 0.90f));
        groupMaterials["default"] = CreateLitMat(new Color(0.60f, 0.60f, 0.60f));
        backboneMat = CreateLitMat(new Color(0.85f, 0.85f, 0.90f));
    }

    private Material CreateLitMat(Color color)
    {
        Material mat;
        if (opaqueMaterialTemplate != null)
        {
            mat = new Material(opaqueMaterialTemplate);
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


    private Material GetMaterialForAminoAcid(char aa)
    {
        if ("AILMFWVPG".Contains(aa)) return groupMaterials["hydrophobic"];
        if ("STNQY".Contains(aa)) return groupMaterials["polar"];
        if ("KRH".Contains(aa)) return groupMaterials["positive"];
        if ("DE".Contains(aa)) return groupMaterials["negative"];
        if (aa == 'C') return groupMaterials["special"];
        return groupMaterials["default"];
    }

    public void ClearExisting()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
            Destroy(transform.GetChild(i).gameObject);

        residueTransforms.Clear();
        backboneSegments.Clear();
    }
}

