
using UnityEngine;
using UnityEditor;
using System.Collections.Generic;

public class VertexPainterEditor : EditorWindow
{
    // =====================================================
    // Settings
    // =====================================================

    private enum PaintChannel
    {
        R, G, B, A, RGBA
    }

    private enum BrushMode
    {
        Replace,
        Add,
        Subtract,
        Smooth
    }

    private PaintChannel channel = PaintChannel.A;
    private BrushMode brushMode = BrushMode.Replace;

    private Color brushColor = Color.white;
    private float paintValue = 1f;

    private float brushRadius = 0.5f;
    private float brushStrength = 0.5f;

    private bool showChannelPreview = false;
    private bool showBrush = true;
    private bool frontSurfaceOnly = true;

    private MeshFilter targetFilter;
    private Mesh workingMesh;

    private bool ownsWorkingMesh;
    private bool isPainting;
    private bool undoRegistered;

    private int controlID;

    private Color32[] strokeColors;

    private HashSet<int>[] adjacency;

    private const int MaxPreviewDots = 6000;

    // =====================================================
    // Window
    // =====================================================

    [MenuItem("Tools/Vertex Painter")]
    public static void Open()
    {
        GetWindow<VertexPainterEditor>(
            "Vertex Painter"
        );
    }

    private void OnEnable()
    {
        SceneView.duringSceneGui += OnSceneGUI;
        Selection.selectionChanged += OnSelectionChanged;

        OnSelectionChanged();
    }

    private void OnDisable()
    {
        SceneView.duringSceneGui -= OnSceneGUI;
        Selection.selectionChanged -= OnSelectionChanged;

        isPainting = false;
    }

    private void OnSelectionChanged()
    {
        isPainting = false;
        undoRegistered = false;

        GameObject obj = Selection.activeGameObject;

        targetFilter = obj != null
            ? obj.GetComponent<MeshFilter>()
            : null;

        workingMesh = targetFilter != null
            ? targetFilter.sharedMesh
            : null;

        ownsWorkingMesh = false;

        adjacency = null;
        strokeColors = null;

        Repaint();
        SceneView.RepaintAll();
    }

    // =====================================================
    // Inspector UI
    // =====================================================

    private void OnGUI()
    {
        EditorGUILayout.Space(8);

        EditorGUILayout.LabelField(
            "VERTEX PAINTER",
            EditorStyles.boldLabel
        );

        EditorGUILayout.HelpBox(
            "Paint Mesh Vertex Colors directly in Scene View.",
            MessageType.Info
        );

        EditorGUILayout.Space(8);

        if (targetFilter == null || workingMesh == null)
        {
            EditorGUILayout.HelpBox(
                "Please select a GameObject with MeshFilter.",
                MessageType.Warning
            );
            return;
        }

        DrawMeshInfo();

        EditorGUILayout.Space(10);

        DrawBrushSettings();

        EditorGUILayout.Space(10);

        DrawPreviewSettings();

        EditorGUILayout.Space(10);

        DrawOperations();

        EditorGUILayout.Space(10);

        DrawSaveSettings();
    }

    private void DrawMeshInfo()
    {
        EditorGUILayout.LabelField(
            "Target Mesh",
            EditorStyles.boldLabel
        );

        EditorGUILayout.ObjectField(
            "Mesh",
            workingMesh,
            typeof(Mesh),
            false
        );

        EditorGUILayout.LabelField(
            "Vertices",
            workingMesh.vertexCount.ToString()
        );

        EditorGUILayout.LabelField(
            "Triangles",
            (workingMesh.triangles.Length / 3).ToString()
        );

        if (!workingMesh.isReadable)
        {
            EditorGUILayout.HelpBox(
                "Mesh Read/Write must be enabled.",
                MessageType.Error
            );
        }
    }

    // =====================================================
    // Brush Settings
    // =====================================================

