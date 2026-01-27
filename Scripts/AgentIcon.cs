using System.Collections.Generic;
using UnityEngine;

public class AgentIcon : MonoBehaviour
{
    public int TeamId { get; private set; }      // 0 = A, 1 = B
    public int AgentIndex { get; private set; }  // 0..4
    public bool Alive { get; private set; } = true;

    // True только когда агент ДОШЁЛ до конца назначенного path
    // (не для Hold, не для Target)
    public bool FinishedPath { get; private set; }

    [SerializeField] private float moveSpeed = 3.0f;
    private float baseMoveSpeed;

    private enum MoveMode { Hold, Path, Target }
    private MoveMode mode = MoveMode.Hold;

    private Vector2[] path;
    private int pathIndex;

    private Vector2 target;
    private float targetArriveSqr = 0.05f * 0.05f;

    private void Awake()
    {
        baseMoveSpeed = moveSpeed;
    }

    public void Init(int teamId, int agentIndex, float speedMul)
    {
        TeamId = teamId;
        AgentIndex = agentIndex;

        Alive = true;
        gameObject.SetActive(true);

        moveSpeed = baseMoveSpeed * speedMul;

        FinishedPath = false;
        mode = MoveMode.Hold;
        path = null;
        pathIndex = 0;
    }

    public void SetPathWorld(IReadOnlyList<Vector2> worldPoints)
    {
        FinishedPath = false;

        if (worldPoints == null || worldPoints.Count == 0)
        {
            // ВАЖНО: пустой путь считаем "закончился" — чтобы атакующий мог пойти плентить
            mode = MoveMode.Hold;
            FinishedPath = true;
            path = null;
            pathIndex = 0;
            return;
        }

        path = new Vector2[worldPoints.Count];
        for (int i = 0; i < worldPoints.Count; i++)
            path[i] = worldPoints[i];

        pathIndex = 0;
        mode = MoveMode.Path;
    }

    public void HoldPosition()
    {
        // Hold = намеренно стоим, НЕ считаем как "конец пути"
        FinishedPath = false;
        mode = MoveMode.Hold;
        path = null;
        pathIndex = 0;
    }

    public void SetTargetWorld(Vector2 worldTarget, float arriveDistance = 0.05f)
    {
        FinishedPath = false;
        mode = MoveMode.Target;
        target = worldTarget;
        targetArriveSqr = arriveDistance * arriveDistance;
    }

    public void Kill()
    {
        Alive = false;
        gameObject.SetActive(false);
    }

    private void Update()
    {
        if (!Alive) return;

        if (mode == MoveMode.Path)
        {
            if (path == null || pathIndex >= path.Length)
                return;

            Vector3 target3 = new(path[pathIndex].x, path[pathIndex].y, transform.position.z);
            transform.position = Vector3.MoveTowards(transform.position, target3, moveSpeed * Time.deltaTime);

            if ((transform.position - target3).sqrMagnitude <= 0.01f)
            {
                pathIndex++;
                if (pathIndex >= path.Length)
                {
                    FinishedPath = true;  // вот это и будет триггером “идти плентить”
                    mode = MoveMode.Hold; // дальше сам RoundDirector может назначить Target
                }
            }
            return;
        }

        if (mode == MoveMode.Target)
        {
            Vector2 cur = transform.position;
            Vector2 delta = target - cur;

            if (delta.sqrMagnitude <= targetArriveSqr)
            {
                mode = MoveMode.Hold;
                return;
            }

            Vector3 target3 = new(target.x, target.y, transform.position.z);
            transform.position = Vector3.MoveTowards(transform.position, target3, moveSpeed * Time.deltaTime);
        }
    }
}