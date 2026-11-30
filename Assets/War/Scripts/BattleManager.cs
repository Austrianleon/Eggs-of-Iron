using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public enum BattleState { Placement, Fighting, Finished }

[System.Serializable]
public struct ArmySquad
{
    public UnitData unitData;
    public int count;
}

public class BattleManager : MonoBehaviour
{
    [Header("Setup")]
    [SerializeField] private Unit unitPrefab;
    [SerializeField] private float teamSpawnOffsetX = 6f;
    [SerializeField] private float unitSpacing = 0.75f;
    [SerializeField] private int rowsPerColumn = 8;

    [Header("Optionale Start-Armeen (leer lassen für freies Zeichnen)")]
    [SerializeField] private List<ArmySquad> leftArmy = new();
    [SerializeField] private List<ArmySquad> rightArmy = new();

    public BattleState State { get; private set; } = BattleState.Placement;
    public IReadOnlyList<Unit> LeftUnits => _leftUnits;
    public IReadOnlyList<Unit> RightUnits => _rightUnits;

    public event Action<BattleState> OnStateChanged;
    public event Action<string> OnBattleEnded;

    private readonly List<Unit> _leftUnits = new();
    private readonly List<Unit> _rightUnits = new();
    private readonly List<Unit> _dyingUnits = new();
    private readonly List<Unit> _corpses = new();

    private void Start()
    {
        SpawnPresetArmies();
        SetState(BattleState.Placement);
    }

    private void Update()
    {
        float dt = Time.deltaTime;

        for (int i = _dyingUnits.Count - 1; i >= 0; i--)
        {
            if (_dyingUnits[i].TickDeathAnimation(dt))
            {
                _corpses.Add(_dyingUnits[i]);
                _dyingUnits.RemoveAt(i);
            }
        }

        if (State == BattleState.Placement)
        {
            TickIdleAll(dt);

            if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
                StartBattle();
            return;
        }

        if (State == BattleState.Finished)
        {
            TickIdleAll(dt);

            if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
                ResetToPlacement();
            return;
        }

        for (int i = _leftUnits.Count - 1; i >= 0; i--)
            _leftUnits[i].Tick(dt);

        for (int i = _rightUnits.Count - 1; i >= 0; i--)
            _rightUnits[i].Tick(dt);

        if (_leftUnits.Count == 0 || _rightUnits.Count == 0)
        {
            string winner = _leftUnits.Count > 0 ? "Left Team wins!"
                          : _rightUnits.Count > 0 ? "Right Team wins!"
                          : "Draw!";
            Debug.Log(winner);
            OnBattleEnded?.Invoke(winner);
            SetState(BattleState.Finished);
        }
    }

    private void TickIdleAll(float dt)
    {
        for (int i = 0; i < _leftUnits.Count; i++) _leftUnits[i].TickIdle(dt);
        for (int i = 0; i < _rightUnits.Count; i++) _rightUnits[i].TickIdle(dt);
    }

    public void StartBattle()
    {
        if (State != BattleState.Placement) return;
        if (_leftUnits.Count == 0 || _rightUnits.Count == 0)
        {
            Debug.LogWarning("Both sides nead at least 1 unit!");
            return;
        }

        SetState(BattleState.Fighting);
    }

    public void ResetToPlacement()
    {
        ClearBattlefield();
        SetState(BattleState.Placement);
    }

    public Unit SpawnSingleUnit(UnitData data, Team team, Vector2 position)
    {
        if (data == null || unitPrefab == null) return null;

        Unit u = Instantiate(unitPrefab, new Vector3(position.x, position.y, 0f), Quaternion.identity);
        u.Initialize(data, team, this);

        if (team == Team.Left) _leftUnits.Add(u);
        else _rightUnits.Add(u);

        return u;
    }

    public void RemoveUnit(Unit unit)
    {
        if (unit == null) return;
        _leftUnits.Remove(unit);
        _rightUnits.Remove(unit);
        Destroy(unit.gameObject);
    }

    public void ClearBattlefield()
    {
        for (int i = 0; i < _leftUnits.Count; i++)
            if (_leftUnits[i] != null) Destroy(_leftUnits[i].gameObject);
        _leftUnits.Clear();

        for (int i = 0; i < _rightUnits.Count; i++)
            if (_rightUnits[i] != null) Destroy(_rightUnits[i].gameObject);
        _rightUnits.Clear();

        for (int i = 0; i < _dyingUnits.Count; i++)
            if (_dyingUnits[i] != null) Destroy(_dyingUnits[i].gameObject);
        _dyingUnits.Clear();

        for (int i = 0; i < _corpses.Count; i++)
            if (_corpses[i] != null) Destroy(_corpses[i].gameObject);
        _corpses.Clear();

        Projectile[] projectiles = FindObjectsByType<Projectile>();
        for (int i = 0; i < projectiles.Length; i++)
            Destroy(projectiles[i].gameObject);
    }

    public List<Unit> GetEnemies(Team team) => team == Team.Left ? _rightUnits : _leftUnits;
    public List<Unit> GetAllies(Team team) => team == Team.Left ? _leftUnits : _rightUnits;

    public void RegisterDyingUnit(Unit unit)
    {
        if (unit.Team == Team.Left) _leftUnits.Remove(unit);
        else _rightUnits.Remove(unit);

        _dyingUnits.Add(unit);
    }

    private void SetState(BattleState newState)
    {
        State = newState;
        OnStateChanged?.Invoke(newState);
    }

    private void SpawnPresetArmies()
    {
        SpawnArmy(leftArmy, Team.Left, -teamSpawnOffsetX, -1f);
        SpawnArmy(rightArmy, Team.Right, teamSpawnOffsetX, 1f);
    }

    private void SpawnArmy(List<ArmySquad> squads, Team team, float startX, float expandDirX)
    {
        int col = 0;

        foreach (ArmySquad squad in squads)
        {
            for (int i = 0; i < squad.count; i++)
            {
                int row = i % rowsPerColumn;
                int squadCol = i / rowsPerColumn;

                float x = startX + (col + squadCol) * unitSpacing * expandDirX;
                float y = (row - (rowsPerColumn - 1) * 0.5f) * unitSpacing;

                SpawnSingleUnit(squad.unitData, team, new Vector2(x, y));
            }

            col += Mathf.CeilToInt((float)squad.count / rowsPerColumn) + 1;
        }
    }
}