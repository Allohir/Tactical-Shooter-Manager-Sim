using UnityEditor;
using UnityEngine;
using System.Collections.Generic;

public class TacticEditorWindow : EditorWindow
{
    private const int RoundDurationSeconds = 60;
    private const string PreviewObjectName = "__MapPreview";

    private TacticDefinition tactic;

    private int activeSlot = 0;

    private enum ToolMode { EditStart, EditPath }
    private ToolMode mode = ToolMode.EditPath;

    private enum PathTarget { BasePath, StepOverride }
    private PathTarget pathTarget = PathTarget.BasePath;

    // Если редактируем override — какой именно шаг
    private int activeStepIndex = -1;

    [MenuItem("Tools/Tactics/Tactic Editor")]
    public static void Open() => GetWindow<TacticEditorWindow>("Tactic Editor");

    private void OnEnable()
    {
        SceneView.duringSceneGui += DuringSceneGUI;
    }

    private void OnDisable()
    {
        SceneView.duringSceneGui -= DuringSceneGUI;
    }

    private void OnGUI()
    {
        tactic = (TacticDefinition)EditorGUILayout.ObjectField("Tactic", tactic, typeof(TacticDefinition), false);

        if (tactic == null)
        {
            EditorGUILayout.HelpBox("Assign a TacticDefinition asset.", MessageType.Info);
            return;
        }

        if (tactic.map == null)
        {
            EditorGUILayout.HelpBox("Assign MapDefinition in the tactic.", MessageType.Warning);
            return;
        }

        // Автоподложка карты
        CreateOrUpdateMapPreview();

        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField($"Map: {tactic.map.mapId} | Side: {tactic.side}", EditorStyles.boldLabel);

        // Слоты
        activeSlot = Mathf.Clamp(activeSlot, 0, 4);
        EditorGUILayout.BeginHorizontal();
        for (int i = 0; i < tactic.slots.Count; i++)
        {
            if (GUILayout.Toggle(activeSlot == i, tactic.slots[i].label, "Button"))
                activeSlot = i;
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(6);

        // Режим
        mode = (ToolMode)EditorGUILayout.EnumPopup("Mode", mode);

        // Что редактируем: BasePath или Override шага
        EditorGUILayout.BeginHorizontal();
        GUILayout.Label("Editing:", GUILayout.Width(55));

        GUI.enabled = true;
        bool baseOn = GUILayout.Toggle(pathTarget == PathTarget.BasePath, "BasePath", "Button", GUILayout.Width(90));
        if (baseOn && pathTarget != PathTarget.BasePath)
        {
            pathTarget = PathTarget.BasePath;
            activeStepIndex = -1;
        }

        GUI.enabled = (activeStepIndex >= 0 && activeStepIndex < tactic.timeline.Count);
        string label = (GUI.enabled) ? $"Override (Step {activeStepIndex})" : "Override (Select step)";
        bool overrideOn = GUILayout.Toggle(pathTarget == PathTarget.StepOverride, label, "Button", GUILayout.Width(160));
        if (overrideOn && pathTarget != PathTarget.StepOverride)
        {
            pathTarget = PathTarget.StepOverride;
        }
        GUI.enabled = true;

        EditorGUILayout.EndHorizontal();

        EditorGUILayout.HelpBox(
            "Scene controls:\n" +
            "- Drag handles to move points\n" +
            "- Shift + LMB: add path point (EditPath)\n" +
            "- Ctrl (Win) / Cmd (Mac) + LMB near point: delete point\n" +
            "\n" +
            "BasePath edits Slot.basePathN.\n" +
            "Override edits selected Step.pathN (use 'Edit Override' in Timeline).",
            MessageType.None);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Frame Map Bounds", GUILayout.Width(140)))
            FrameMapBounds();

        if (GUILayout.Button("Create/Update Map Preview", GUILayout.Width(200)))
            CreateOrUpdateMapPreview();

        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(10);
        DrawTimelineGUI();
    }

    private void DuringSceneGUI(SceneView sv)
    {
        if (tactic == null || tactic.map == null) return;

        // Чтобы Unity не съедал Ctrl/Cmd клики в SceneView
        if (Event.current.type == EventType.Layout)
            HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));

