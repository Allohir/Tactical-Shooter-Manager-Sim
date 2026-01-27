using UnityEngine;

[DefaultExecutionOrder(-1000)]
public class MatchViewBootstrap : MonoBehaviour
{
    [Header("Scene refs")]
    [SerializeField] private MatchFlowController matchFlow;

    [Header("Optional map visuals (if present)")]
    [SerializeField] private MapBackgroundRenderer mapBackground;
    [SerializeField] private MapCameraFitter cameraFitter;
    [SerializeField] private SiteMarker siteMarker;

    private void Awake()
    {
        var gs = GameStateManager.I;
        if (gs == null)
        {
            Debug.LogError("GameStateManager not found. Start from MainMenu.");
            return;
        }

        if (matchFlow == null)
        {
            Debug.LogError("MatchFlowController reference not set on MatchViewBootstrap.");
            return;
        }

        // Прокидываем контент в MatchFlow
        matchFlow.SetContentFromSetup(
            gs.attackTactic,
            gs.defenseTactic,
            gs.rosterA,
            gs.rosterB,
            gs.strategyA,
            gs.strategyB,
            gs.economy
        );

        // Обновляем визуал карты (если эти компоненты есть)
        if (mapBackground != null) mapBackground.SetMap(gs.selectedMap);
        if (cameraFitter != null) cameraFitter.SetMap(gs.selectedMap);
        if (siteMarker != null) siteMarker.SetMap(gs.selectedMap);

        // Старт матча (чтобы не зависеть от Start() в MatchFlow)
        matchFlow.StartMatch();
    }
}