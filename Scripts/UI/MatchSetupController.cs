using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MatchSetupController : MonoBehaviour
{
    [Header("UI")]
    [SerializeField] private TMP_Dropdown mapDropdown;
    [SerializeField] private TMP_Dropdown atkTacticDropdown;
    [SerializeField] private TMP_Dropdown defTacticDropdown;
    [SerializeField] private TMP_Dropdown stratADropdown;
    [SerializeField] private TMP_Dropdown stratBDropdown;
    [SerializeField] private TMP_Dropdown rosterADropdown;
    [SerializeField] private TMP_Dropdown rosterBDropdown;
    [SerializeField] private TMP_Dropdown economyDropdown;
    [SerializeField] private TMP_Text errorText;

    [Header("Content Pools (assign in Inspector)")]
    [SerializeField] private MapDefinition[] maps;
    [SerializeField] private TacticDefinition[] tactics;
    [SerializeField] private TeamStrategyProfileSO[] strategies;
    [SerializeField] private TeamRosterSO[] rosters;
    [SerializeField] private EconomyConfigSO[] economies;

    private readonly List<MapDefinition> mapOpts = new();
    private readonly List<TacticDefinition> atkOpts = new();
    private readonly List<TacticDefinition> defOpts = new();
    private readonly List<TeamStrategyProfileSO> stratOpts = new();
    private readonly List<TeamRosterSO> rosterOpts = new();
    private readonly List<EconomyConfigSO> econOpts = new();

    private void Start()
    {
        if (errorText != null) errorText.text = "";

        BuildMapDropdown();
        BuildStrategyDropdowns();
        BuildRosterDropdowns();
        BuildEconomyDropdown();

        mapDropdown.onValueChanged.AddListener(_ => RebuildTacticsForSelectedMap());

        RebuildTacticsForSelectedMap();
    }

    private void BuildMapDropdown()
    {
        mapOpts.Clear();
        mapDropdown.ClearOptions();

        var names = new List<string>();
        foreach (var m in maps)
        {
            if (m == null) continue;
            mapOpts.Add(m);
            names.Add(m.mapId);
        }

        mapDropdown.AddOptions(names);
    }

    private void RebuildTacticsForSelectedMap()
    {
        atkOpts.Clear();
        defOpts.Clear();
        atkTacticDropdown.ClearOptions();
        defTacticDropdown.ClearOptions();

        MapDefinition selectedMap = GetSelected(mapDropdown, mapOpts);
        if (selectedMap == null) return;

        var atkNames = new List<string>();
        var defNames = new List<string>();

        foreach (var t in tactics)
        {
            if (t == null || t.map == null) continue;
            if (t.map != selectedMap) continue;

            if (t.side == Side.Attack)
            {
                atkOpts.Add(t);
                atkNames.Add(t.tacticName);
            }
            else if (t.side == Side.Defense)
            {
                defOpts.Add(t);
                defNames.Add(t.tacticName);
            }
        }

        atkTacticDropdown.AddOptions(atkNames);
        defTacticDropdown.AddOptions(defNames);
    }

    private void BuildStrategyDropdowns()
    {
        stratOpts.Clear();
        stratADropdown.ClearOptions();
        stratBDropdown.ClearOptions();

        var names = new List<string>();
        foreach (var s in strategies)
        {
            if (s == null) continue;
            stratOpts.Add(s);
            names.Add(s.profileName);
        }

        stratADropdown.AddOptions(names);
        stratBDropdown.AddOptions(new List<string>(names));
    }

    private void BuildRosterDropdowns()
    {
        rosterOpts.Clear();
        rosterADropdown.ClearOptions();
        rosterBDropdown.ClearOptions();

        var names = new List<string>();
        foreach (var r in rosters)
        {
            if (r == null) continue;
            rosterOpts.Add(r);
            names.Add(r.teamName);
        }

        rosterADropdown.AddOptions(names);
        rosterBDropdown.AddOptions(new List<string>(names));
    }

    private void BuildEconomyDropdown()
    {
        econOpts.Clear();
        economyDropdown.ClearOptions();

        var names = new List<string>();
        foreach (var e in economies)
        {
            if (e == null) continue;
            econOpts.Add(e);
            names.Add(e.name);
        }

        economyDropdown.AddOptions(names);
    }

    public void StartMatch()
    {
        if (errorText != null) errorText.text = "";

        var gs = GameStateManager.I;
        if (gs == null)
        {
            SetError("GameStateManager not found. Add it to MainMenu scene and run from MainMenu.");
            return;
        }

        var map = GetSelected(mapDropdown, mapOpts);
        var atk = GetSelected(atkTacticDropdown, atkOpts);
        var def = GetSelected(defTacticDropdown, defOpts);

        var stratA = GetSelected(stratADropdown, stratOpts);
        var stratB = GetSelected(stratBDropdown, stratOpts);

        var rosterA = GetSelected(rosterADropdown, rosterOpts);
        var rosterB = GetSelected(rosterBDropdown, rosterOpts);

        var econ = GetSelected(economyDropdown, econOpts);

        if (map == null) { SetError("Select a map."); return; }
        if (atk == null) { SetError("Select an Attack tactic for this map."); return; }
        if (def == null) { SetError("Select a Defense tactic for this map."); return; }
        if (atk.map != map || def.map != map) { SetError("Selected tactics must match selected map."); return; }
        if (atk.side != Side.Attack) { SetError("Attack tactic has wrong side."); return; }
        if (def.side != Side.Defense) { SetError("Defense tactic has wrong side."); return; }

        if (rosterA == null || rosterB == null) { SetError("Select rosters for both teams."); return; }
        if (econ == null) { SetError("Select economy config."); return; }

        gs.selectedMap = map;
        gs.attackTactic = atk;
        gs.defenseTactic = def;
        gs.strategyA = stratA;
        gs.strategyB = stratB;
        gs.rosterA = rosterA;
        gs.rosterB = rosterB;
        gs.economy = econ;

        SceneManager.LoadScene(SceneRoutes.MatchView);
    }

    private void SetError(string msg)
    {
        Debug.LogError(msg);
        if (errorText != null) errorText.text = msg;
    }

    private static T GetSelected<T>(TMP_Dropdown dd, List<T> list) where T : class
    {
        if (dd == null || list == null || list.Count == 0) return null;
        int i = Mathf.Clamp(dd.value, 0, list.Count - 1);
        return list[i];
    }
}