        Handles.zTest = UnityEngine.Rendering.CompareFunction.Always;

        DrawMapBounds(tactic.map.worldBounds);

        // Редактируемый слот
        activeSlot = Mathf.Clamp(activeSlot, 0, Mathf.Max(0, tactic.slots.Count - 1));
        var slot = tactic.slots[activeSlot];

        // Start point (в мире) по normalized
        Vector2 startW2 = tactic.map.NormalizedToWorld(slot.startPosN);
        Vector3 startW3 = new(startW2.x, startW2.y, 0);

        // Хэндл стартовой точки (всегда относится к слоту)
        EditorGUI.BeginChangeCheck();
        Vector3 newStartW3 = Handles.PositionHandle(startW3, Quaternion.identity);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(tactic, "Move Start Point");
            slot.startPosN = tactic.map.WorldToNormalized(new Vector2(newStartW3.x, newStartW3.y));
            EditorUtility.SetDirty(tactic);
        }

        // Всегда рисуем BasePath слота (для ориентира)
        Handles.color = new Color(1f, 1f, 1f, 0.6f);
        DrawPathN(slot.startPosN, slot.basePathN);

        // Рисуем override, если выбран шаг и он относится к этому слоту
        if (activeStepIndex >= 0 && activeStepIndex < tactic.timeline.Count)
        {
            var step = tactic.timeline[activeStepIndex];
            if (step.type == StepType.MoveOverride && step.slotIndex == activeSlot && step.pathN != null)
            {
                Handles.color = new Color(1f, 0.9f, 0.2f, 0.9f);
                DrawPathN(slot.startPosN, step.pathN);
            }
        }

        Handles.color = Color.white;

        // Определяем, какой список точек редактируем прямо сейчас
        List<Vector2> targetPathN = GetEditablePathN();

        // Редактирование точек (handles) и мышь добавления/удаления
        if (mode == ToolMode.EditPath && targetPathN != null)
        {
            EditPathN(targetPathN);
            HandleMouse(targetPathN);
        }
    }

    private List<Vector2> GetEditablePathN()
    {
        if (tactic == null) return null;

        if (pathTarget == PathTarget.BasePath)
        {
            var slot = tactic.slots[Mathf.Clamp(activeSlot, 0, tactic.slots.Count - 1)];
            slot.basePathN ??= new List<Vector2>();
            return slot.basePathN;
        }

        // StepOverride
        if (activeStepIndex < 0 || activeStepIndex >= tactic.timeline.Count) return null;

        var step = tactic.timeline[activeStepIndex];

        // Если пользователь переключился на Override, а шаг был Hold — автоматически делаем MoveOverride
        if (step.type != StepType.MoveOverride)
        {
            Undo.RecordObject(tactic, "Change Step Type to MoveOverride");
            step.type = StepType.MoveOverride;
            step.pathN ??= new List<Vector2>();
            EditorUtility.SetDirty(tactic);
        }

        step.pathN ??= new List<Vector2>();
        return step.pathN;
    }

    // ===== Timeline GUI =====

    private void DrawTimelineGUI()
    {
        if (tactic == null) return;

        EditorGUILayout.LabelField("Timeline (time remaining)", EditorStyles.boldLabel);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Add Step", GUILayout.Width(120)))
        {
            Undo.RecordObject(tactic, "Add Timeline Step");
            tactic.timeline.Add(new TacticStep
            {
                timeRemaining = 45f,
                type = StepType.Hold,
                slotIndex = Mathf.Clamp(activeSlot, 0, 4),
                pathN = new List<Vector2>()
            });
            EditorUtility.SetDirty(tactic);
        }

        if (GUILayout.Button("Sort by time (desc)", GUILayout.Width(150)))
        {
            Undo.RecordObject(tactic, "Sort Timeline");
            tactic.timeline.Sort((a, b) => b.timeRemaining.CompareTo(a.timeRemaining));
            EditorUtility.SetDirty(tactic);
        }

        if (GUILayout.Button("Stop Editing Override", GUILayout.Width(170)))
        {
            pathTarget = PathTarget.BasePath;
            activeStepIndex = -1;
            SceneView.RepaintAll();
        }
        EditorGUILayout.EndHorizontal();

        if (tactic.timeline == null || tactic.timeline.Count == 0)
        {
            EditorGUILayout.HelpBox("No steps yet. Add one.", MessageType.Info);
            return;
        }

        EditorGUILayout.Space(6);

        // Header
        EditorGUILayout.BeginHorizontal();
        GUILayout.Label("MM:SS", GUILayout.Width(70));
        GUILayout.Label("Slot", GUILayout.Width(40));
        GUILayout.Label("Type", GUILayout.Width(110));
        GUILayout.Label("Edit", GUILayout.Width(80));
        GUILayout.Label("Actions");
        EditorGUILayout.EndHorizontal();

        int removeIndex = -1;

        for (int i = 0; i < tactic.timeline.Count; i++)
        {
            var step = tactic.timeline[i];

            EditorGUILayout.BeginHorizontal();

            // MM:SS
            string mmss = SecondsToMMSS(step.timeRemaining);
            string newMmss = EditorGUILayout.TextField(mmss, GUILayout.Width(70));
            if (newMmss != mmss)
            {
                if (TryParseMMSS(newMmss, out int secs))
                {
                    Undo.RecordObject(tactic, "Edit Step Time");
                    step.timeRemaining = Mathf.Clamp(secs, 0, RoundDurationSeconds);
                    EditorUtility.SetDirty(tactic);
                }
            }

            // Slot
            int newSlot = EditorGUILayout.IntField(step.slotIndex, GUILayout.Width(40));
            newSlot = Mathf.Clamp(newSlot, 0, 4);
            if (newSlot != step.slotIndex)
            {
                Undo.RecordObject(tactic, "Edit Step Slot");
                step.slotIndex = newSlot;
                EditorUtility.SetDirty(tactic);

                // Если сейчас редактируем этот шаг — переключим activeSlot, чтобы совпадало
                if (activeStepIndex == i)
                    activeSlot = newSlot;
            }

            // Type
            var newType = (StepType)EditorGUILayout.EnumPopup(step.type, GUILayout.Width(110));
            if (newType != step.type)
            {
                Undo.RecordObject(tactic, "Edit Step Type");
                step.type = newType;
                EditorUtility.SetDirty(tactic);
            }

            // Edit override button
            GUI.enabled = (step.type == StepType.MoveOverride);
            if (GUILayout.Button(activeStepIndex == i ? "Editing" : "Edit Override", GUILayout.Width(80)))
            {
                activeStepIndex = i;
                activeSlot = Mathf.Clamp(step.slotIndex, 0, 4);
                pathTarget = PathTarget.StepOverride;

                step.pathN ??= new List<Vector2>();
                SceneView.RepaintAll();
            }
            GUI.enabled = true;

            // Quick actions
            if (GUILayout.Button("Use BasePath", GUILayout.Width(110)))
            {
                Undo.RecordObject(tactic, "Copy BasePath to Step");
                step.type = StepType.MoveOverride;
                step.pathN ??= new List<Vector2>();
                step.pathN.Clear();

                var slot = tactic.slots[Mathf.Clamp(step.slotIndex, 0, tactic.slots.Count - 1)];
                if (slot.basePathN != null)
                    step.pathN.AddRange(slot.basePathN);

                EditorUtility.SetDirty(tactic);
                SceneView.RepaintAll();
            }

            if (GUILayout.Button("Delete", GUILayout.Width(60)))
                removeIndex = i;

            EditorGUILayout.EndHorizontal();
        }

        if (removeIndex >= 0)
        {
            Undo.RecordObject(tactic, "Delete Timeline Step");
            tactic.timeline.RemoveAt(removeIndex);
            EditorUtility.SetDirty(tactic);

            if (activeStepIndex == removeIndex)
            {
                activeStepIndex = -1;
                pathTarget = PathTarget.BasePath;
            }
            else if (activeStepIndex > removeIndex)
            {
                activeStepIndex--;
            }
        }

        EditorGUILayout.Space(4);
        EditorGUILayout.HelpBox("Time is 'remaining'. Example: 00:45 triggers when the round timer reaches 00:45.", MessageType.None);
    }

    private static string SecondsToMMSS(float seconds)
    {
        int s = Mathf.Clamp(Mathf.RoundToInt(seconds), 0, 3600);
        int m = s / 60;
        int sec = s % 60;
        return $"{m:00}:{sec:00}";
    }

    private static bool TryParseMMSS(string mmss, out int totalSeconds)
    {
        totalSeconds = 0;
        if (string.IsNullOrWhiteSpace(mmss)) return false;

        var parts = mmss.Split(':');
        if (parts.Length != 2) return false;

        if (!int.TryParse(parts[0], out int m)) return false;
        if (!int.TryParse(parts[1], out int s)) return false;

        if (m < 0 || s < 0 || s > 59) return false;

        totalSeconds = m * 60 + s;
        return true;
    }

    // ===== Scene tools =====

    private void DrawMapBounds(Rect r)
    {
        Handles.color = new Color(0.5f, 0.9f, 1f, 0.8f);

        Vector3 a = new(r.xMin, r.yMin, 0);
        Vector3 b = new(r.xMax, r.yMin, 0);
        Vector3 c = new(r.xMax, r.yMax, 0);
        Vector3 d = new(r.xMin, r.yMax, 0);
        Handles.DrawLine(a, b);
        Handles.DrawLine(b, c);
        Handles.DrawLine(c, d);
        Handles.DrawLine(d, a);

        Handles.color = Color.white;
    }

    private void DrawPathN(Vector2 startPosN, List<Vector2> pathN)
    {
        if (pathN == null) return;

        Vector2 startW2 = tactic.map.NormalizedToWorld(startPosN);
        Vector3 prev = new(startW2.x, startW2.y, 0);

        for (int i = 0; i < pathN.Count; i++)
        {
            Vector2 pW2 = tactic.map.NormalizedToWorld(pathN[i]);
            Vector3 p = new(pW2.x, pW2.y, 0);
            Handles.DrawLine(prev, p);
            prev = p;
        }
    }

    private void EditPathN(List<Vector2> pathN)
    {
        for (int i = 0; i < pathN.Count; i++)
        {
            Vector2 pW2 = tactic.map.NormalizedToWorld(pathN[i]);
            Vector3 pW3 = new(pW2.x, pW2.y, 0);
            float size = HandleUtility.GetHandleSize(pW3) * 0.07f;

            EditorGUI.BeginChangeCheck();
            Vector3 movedW3 = Handles.FreeMoveHandle(pW3, size, Vector3.zero, Handles.CircleHandleCap);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(tactic, "Move Path Point");
                pathN[i] = tactic.map.WorldToNormalized(new Vector2(movedW3.x, movedW3.y));
                EditorUtility.SetDirty(tactic);
            }
        }
    }

    private void HandleMouse(List<Vector2> pathN)
    {
        Event e = Event.current;
        if (e == null) return;

        // Add point: Shift + LMB
        if (e.type == EventType.MouseDown && e.button == 0 && e.shift)
        {
            Vector2 world = ScreenToWorld(e.mousePosition);
            Undo.RecordObject(tactic, "Add Path Point");
            pathN.Add(tactic.map.WorldToNormalized(world));
            EditorUtility.SetDirty(tactic);
            SceneView.RepaintAll();
            e.Use();
            return;
        }

        // Delete point: Ctrl (Win) / Cmd (Mac) + LMB
        if (e.type == EventType.MouseDown && e.button == 0 && e.control)
        {
            Vector2 world = ScreenToWorld(e.mousePosition);
            float maxDist = HandleUtility.GetHandleSize(new Vector3(world.x, world.y, 0)) * 0.12f;

            int idx = FindNearestPointN(pathN, world, maxDist);
            if (idx >= 0)
            {
                Undo.RecordObject(tactic, "Delete Path Point");
                pathN.RemoveAt(idx);
                EditorUtility.SetDirty(tactic);
                SceneView.RepaintAll();
                e.Use();
            }
        }
    }

    private Vector2 ScreenToWorld(Vector2 guiPoint)
    {
        Ray ray = HandleUtility.GUIPointToWorldRay(guiPoint);
        float t = -ray.origin.z / ray.direction.z; // plane Z=0
        Vector3 hit = ray.origin + ray.direction * t;
        return new Vector2(hit.x, hit.y);
    }

    private int FindNearestPointN(List<Vector2> pathN, Vector2 worldPos, float maxWorldDist)
    {
        float best = maxWorldDist * maxWorldDist;
        int bestIdx = -1;

        for (int i = 0; i < pathN.Count; i++)
        {
            Vector2 pW = tactic.map.NormalizedToWorld(pathN[i]);
            float d = (pW - worldPos).sqrMagnitude;
            if (d < best)
            {
                best = d;
                bestIdx = i;
            }
        }
        return bestIdx;
    }

    private void FrameMapBounds()
    {
        var b = tactic.map.worldBounds;
        var center = new Vector3(b.center.x, b.center.y, 0);

        var sv = SceneView.lastActiveSceneView;
        if (sv == null) return;

        sv.pivot = center;
        sv.size = Mathf.Max(b.width, b.height);
        sv.Repaint();
    }

    // ===== Map Preview =====

    private void CreateOrUpdateMapPreview()
    {
        if (tactic == null || tactic.map == null) return;

        GameObject go = GameObject.Find(PreviewObjectName);
        if (go == null)
        {
            go = new GameObject(PreviewObjectName);
            Undo.RegisterCreatedObjectUndo(go, "Create Map Preview");
        }

        go.transform.position = Vector3.zero;
        go.transform.rotation = Quaternion.identity;

        var sr = go.GetComponent<SpriteRenderer>();
        if (sr == null) sr = Undo.AddComponent<SpriteRenderer>(go);

        sr.sprite = tactic.map.mapSprite;
        sr.sortingOrder = -1000;
        sr.color = new Color(1f, 1f, 1f, 0.9f);

        FitSpriteToWorldBounds(go.transform, sr, tactic.map.worldBounds);

        // Чтобы случайно не редактировать руками
        go.hideFlags = HideFlags.NotEditable;
        sr.hideFlags = HideFlags.NotEditable;

        EditorUtility.SetDirty(go);
    }

    private void FitSpriteToWorldBounds(Transform t, SpriteRenderer sr, Rect worldBounds)
    {
        if (sr.sprite == null)
        {
            t.position = new Vector3(worldBounds.center.x, worldBounds.center.y, 0);
            t.localScale = Vector3.one;
            return;
        }

        t.position = new Vector3(worldBounds.center.x, worldBounds.center.y, 0);

        Vector2 spriteSize = sr.sprite.bounds.size;
        float sx = spriteSize.x <= 0.0001f ? 1f : spriteSize.x;
        float sy = spriteSize.y <= 0.0001f ? 1f : spriteSize.y;

        float scaleX = worldBounds.width / sx;
        float scaleY = worldBounds.height / sy;

        t.localScale = new Vector3(scaleX, scaleY, 1f);
    }
}