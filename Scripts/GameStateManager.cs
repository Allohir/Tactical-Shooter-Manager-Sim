using UnityEngine;

public class GameStateManager : MonoBehaviour
{
    public static GameStateManager I { get; private set; }

    [Header("Last Match")]
    public MatchSummary lastMatch;

    [Header("Selected Content")]
    public MapDefinition selectedMap;

    public TacticDefinition attackTactic;   // side=Attack
    public TacticDefinition defenseTactic;  // side=Defense

    public TeamStrategyProfileSO strategyA; // стратегия Team A
    public TeamStrategyProfileSO strategyB; // стратегия Team B

    public TeamRosterSO rosterA;
    public TeamRosterSO rosterB;

    public EconomyConfigSO economy;

    private void Awake()
    {
        if (I != null && I != this)
        {
            Destroy(gameObject);
            return;
        }

        I = this;
        DontDestroyOnLoad(gameObject);
    }
}