using System.Collections.Generic;
using UnityEngine;
using TMPro;

public class RoundDirector : MonoBehaviour
{
    [Header("Definitions")]
    [SerializeField] private MapDefinition map;                // общий map (можно оставить null и брать из tactics)
    [SerializeField] private TacticDefinition teamATactic;
    [SerializeField] private TacticDefinition teamBTactic;

    [Header("Prefabs")]
    [SerializeField] private AgentIcon agentPrefab;

    [Header("LOS & Combat")]
    [SerializeField] private float engageRadius = 0.9f;
    [SerializeField] private LayerMask obstaclesMask;
    [SerializeField] private float duelCooldown = 0.25f;

    [Header("Round Timer")]
    [SerializeField] private float roundDurationSeconds = 60f;
    [SerializeField] private TMP_Text roundTimerText;

    [Header("Round Flow")]
    [SerializeField] private float interRoundDelay = 2.5f;
    [SerializeField] private bool autoStartNextRound = true;

    [Header("Tuning")]
    [SerializeField] private int seed = 12345;

    [Header("Objective")]
    [SerializeField] private string activeSiteId = "A";
    [SerializeField] private float siteRadius = 0.9f;
    [SerializeField] private float plantHoldSeconds = 2.5f;
    [SerializeField] private float defuseHoldSeconds = 3.0f;
    [SerializeField] private float postPlantSeconds = 35f;
    [SerializeField] private TMPro.TMP_Text objectiveText; // optional

    private Vector2 siteWorld;

    private bool spikePlanted;
    private float postPlantLeft;
    private float plantProgress;
    private float defuseProgress;

    private int attackersTeamId;      // 0 or 1 (по side тактики)
    private bool defendersOrderedToDefuse;

    private int defendersTeamIdDerived;

    private readonly List<AgentIcon> teamA = new();
    private readonly List<AgentIcon> teamB = new();

    private System.Random rng;
    private float nextDuelTime;
    private bool roundRunning;
    private float timeLeft;
    private float nextRoundAt;
    private int roundCount;
    private List<RuntimeStep> stepsA = new();
    private List<RuntimeStep> stepsB = new();
    private int nextStepA;
    private int nextStepB;
    private PlayerRuntime[] rosterA;
    private PlayerRuntime[] rosterB;

    public int AttackersTeamId => attackersTeamId;
    public bool SpikePlanted => spikePlanted;

    public void SetRoundRoster(PlayerRuntime[] teamA, PlayerRuntime[] teamB)
    {
        rosterA = teamA;
        rosterB = teamB;
    }


    private struct RuntimeStep
    {
        public float timeRemaining;
        public StepType type;
        public int slotIndex;
        public Vector2[] worldPath; // для MoveOverride
    }

    public System.Action<int, string, float> OnRoundEnded;
    // winnerTeamId, reason, timeLeft

    public void BeginRound(TacticDefinition teamA, TacticDefinition teamB, int defendersId, int roundSeed)
    {
        teamATactic = teamA;
        teamBTactic = teamB;
        defendersTeamIdDerived = defendersId;
        seed = roundSeed;

        StartRound_Internal();
    }

    public void StartRound_Internal()
    {
        // Валидация
        if (teamATactic == null || teamBTactic == null || agentPrefab == null)
        {
            Debug.LogError("RoundDirector: Assign teamATactic, teamBTactic, and agentPrefab.");
            return;
        }

        if (teamATactic.map == null || teamBTactic.map == null)
        {
            Debug.LogError("RoundDirector: Tactics must reference a MapDefinition.");
            return;
        }

        if (teamATactic.map != teamBTactic.map)
        {
            Debug.LogError("RoundDirector: Team A and Team B tactics must reference the same map.");
            return;
        }

        // Требуем, чтобы одна тактика была Attack, другая Defense (но не важно, какая у какой команды)
        bool validPair =
            (teamATactic.side == Side.Attack && teamBTactic.side == Side.Defense) ||
            (teamATactic.side == Side.Defense && teamBTactic.side == Side.Attack);

        if (!validPair)
        {
            Debug.LogError("RoundDirector: Tactics must be one Attack and one Defense.");
            return;
        }

        map = teamATactic.map;

        // Кто атакует в этом раунде?
        if (teamATactic.side == Side.Attack) attackersTeamId = 0;
        else if (teamBTactic.side == Side.Attack) attackersTeamId = 1;
        else
        {
            Debug.LogError("RoundDirector: No Attack tactic in this round.");
            return;
        }
        defendersTeamIdDerived = 1 - attackersTeamId;

        // Сайт выбирается атакующей тактикой
        TacticDefinition attackerTactic = (attackersTeamId == 0) ? teamATactic : teamBTactic;
        activeSiteId = string.IsNullOrWhiteSpace(attackerTactic.targetSiteId) ? "A" : attackerTactic.targetSiteId;

        // Получаем позицию сайта
        if (!map.TryGetSiteWorld(activeSiteId, out siteWorld))
        {
            siteWorld = new Vector2(map.worldBounds.center.x, map.worldBounds.center.y);
        }

        // reset objective state
        spikePlanted = false;
        postPlantLeft = 0f;
        plantProgress = 0f;
        defuseProgress = 0f;
        defendersOrderedToDefuse = false;

        UpdateObjectiveUI();

        ClearAll();

        roundCount++;
        rng = new System.Random(seed + roundCount);
        roundRunning = true;
        nextDuelTime = 0f;

        timeLeft = roundDurationSeconds;
        UpdateTimerUI();

        SpawnTeamFromTactic(teamId: 0, tactic: teamATactic, out var listA);
        SpawnTeamFromTactic(teamId: 1, tactic: teamBTactic, out var listB);

        PrepareRuntimeSteps(teamATactic, stepsA); // можно переименовать в stepsA
        PrepareRuntimeSteps(teamBTactic, stepsB); // можно переименовать в stepsB

        nextStepA = 0;
        nextStepB = 0;

        teamA.AddRange(listA);
        teamB.AddRange(listB);
    }

