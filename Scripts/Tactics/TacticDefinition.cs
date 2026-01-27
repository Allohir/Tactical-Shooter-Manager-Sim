using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

public enum StepType
{
    MoveOverride,
    Hold
}

[Serializable]
public class TacticStep
{
    // Seconds remaining until round end (e.g., 45 means "when timer shows 00:45")
    // FormerlySerializedAs keeps old data if you previously had a field named "time".
    [FormerlySerializedAs("time")]
    public float timeRemaining;

    public StepType type;

    // Which slot (0..4) the step applies to
    public int slotIndex;

    // Normalized (0..1) path points for MoveOverride steps
    public List<Vector2> pathN = new();
}

[Serializable]
public class SlotTactic
{
    public string label = "Slot";

    // Normalized (0..1) start position within MapDefinition.worldBounds
    public Vector2 startPosN = new Vector2(0.5f, 0.5f);

    // Normalized (0..1) base path points
    public List<Vector2> basePathN = new();
}

[CreateAssetMenu(menuName = "Tactics/Tactic Definition")]
public class TacticDefinition : ScriptableObject
{
    public TeamStrategyProfileSO strategyProfile;
    // fallback, если strategyProfile не назначен
    public TacticBuyPolicy buyPolicyFallback = new TacticBuyPolicy();
    public TacticBuyPolicy buyPolicy = new TacticBuyPolicy();

    public int schemaVersion = 1;

    public MapDefinition map;
    public Side side; // Uses Side enum from your shared enums file (Attack/Defense)
    public string targetSiteId = "A"; // для атакующей тактики выбирает активный сайт

    public string tacticName = "New Tactic";
    [TextArea] public string description;

    // 5 slots by default (0..4). You can rename labels in Inspector.
    public List<SlotTactic> slots = new()
    {
        new SlotTactic { label = "Slot0" },
        new SlotTactic { label = "Slot1" },
        new SlotTactic { label = "Slot2" },
        new SlotTactic { label = "Slot3" },
        new SlotTactic { label = "Slot4" },
    };

    // Timeline steps, interpreted as "time remaining" (countdown timer)
    public List<TacticStep> timeline = new();

    private void OnValidate()
    {
        // Keep slots count stable at 5 for now (you can remove this later).
        if (slots == null) slots = new List<SlotTactic>();
        while (slots.Count < 5) slots.Add(new SlotTactic { label = $"Slot{slots.Count}" });
        while (slots.Count > 5) slots.RemoveAt(slots.Count - 1);

        // Clamp normalized coords and indices to avoid out-of-range issues.
        for (int i = 0; i < slots.Count; i++)
        {
            slots[i].startPosN = Clamp01(slots[i].startPosN);
            if (slots[i].basePathN == null) slots[i].basePathN = new List<Vector2>();
            for (int p = 0; p < slots[i].basePathN.Count; p++)
                slots[i].basePathN[p] = Clamp01(slots[i].basePathN[p]);
        }

        if (timeline == null) timeline = new List<TacticStep>();
        for (int i = 0; i < timeline.Count; i++)
        {
            var s = timeline[i];
            s.slotIndex = Mathf.Clamp(s.slotIndex, 0, 4);
            s.timeRemaining = Mathf.Max(0f, s.timeRemaining);

            if (s.pathN == null) s.pathN = new List<Vector2>();
            for (int p = 0; p < s.pathN.Count; p++)
                s.pathN[p] = Clamp01(s.pathN[p]);
        }
    }

    private static Vector2 Clamp01(Vector2 v)
        => new Vector2(Mathf.Clamp01(v.x), Mathf.Clamp01(v.y));
}