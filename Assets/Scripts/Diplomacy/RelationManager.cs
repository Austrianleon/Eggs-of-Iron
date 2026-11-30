using System.Collections.Generic;
using EggsOfIron.Map;
using Render.Common;
using UnityEngine;

// Relations between nations. A nation is identified by its state ID from the map.
public class RelationManager : MonoBehaviour
{
    public const int MarriageThreshold = 60;

    [SerializeField] private int giftBonus = 10;
    [SerializeField] private int samePeopleValue = 40;

    private Dictionary<string, int> relations = new();
    private HashSet<string> alliances = new();

    // Start value of two nations = how much their peoples like each other,
    // weighted by the share of each people in the nation's population.
    public void SetStartValues(WorldMapData map, IMapPolitics politics)
    {
        relations.Clear();
        alliances.Clear();
        Dictionary<int, Dictionary<Cultures, double>> shares = PeopleShares(map, politics);

        foreach (var first in shares)
        {
            foreach (var second in shares)
            {
                if (first.Key >= second.Key) continue;   // every pair only once

                double value = 0;
                foreach (var a in first.Value)
                    foreach (var b in second.Value)
                        value += a.Value * b.Value * PeopleValue(a.Key, b.Key);

                ChangeRelation(first.Key, second.Key, Mathf.RoundToInt((float)value));
            }
        }
    }

    // For every nation: which share (0 to 1) of its population belongs to which people.
    private Dictionary<int, Dictionary<Cultures, double>> PeopleShares(WorldMapData map, IMapPolitics politics)
    {
        var people = new Dictionary<int, Dictionary<Cultures, double>>();

        foreach (MapSettlement settlement in map.Settlements)
        {
            if (!map.TryGetCell(settlement.CellId, out MapCell cell)) continue;
            int nation = politics.Owner(cell);
            if (nation == 0) continue;   // neutral land
            if (!map.Provinces.TryGetValue(cell.Province, out MapRegion province) || province.Culture == null) continue;

            if (!people.ContainsKey(nation)) people[nation] = new Dictionary<Cultures, double>();
            Cultures culture = province.Culture.Value;
            people[nation].TryGetValue(culture, out double count);
            people[nation][culture] = count + settlement.Inhabitants;
        }

        var shares = new Dictionary<int, Dictionary<Cultures, double>>();
        foreach (var nation in people)
        {
            double total = 0;
            foreach (double count in nation.Value.Values) total += count;
            if (total <= 0) continue;

            shares[nation.Key] = new Dictionary<Cultures, double>();
            foreach (var entry in nation.Value)
                shares[nation.Key][entry.Key] = entry.Value / total;
        }
        return shares;
    }

    private int PeopleValue(Cultures a, Cultures b)
    {
        if (a == b) return samePeopleValue;
        if (IsPair(a, b, Cultures.OGRES, Cultures.ELVES)) return -40;
        if (IsPair(a, b, Cultures.HUMAN, Cultures.ELVES)) return -10;
        if (IsPair(a, b, Cultures.ELVES, Cultures.GNOMES)) return 20;
        if (IsPair(a, b, Cultures.HUMAN, Cultures.OGRES)) return -50;
        if (IsPair(a, b, Cultures.HUMAN, Cultures.GNOMES)) return 30;
        if (IsPair(a, b, Cultures.OGRES, Cultures.GNOMES)) return -20;
        return 0;
    }

    private bool IsPair(Cultures a, Cultures b, Cultures x, Cultures y)
    {
        return (a == x && b == y) || (a == y && b == x);
    }

    public bool IsAllied(int a, int b)
    {
        return alliances.Contains(MakeKey(a, b));
    }

    public void GiveGift(int from, int to)
    {
        ChangeRelation(from, to, giftBonus);
    }

    public bool TryMarry(int a, int b)
    {
        if (GetRelation(a, b) >= MarriageThreshold)
        {
            alliances.Add(MakeKey(a, b));
            return true;
        }
        return false;
    }

    private string MakeKey(int a, int b)
    {
        if (a < b)
            return a + "|" + b;
        return b + "|" + a;
    }

    public int GetRelation(int a, int b)
    {
        relations.TryGetValue(MakeKey(a, b), out int result);
        return result;
    }

    public void ChangeRelation(int a, int b, int amount)
    {
        int newValue = Mathf.Clamp(GetRelation(a, b) + amount, -100, 100);
        relations[MakeKey(a, b)] = newValue;
    }
}