    private void OrderDefendersToDefuse()
    {
        var defenders = (defendersTeamIdDerived == 0) ? teamA : teamB;

        for (int i = 0; i < defenders.Count; i++)
        {
            var d = defenders[i];
            if (d == null || !d.Alive) continue;
            d.SetTargetWorld(siteWorld, 0.05f);
        }
    }

    private void DirectAttackersToPlantIfFinished()
    {
        if (spikePlanted) return;

        var attackers = (attackersTeamId == 0) ? teamA : teamB;

        for (int i = 0; i < attackers.Count; i++)
        {
            var a = attackers[i];
            if (a == null || !a.Alive) continue;

            // Только если путь реально ДОШЁЛ до конца (а не Hold)
            if (a.FinishedPath)
            {
                a.SetTargetWorld(siteWorld, 0.05f);
                // FinishedPath сбросится внутри SetTargetWorld()
            }
        }
    }

    private void Update()
    {
        if (!roundRunning) return;

        // 1) Round timer
        timeLeft -= Time.deltaTime;
        if (timeLeft < 0f) timeLeft = 0f;
        UpdateTimerUI();

        // 2) Если время вышло и спайк НЕ поставлен — сразу DEF win.
        // Важно: делаем это ДО TickObjective, чтобы плэнт не мог "допоставиться" на 00:00.
        if (!spikePlanted && timeLeft <= 0f)
        {
            EndRound(winnerTeamId: defendersTeamIdDerived, reason: "TIMEOUT");
            return;
        }

        // 3) Тактика/таймлайн (для defenders после planted — должен игнорироваться внутри ApplyTimelineSteps)
        ApplyTimelineSteps();

        // 4) Атакующие: закончили путь -> идут на плэнт
        DirectAttackersToPlantIfFinished();

        // 5) Если planted — защитники должны идти дефузить (однократно)
        if (spikePlanted && !defendersOrderedToDefuse)
        {
            defendersOrderedToDefuse = true;
            OrderDefendersToDefuse();
        }

        // 6) Бои
        ResolveCombats();

        // 7) Elimination правила
        int aliveA = AliveCount(teamA);
        int aliveB = AliveCount(teamB);

        int aliveAttackers = (attackersTeamId == 0) ? aliveA : aliveB;
        int aliveDefenders = (attackersTeamId == 0) ? aliveB : aliveA;

        if (!spikePlanted)
        {
            // До плэнта: если атака умерла — DEF win
            if (aliveAttackers == 0)
            {
                EndRound(winnerTeamId: defendersTeamIdDerived, reason: "ELIMINATION");
                return;
            }

            // До плэнта: если защита умерла — ATK win
            if (aliveDefenders == 0)
            {
                EndRound(winnerTeamId: attackersTeamId, reason: "ELIMINATION");
                return;
            }
        }
        else
        {
            // После плэнта: если защита умерла — атака выигрывает сразу
            if (aliveDefenders == 0)
            {
                EndRound(winnerTeamId: attackersTeamId, reason: "ELIMINATION_POSTPLANT");
                return;
            }

            // Если атакующие умерли после плэнта — НЕ заканчиваем (защита может дефузить)
        }

        // 8) Objective tick (plant/defuse/explosion) — строго один раз и с проверкой
        if (TickObjective(Time.deltaTime))
            return;
    }