    private void DrawBrushSettings()
    {
        EditorGUILayout.LabelField(
            "Brush Settings",
            EditorStyles.boldLabel
        );

        channel = (PaintChannel)
            EditorGUILayout.EnumPopup(
                "Channel",
                channel
            );

        brushMode = (BrushMode)
            EditorGUILayout.EnumPopup(
                "Brush Mode",
                brushMode
            );

        if (channel == PaintChannel.RGBA)
        {
            brushColor = EditorGUILayout.ColorField(
                "Brush Color",
                brushColor
            );
        }
        else
        {
            paintValue = EditorGUILayout.Slider(
                "Target Value",
                paintValue,
                0f,
                1f
            );
        }

        brushRadius = EditorGUILayout.Slider(
            "Radius",
            brushRadius,
            0.01f,
            10f
        );

        brushStrength = EditorGUILayout.Slider(
            "Strength",
            brushStrength,
            0.01f,
            1f
        );

        EditorGUILayout.Space(4);

        frontSurfaceOnly = EditorGUILayout.Toggle(
            "Visible Surface Only",
            frontSurfaceOnly
        );

        showBrush = EditorGUILayout.Toggle(
            "Show Brush",
            showBrush
        );

        if (brushMode == BrushMode.Smooth)
        {
            EditorGUILayout.HelpBox(
                "Smooth averages neighboring vertex colors. " +
                "Only selected channels are modified.",
                MessageType.Info
            );
        }

        if (brushMode == BrushMode.Add ||
            brushMode == BrushMode.Subtract)
        {
            EditorGUILayout.HelpBox(
                "Add and Subtract use Target Value as " +
                "the amount of channel change.",
                MessageType.None
            );
        }
    }

    // =====================================================
    // Preview
    // =====================================================

    private void DrawPreviewSettings()
    {
        EditorGUILayout.LabelField(
            "Channel Preview",
            EditorStyles.boldLabel
        );

        showChannelPreview = EditorGUILayout.Toggle(
            "Show Grayscale Preview",
            showChannelPreview
        );

        EditorGUILayout.HelpBox(
            "Preview displays vertex samples as grayscale dots. " +
            "It does not modify the actual mesh colors.",
            MessageType.None
        );
    }

    // =====================================================
    // Operations
    // =====================================================

    private void DrawOperations()
    {
        EditorGUILayout.LabelField(
            "Operations",
            EditorStyles.boldLabel
        );

        if (GUILayout.Button("Fill Selected Channel"))
        {
            FillSelectedChannel();
        }

        if (GUILayout.Button("Fill All RGBA"))
        {
            FillAllChannels();
        }

        if (GUILayout.Button("Clear Selected Channel"))
        {
            paintValue = 0f;
            FillSelectedChannel();
        }

        if (GUILayout.Button("Rebuild Smooth Neighbors"))
        {
            BuildAdjacency();
        }
    }

    // =====================================================
    // Save
    // =====================================================

    private void DrawSaveSettings()
    {
        EditorGUILayout.LabelField(
            "Save Mesh",
            EditorStyles.boldLabel
        );

        if (GUILayout.Button("Save Mesh As Asset"))
        {
            SaveMeshAsset();
        }

        if (!ownsWorkingMesh)
        {
            EditorGUILayout.HelpBox(
                "The original Mesh is currently selected. " +
                "The first paint operation creates a copy.",
                MessageType.None
            );
        }
    }

    // =====================================================
    // Scene GUI
    // =====================================================

