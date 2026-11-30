using System;
using System.Globalization;
using EggsOfIron.Map;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Gold, calendar, population and the win condition. Also writes the top bar.
public class GameState : MonoBehaviour
{
    [Header("Rules")]
    [SerializeField] private int playerNation = 8;       // state ID in Tria.map.json
    [SerializeField] private int gold = 100;
    [SerializeField] private int peoplePerGold = 5000;   // income per month = population / this
    [SerializeField] private int alliesToWin = 3;

    [Header("Scene")]
    [SerializeField] private WorldMapController map;
    [SerializeField] private RelationManager relations;
    [SerializeField] private TMP_Text goldText;
    [SerializeField] private TMP_Text yearText;
    [SerializeField] private TMP_Text techText;
    [SerializeField] private TMP_Text populationText;
    [SerializeField] private Button nextMonthButton;
    [SerializeField] private GameObject winBanner;

    private int month = 1;
    private int year = 1;
    private int research;

    public event Action Changed;
    public bool IsReady { get; private set; }
    public int PlayerNation => playerNation;
    public int Gold => gold;
    public int AlliesToWin => alliesToWin;

    private void Start()
    {
        nextMonthButton.onClick.AddListener(NextMonth);
        winBanner.SetActive(false);
    }

    private void Update()
    {
        // The map builds itself in its own Start(), so wait until its data exists.
        if (!IsReady && map.Data != null) Begin();
    }

    public void Begin()
    {
        relations.SetStartValues(map.Data, map.Politics);
        IsReady = true;
        Refresh();
    }

    public void NextMonth()
    {
        if (!IsReady) return;

        month++;
        if (month > 12)
        {
            month = 1;
            year++;
        }
        gold += Income();
        research++;
        Refresh();
    }

    // Takes the gold only if there is enough of it.
    public bool TrySpend(int amount)
    {
        if (!IsReady || gold < amount) return false;
        gold -= amount;
        Refresh();
        return true;
    }

    public int Population()
    {
        double sum = 0;
        foreach (MapSettlement settlement in map.Data.Settlements)
        {
            if (map.Data.TryGetCell(settlement.CellId, out MapCell cell) && map.Politics.Owner(cell) == playerNation)
                sum += settlement.Inhabitants;
        }
        return (int)sum;
    }

    public int Income()
    {
        return Population() / peoplePerGold;
    }

    public int AllyCount()
    {
        int count = 0;
        foreach (int nation in map.Data.States.Keys)
        {
            if (nation != 0 && nation != playerNation && relations.IsAllied(playerNation, nation)) count++;
        }
        return count;
    }

    public void Refresh()
    {
        goldText.text = $"Gold: {gold} (+{Income()})";
        yearText.text = $"Year {year}, Month {month}";
        techText.text = $"Tech: {research}";
        populationText.text = "Population: " + Population().ToString("N0", CultureInfo.InvariantCulture);
        winBanner.SetActive(AllyCount() >= alliesToWin);
        Changed?.Invoke();
    }
}