    private bool TickObjective(float dt)
    {
        var attackers = (attackersTeamId == 0) ? teamA : teamB;
        var defenders = (defendersTeamIdDerived == 0) ? teamA : teamB;

        bool attackerOnSite = AnyAliveWithinRadius(attackers, siteWorld, siteRadius);
        bool defenderOnSite = AnyAliveWithinRadius(defenders, siteWorld, siteRadius);

        if (!spikePlanted)
        {
            if (attackerOnSite)
            {
                plantProgress += dt;
                if (plantProgress >= plantHoldSeconds)
                {
                    spikePlanted = true;
                    postPlantLeft = postPlantSeconds;
                    plantProgress = 0f;
                    defuseProgress = 0f;

                    defendersOrderedToDefuse = true;
                    OrderDefendersToDefuse();
                }
            }
            else plantProgress = 0f;
        }
        else
        {
            postPlantLeft -= dt;
            if (postPlantLeft < 0f) postPlantLeft = 0f;

            if (defenderOnSite)
            {
                defuseProgress += dt;
                if (defuseProgress >= defuseHoldSeconds)
                {
                    EndRound(defendersTeamIdDerived, "DEFUSED");
                    return true;
                }
            }
            else defuseProgress = 0f;

            // explosion
            if (postPlantLeft <= 0f)
            {
                EndRound(attackersTeamId, "EXPLOSION");
                return true;
            }
        }

        UpdateObjectiveUI();
        return false;
    }

    private bool AnyAliveWithinRadius(List<AgentIcon> team, Vector2 pos, float radius)
    {
        float r2 = radius * radius;
        for (int i = 0; i < team.Count; i++)
        {
            var a = team[i];
            if (a == null || !a.Alive) continue;

            Vector2 p = a.transform.position;
            if ((p - pos).sqrMagnitude <= r2) return true;
        }
        return false;
    }

    private void UpdateObjectiveUI()
    {
        if (objectiveText == null) return;

        if (!spikePlanted)
        {
            if (plantProgress > 0f)
                objectiveText.text = $"SITE {activeSiteId} | PLANTING {plantProgress:0.0}/{plantHoldSeconds:0.0}";
            else
                objectiveText.text = $"SITE {activeSiteId} | idle";
        }
        else
        {
            string def = defuseProgress > 0f ? $" | DEFUSING {defuseProgress:0.0}/{defuseHoldSeconds:0.0}" : "";
            objectiveText.text = $"SITE {activeSiteId} | PLANTED {postPlantLeft:0}s{def}";
        }
    }

    private void SpawnTeamFromTactic(int teamId, TacticDefinition tactic, out List<AgentIcon> spawned)
    {
        spawned = new List<AgentIcon>(5);

        // MVP: 5 слотов
        for (int i = 0; i < 5 && i < tactic.slots.Count; i++)
        {
            var slot = tactic.slots[i];

            Vector2 startW = map.NormalizedToWorld(slot.startPosN);
            var icon = Instantiate(agentPrefab, new Vector3(startW.x, startW.y, 0f), Quaternion.identity);

            // speedMul пока константа, позже под роль/статы
            icon.Init(teamId, i, speedMul: 1.0f);

            // basePathN -> world points
            var worldPath = new List<Vector2>(slot.basePathN.Count);
            for (int p = 0; p < slot.basePathN.Count; p++)
                worldPath.Add(map.NormalizedToWorld(slot.basePathN[p]));

            icon.SetPathWorld(worldPath);
            spawned.Add(icon);
        }
    }

    private void PrepareRuntimeSteps(TacticDefinition tactic, List<RuntimeStep> outSteps)
    {
        outSteps.Clear();
        if (tactic.timeline == null) return;

        for (int i = 0; i < tactic.timeline.Count; i++)
        {
            var s = tactic.timeline[i];

            // защита от мусора
            float tr = Mathf.Clamp(s.timeRemaining, 0f, roundDurationSeconds);
            int slot = Mathf.Clamp(s.slotIndex, 0, 4);

            Vector2[] wpath = null;
            if (s.type == StepType.MoveOverride)
            {
                int count = (s.pathN != null) ? s.pathN.Count : 0;
                wpath = new Vector2[count];
                for (int p = 0; p < count; p++)
                {
                    Vector2 n = new Vector2(Mathf.Clamp01(s.pathN[p].x), Mathf.Clamp01(s.pathN[p].y));
                    wpath[p] = map.NormalizedToWorld(n);
                }
            }

            outSteps.Add(new RuntimeStep
            {
                timeRemaining = tr,
                type = s.type,
                slotIndex = slot,
                worldPath = wpath
            });
        }

        // ВАЖНО: сортируем по убыванию timeRemaining
        // чтобы по мере убывания timeLeft мы “снимали” события по порядку.
        outSteps.Sort((a, b) => b.timeRemaining.CompareTo(a.timeRemaining));
    }