    private void OnSceneGUI(SceneView sceneView)
    {
        if (targetFilter == null ||
            workingMesh == null ||
            !workingMesh.isReadable)
            return;

        if (Selection.activeGameObject !=
            targetFilter.gameObject)
            return;

        Event e = Event.current;

        controlID = GUIUtility.GetControlID(
            FocusType.Passive
        );

        HandleUtility.AddDefaultControl(controlID);

        Ray mouseRay = HandleUtility.GUIPointToWorldRay(
            e.mousePosition
        );

        bool hit = RaycastMesh(
            mouseRay,
            out Vector3 hitPoint,
            out Vector3 hitNormal
        );

        if (hit && showBrush)
        {
            DrawBrush(hitPoint, hitNormal);
        }

        if (showChannelPreview &&
            e.type == EventType.Repaint)
        {
            DrawChannelPreview();
        }

        // Mouse Down
        if (e.type == EventType.MouseDown &&
            e.button == 0 &&
            !e.alt &&
            hit)
        {
            if (!EnsureEditableMesh())
                return;

            GUIUtility.hotControl = controlID;

            isPainting = true;
            undoRegistered = false;

            PaintAt(
                hitPoint,
                sceneView.camera
            );

            e.Use();
            SceneView.RepaintAll();
        }

        // Mouse Drag
        if (e.type == EventType.MouseDrag &&
            e.button == 0 &&
            isPainting)
        {
            if (hit)
            {
                PaintAt(
                    hitPoint,
                    sceneView.camera
                );
            }

            e.Use();
            SceneView.RepaintAll();
        }

        // Mouse Up
        if (e.type == EventType.MouseUp &&
            e.button == 0 &&
            isPainting)
        {
            isPainting = false;
            undoRegistered = false;

            strokeColors = null;

            GUIUtility.hotControl = 0;

            e.Use();
            SceneView.RepaintAll();
        }

        // Cancel painting
        if (e.type == EventType.KeyDown &&
            e.keyCode == KeyCode.Escape)
        {
            isPainting = false;
            undoRegistered = false;
            strokeColors = null;

            GUIUtility.hotControl = 0;

            e.Use();
        }

        if (e.type == EventType.Repaint)
        {
            Handles.BeginGUI();

            GUI.Label(
                new Rect(10, 10, 240, 25),
                "Vertex Painter | " + channel +
                " | " + brushMode,
                EditorStyles.boldLabel
            );

            Handles.EndGUI();
        }
    }

    // =====================================================
    // Brush Visualization
    // =====================================================

    private void DrawBrush(
        Vector3 point,
        Vector3 normal
    )
    {
        Handles.color = Color.cyan;

        Handles.DrawWireDisc(
            point,
            normal,
            brushRadius
        );

        Handles.DrawLine(
            point,
            point + normal * brushRadius * 0.2f
        );
    }

    // =====================================================
    // Mesh Raycast
    // =====================================================

    private bool RaycastMesh(
        Ray worldRay,
        out Vector3 worldHit,
        out Vector3 worldNormal
    )
    {
        worldHit = Vector3.zero;
        worldNormal = Vector3.up;

        if (workingMesh == null)
            return false;

        Transform tr = targetFilter.transform;

        Vector3 localOrigin =
            tr.InverseTransformPoint(worldRay.origin);

        Vector3 localDirection =
            tr.InverseTransformVector(worldRay.direction);

        Ray localRay = new Ray(
            localOrigin,
            localDirection
        );

        Vector3[] vertices = workingMesh.vertices;
        int[] triangles = workingMesh.triangles;

        float closest = float.MaxValue;
        bool found = false;

        for (int i = 0; i < triangles.Length; i += 3)
        {
            Vector3 a = vertices[triangles[i]];
            Vector3 b = vertices[triangles[i + 1]];
            Vector3 c = vertices[triangles[i + 2]];

            if (!IntersectTriangle(
                localRay,
                a, b, c,
                out Vector3 localHit))
                continue;

            Vector3 candidate =
                tr.TransformPoint(localHit);

            float distance = Vector3.Distance(
                worldRay.origin,
                candidate
            );

            if (distance < closest)
            {
                closest = distance;
                worldHit = candidate;

                Vector3 wa = tr.TransformPoint(a);
                Vector3 wb = tr.TransformPoint(b);
                Vector3 wc = tr.TransformPoint(c);

                worldNormal = Vector3.Cross(
                    wb - wa,
                    wc - wa
                ).normalized;

                found = true;
            }
        }

        return found;
    }