    private void ResolveCombats()
    {
        if (Time.time < nextDuelTime) return;

        for (int i = 0; i < teamA.Count; i++)
        {
            var a = teamA[i];
            if (a == null || !a.Alive) continue;

            for (int j = 0; j < teamB.Count; j++)
            {
                var b = teamB[j];
                if (b == null || !b.Alive) continue;

                float d = Vector2.Distance(a.transform.position, b.transform.position);
                if (d > engageRadius) continue;

                if (!HasLOS(a.transform.position, b.transform.position)) continue;

                bool aWins = Duel(a, b);
                if (aWins) b.Kill(); else a.Kill();

                nextDuelTime = Time.time + duelCooldown;
                return;
            }
        }
    }

    private bool Duel(AgentIcon a, AgentIcon b)
    {
        // Находим runtime-игроков по TeamId + AgentIndex (слот)
        var pa = (a.TeamId == 0 ? rosterA : rosterB)?[a.AgentIndex];
        var pb = (b.TeamId == 0 ? rosterA : rosterB)?[b.AgentIndex];

        // Fallback, если ростер не задан
        float powerA = pa != null ? ComputePower(pa) : 1.0f;
        float powerB = pb != null ? ComputePower(pb) : 1.0f;

        // Перевод разницы сил в вероятность
        // 0.5 при равенстве, дальше мягкий наклон
        float diff = powerA - powerB;
        float pA = Mathf.Clamp01(0.5f + diff * 0.08f);

        return rng.NextDouble() < pA;
    }

    private float ComputePower(PlayerRuntime p)
    {
        // MVP: линейная смесь статов + множитель закупа
        float s =
            p.profile.aim * 0.45f +
            p.profile.reaction * 0.25f +
            p.profile.gameSense * 0.20f +
            p.profile.teamwork * 0.05f +
            p.profile.clutch * 0.05f;

        // нормируем в ~0..1.2
        float basePower = s / 100f;

        // Добавим небольшой рандом “форма” вокруг
        float form = 1.0f + (float)rng.NextDouble() * 0.06f - 0.03f;

        return basePower * p.powerMul * form;
    }

    private bool HasLOS(Vector2 from, Vector2 to)
    {
        var hit = Physics2D.Linecast(from, to, obstaclesMask);
        return hit.collider == null;
    }

    private int AliveCount(List<AgentIcon> list)
    {
        int c = 0;
        for (int i = 0; i < list.Count; i++)
            if (list[i] != null && list[i].Alive) c++;
        return c;
    }

    private void EndRound(int winnerTeamId, string reason)
    {
        roundRunning = false;

        // “заморозить” живых на паузе
        foreach (var a in teamA) if (a != null && a.Alive) a.HoldPosition();
        foreach (var b in teamB) if (b != null && b.Alive) b.HoldPosition();

        Debug.Log($"ROUND END ({reason}) | Winner: {(winnerTeamId == 0 ? "A" : "B")} | TimeLeft: {timeLeft:0.0}s");

        OnRoundEnded?.Invoke(winnerTeamId, reason, timeLeft);
    }

    private void UpdateTimerUI()
    {
        if (roundTimerText == null) return;

        int seconds = Mathf.CeilToInt(timeLeft);
        int m = seconds / 60;
        int s = seconds % 60;
        roundTimerText.text = $"{m:00}:{s:00}";
    }

    private void ClearAll()
    {
        foreach (var a in teamA) if (a != null) Destroy(a.gameObject);
        foreach (var b in teamB) if (b != null) Destroy(b.gameObject);
        teamA.Clear();
        teamB.Clear();
    }

    private void ApplyTimelineSteps()
    {
        bool ignoreA = spikePlanted && defendersTeamIdDerived == 0;
        bool ignoreB = spikePlanted && defendersTeamIdDerived == 1;

        ApplyStepsForTeam(teamA, stepsA, ref nextStepA, ignoreA);
        ApplyStepsForTeam(teamB, stepsB, ref nextStepB, ignoreB);
    }

    private void ApplyStepsForTeam(List<AgentIcon> team, List<RuntimeStep> steps, ref int nextIdx, bool ignore)
    {
        if (ignore) return;

        // timeLeft уменьшается, а steps отсортированы по timeRemaining (desc).
        // Срабатываем, когда timeLeft <= timeRemaining.
        while (nextIdx < steps.Count && timeLeft <= steps[nextIdx].timeRemaining + 0.0001f)
        {
            var s = steps[nextIdx];

            if (s.slotIndex >= 0 && s.slotIndex < team.Count)
            {
                var icon = team[s.slotIndex];
                if (icon != null && icon.Alive)
                {
                    if (s.type == StepType.Hold)
                    {
                        icon.HoldPosition();
                    }
                    else if (s.type == StepType.MoveOverride)
                    {
                        icon.SetPathWorld(s.worldPath);
                    }
                }
            }

            nextIdx++;
        }
    }
}