    private bool IntersectTriangle(
        Ray ray,
        Vector3 a,
        Vector3 b,
        Vector3 c,
        out Vector3 hit
    )
    {
        hit = Vector3.zero;

        Vector3 edge1 = b - a;
        Vector3 edge2 = c - a;

        Vector3 p = Vector3.Cross(
            ray.direction,
            edge2
        );

        float det = Vector3.Dot(edge1, p);

        if (Mathf.Abs(det) < 0.000001f)
            return false;

        float invDet = 1f / det;

        Vector3 t = ray.origin - a;

        float u = Vector3.Dot(t, p) * invDet;

        if (u < 0f || u > 1f)
            return false;

        Vector3 q = Vector3.Cross(t, edge1);

        float v = Vector3.Dot(
            ray.direction,
            q
        ) * invDet;

        if (v < 0f || u + v > 1f)
            return false;

        float distance = Vector3.Dot(
            edge2,
            q
        ) * invDet;

        if (distance < 0f)
            return false;

        hit = ray.origin +
              ray.direction * distance;

        return true;
    }

    // =====================================================
    // Editable Mesh
    // =====================================================

    private bool EnsureEditableMesh()
    {
        if (targetFilter == null ||
            workingMesh == null ||
            !workingMesh.isReadable)
            return false;

        if (ownsWorkingMesh)
            return true;

        Mesh clone = Instantiate(workingMesh);

        clone.name = workingMesh.name +
                     "_VertexPaint";

        Undo.RecordObject(
            targetFilter,
            "Create Editable Vertex Mesh"
        );

        targetFilter.sharedMesh = clone;

        workingMesh = clone;

        ownsWorkingMesh = true;

        adjacency = null;

        EditorUtility.SetDirty(targetFilter);

        return true;
    }

    // =====================================================
    // Vertex Adjacency
    // =====================================================

    private void BuildAdjacency()
    {
        if (workingMesh == null)
            return;

        int count = workingMesh.vertexCount;

        adjacency = new HashSet<int>[count];

        for (int i = 0; i < count; i++)
        {
            adjacency[i] = new HashSet<int>();
        }

        int[] triangles = workingMesh.triangles;

        for (int i = 0; i < triangles.Length; i += 3)
        {
            int a = triangles[i];
            int b = triangles[i + 1];
            int c = triangles[i + 2];

            adjacency[a].Add(b);
            adjacency[a].Add(c);

            adjacency[b].Add(a);
            adjacency[b].Add(c);

            adjacency[c].Add(a);
            adjacency[c].Add(b);
        }
    }

    // =====================================================
    // Paint
    // =====================================================

    private void PaintAt(
        Vector3 hitPoint,
        Camera sceneCamera
    )
    {
        if (workingMesh == null)
            return;

        if (!undoRegistered)
        {
            Undo.RegisterCompleteObjectUndo(
                workingMesh,
                "Paint Vertex Colors"
            );

            strokeColors = GetColors();

            undoRegistered = true;
        }

        Color32[] colors = workingMesh.colors32;

        if (colors.Length != workingMesh.vertexCount)
            colors = GetColors();

        if (brushMode == BrushMode.Smooth &&
            adjacency == null)
        {
            BuildAdjacency();
        }

        Vector3[] vertices = workingMesh.vertices;

        Transform tr = targetFilter.transform;

        for (int i = 0; i < vertices.Length; i++)
        {
            Vector3 worldPosition =
                tr.TransformPoint(vertices[i]);

            float distance = Vector3.Distance(
                worldPosition,
                hitPoint
            );

            if (distance > brushRadius)
                continue;

            // Visible surface test
            if (frontSurfaceOnly &&
                !IsVertexVisible(
                    worldPosition,
                    sceneCamera))
                continue;

            float falloff = 1f -
                distance / brushRadius;

            falloff = falloff * falloff;

            float blend = Mathf.Clamp01(
                brushStrength * falloff
            );

            Color oldColor = colors[i];

            Color result = oldColor;

            if (brushMode == BrushMode.Smooth)
            {
                result = SmoothColor(
                    i,
                    strokeColors
                );
            }
            else
            {
                result = ApplyBrush(
                    oldColor,
                    blend
                );
            }

            if (brushMode == BrushMode.Smooth)
            {
                result = MixSelectedChannels(
                    oldColor,
                    result,
                    blend
                );
            }

            colors[i] = result;
        }

        workingMesh.colors32 = colors;

        EditorUtility.SetDirty(workingMesh);
    }

    // =====================================================
    // Visibility
    // =====================================================

    private bool IsVertexVisible(
        Vector3 vertexPosition,
        Camera camera
    )
    {
        if (camera == null)
            return true;

        Vector3 direction =
            vertexPosition - camera.transform.position;

        float vertexDistance = direction.magnitude;

        if (vertexDistance < 0.0001f)
            return true;

        Ray ray = new Ray(
            camera.transform.position,
            direction / vertexDistance
        );

        if (!RaycastMesh(
            ray,
            out Vector3 hit,
            out _))
            return false;

        float tolerance = Mathf.Max(
            workingMesh.bounds.size.magnitude *
            targetFilter.transform.lossyScale.magnitude *
            0.001f,
            0.002f
        );

        return Vector3.Distance(
            hit,
            vertexPosition
        ) <= tolerance;
    }

    // =====================================================
    // Brush Operations
    // =====================================================

    private Color ApplyBrush(
        Color oldColor,
        float blend
    )
    {
        Color result = oldColor;

        Color target = channel == PaintChannel.RGBA
            ? brushColor
            : new Color(
                paintValue,
                paintValue,
                paintValue,
                paintValue
            );

        switch (brushMode)
        {
            case BrushMode.Replace:
                result = MixSelectedChannels(
                    oldColor,
                    target,
                    blend
                );
                break;

            case BrushMode.Add:
                result = ModifySelectedChannels(
                    oldColor,
                    paintValue * blend
                );
                break;

            case BrushMode.Subtract:
                result = ModifySelectedChannels(
                    oldColor,
                    -paintValue * blend
                );
                break;
        }

        return result;
    }

    private Color ModifySelectedChannels(
        Color oldColor,
        float amount
    )
    {
        Color result = oldColor;

        if (channel == PaintChannel.R ||
            channel == PaintChannel.RGBA)
            result.r = Mathf.Clamp01(result.r + amount);

        if (channel == PaintChannel.G ||
            channel == PaintChannel.RGBA)
            result.g = Mathf.Clamp01(result.g + amount);

        if (channel == PaintChannel.B ||
            channel == PaintChannel.RGBA)
            result.b = Mathf.Clamp01(result.b + amount);

        if (channel == PaintChannel.A ||
            channel == PaintChannel.RGBA)
            result.a = Mathf.Clamp01(result.a + amount);

        return result;
    }

    private Color MixSelectedChannels(
        Color oldColor,
        Color target,
        float blend
    )
    {
        Color result = oldColor;

        if (channel == PaintChannel.R ||
            channel == PaintChannel.RGBA)
            result.r = Mathf.Lerp(
                oldColor.r, target.r, blend
            );

        if (channel == PaintChannel.G ||
            channel == PaintChannel.RGBA)
            result.g = Mathf.Lerp(
                oldColor.g, target.g, blend
            );

        if (channel == PaintChannel.B ||
            channel == PaintChannel.RGBA)
            result.b = Mathf.Lerp(
                oldColor.b, target.b, blend
            );

        if (channel == PaintChannel.A ||
            channel == PaintChannel.RGBA)
            result.a = Mathf.Lerp(
                oldColor.a, target.a, blend
            );

        return result;
    }

    // =====================================================
    // Smooth
    // =====================================================

    private Color SmoothColor(
        int index,
        Color32[] source
    )
    {
        if (adjacency == null ||
            adjacency[index].Count == 0)
            return source[index];

        Color sum = Color.clear;

        foreach (int neighbor in adjacency[index])
        {
            sum += (Color)source[neighbor];
        }

        return sum / adjacency[index].Count;
    }

    // =====================================================
    // Channel Preview
    // =====================================================

    private void DrawChannelPreview()
    {
        if (workingMesh == null)
            return;

        Color32[] colors = workingMesh.colors32;

        Vector3[] vertices = workingMesh.vertices;

        if (colors.Length != vertices.Length)
            return;

        Transform tr = targetFilter.transform;

        int stride = Mathf.Max(
            1,
            vertices.Length / MaxPreviewDots
        );

        for (int i = 0; i < vertices.Length; i += stride)
        {
            Vector3 worldPosition =
                tr.TransformPoint(vertices[i]);

            float value = GetChannelValue(colors[i]);

            Handles.color = new Color(
                value, value, value, 1f
            );

            float size = HandleUtility.GetHandleSize(
                worldPosition
            ) * 0.012f;

            Handles.DotHandleCap(
                0,
                worldPosition,
                Quaternion.identity,
                size,
                EventType.Repaint
            );
        }
    }

    private float GetChannelValue(Color32 color)
    {
        switch (channel)
        {
            case PaintChannel.R:
                return color.r / 255f;

            case PaintChannel.G:
                return color.g / 255f;

            case PaintChannel.B:
                return color.b / 255f;

            case PaintChannel.A:
                return color.a / 255f;

            default:
                return (
                    color.r +
                    color.g +
                    color.b +
                    color.a
                ) / (255f * 4f);
        }
    }

    // =====================================================
    // Fill
    // =====================================================

    private Color32[] GetColors()
    {
        Color32[] colors = workingMesh.colors32;

        if (colors == null ||
            colors.Length != workingMesh.vertexCount)
        {
            colors = new Color32[
                workingMesh.vertexCount
            ];

            for (int i = 0; i < colors.Length; i++)
            {
                colors[i] = new Color32(
                    255, 255, 255, 255
                );
            }
        }

        return colors;
    }

    private void FillSelectedChannel()
    {
        if (!EnsureEditableMesh())
            return;

        Undo.RegisterCompleteObjectUndo(
            workingMesh,
            "Fill Vertex Channel"
        );

        Color32[] colors = GetColors();

        byte value = (byte)Mathf.RoundToInt(
            Mathf.Clamp01(paintValue) * 255f
        );

        for (int i = 0; i < colors.Length; i++)
        {
            Color32 c = colors[i];

            switch (channel)
            {
                case PaintChannel.R:
                    c.r = value;
                    break;

                case PaintChannel.G:
                    c.g = value;
                    break;

                case PaintChannel.B:
                    c.b = value;
                    break;

                case PaintChannel.A:
                    c.a = value;
                    break;

                case PaintChannel.RGBA:
                    c = brushColor;
                    break;
            }

            colors[i] = c;
        }

        workingMesh.colors32 = colors;

        EditorUtility.SetDirty(workingMesh);

        SceneView.RepaintAll();
    }

    private void FillAllChannels()
    {
        if (!EnsureEditableMesh())
            return;

        Undo.RegisterCompleteObjectUndo(
            workingMesh,
            "Fill All Vertex Colors"
        );

        Color32[] colors = new Color32[
            workingMesh.vertexCount
        ];

        for (int i = 0; i < colors.Length; i++)
        {
            colors[i] = brushColor;
        }

        workingMesh.colors32 = colors;

        EditorUtility.SetDirty(workingMesh);

        SceneView.RepaintAll();
    }

    // =====================================================
    // Save Mesh Asset
    // =====================================================

    private void SaveMeshAsset()
    {
        if (workingMesh == null)
            return;

        string path = EditorUtility.SaveFilePanelInProject(
            "Save Vertex Painted Mesh",
            workingMesh.name,
            "asset",
            "Save painted Mesh"
        );

        if (string.IsNullOrEmpty(path))
            return;

        if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null)
        {
            EditorUtility.DisplayDialog(
                "Save Failed",
                "An asset already exists at this path.",
                "OK"
            );
            return;
        }

        Mesh savedMesh = Instantiate(workingMesh);

        savedMesh.name = workingMesh.name;

        AssetDatabase.CreateAsset(
            savedMesh,
            path
        );

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Undo.RecordObject(
            targetFilter,
            "Assign Saved Vertex Mesh"
        );

        targetFilter.sharedMesh = savedMesh;

        workingMesh = savedMesh;
        ownsWorkingMesh = true;

        adjacency = null;

        EditorUtility.SetDirty(targetFilter);

        Debug.Log(
            "Vertex Painter: Mesh saved to " + path
        );

        Repaint();
    }
}
