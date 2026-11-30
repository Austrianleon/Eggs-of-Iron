using EggsOfIron.Map;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Shows the clicked nation on the Diplomacy page and handles the two buttons.
public class DiplomacyPanel : MonoBehaviour
{
    [Header("Rules")]
    [SerializeField] private int giftCost = 50;

    [Header("Scene")]
    [SerializeField] private WorldMapController map;
    [SerializeField] private MapInteractionController interaction;
    [SerializeField] private RelationManager relations;
    [SerializeField] private GameState game;
    [SerializeField] private TMP_Text infoText;
    [SerializeField] private TMP_Text messageText;
    [SerializeField] private Button giftButton;
    [SerializeField] private Button marryButton;

    private int _selectedProvince;

    private void OnEnable()
    {
        interaction.ProvinceSelected += OnProvinceSelected;
        game.Changed += Refresh;
    }

    private void OnDisable()
    {
        interaction.ProvinceSelected -= OnProvinceSelected;
        game.Changed -= Refresh;
    }

    private void Start()
    {
        giftButton.onClick.AddListener(SendGift);
        marryButton.onClick.AddListener(Marry);
        giftButton.interactable = false;
        marryButton.interactable = false;
    }

    public void OnProvinceSelected(int province)
    {
        if (province == 0 || !game.IsReady) return;   // 0 means water or nothing

        _selectedProvince = province;
        messageText.text = "";
        Refresh();
    }

    public void SendGift()
    {
        int nation = SelectedNation();
        if (nation == 0 || nation == game.PlayerNation) return;

        if (!game.TrySpend(giftCost))
        {
            messageText.text = "Not enough gold.";
            return;
        }
        relations.GiveGift(game.PlayerNation, nation);
        messageText.text = "Your gift was accepted.";
        game.Refresh();
    }

    public void Marry()
    {
        int nation = SelectedNation();
        if (nation == 0 || nation == game.PlayerNation) return;

        if (relations.TryMarry(game.PlayerNation, nation))
            messageText.text = "A royal wedding! You are allies now.";
        else
            messageText.text = "They refuse to marry.";
        game.Refresh();
    }

    // The nation that owns the selected province (0 = nobody).
    private int SelectedNation()
    {
        if (_selectedProvince == 0) return 0;
        foreach (MapCell cell in map.Data.Cells)
        {
            if (cell.Land && cell.Province == _selectedProvince) return map.Politics.Owner(cell);
        }
        return 0;
    }

    private void Refresh()
    {
        string goal = $"Allies: {game.AllyCount()} / {game.AlliesToWin}";
        int player = game.PlayerNation;
        int nation = SelectedNation();
        bool foreign = nation != 0 && nation != player;

        giftButton.interactable = foreign && !relations.IsAllied(player, nation) && game.Gold >= giftCost;
        marryButton.interactable = foreign && !relations.IsAllied(player, nation)
                                   && relations.GetRelation(player, nation) >= RelationManager.MarriageThreshold;

        if (_selectedProvince == 0)
        {
            infoText.text = $"You rule:\n{map.Data.States[player].Name}\n\nClick a province on the map.\n\n{goal}";
            return;
        }

        MapRegion province = map.Data.Provinces[_selectedProvince];
        string owner = nation == 0 ? "Unclaimed land" : map.Data.States[nation].Name;
        string people = province.Culture?.ToString() ?? "unknown";
        string text = $"{owner}\nProvince: {province.Name}\nPeople: {people}\n\n";

        if (nation == player)
            text += "This is your own nation.";
        else if (foreign)
            text += $"Relation: {relations.GetRelation(player, nation)}\n"
                    + (relations.IsAllied(player, nation) ? "Status: Allied" : "Status: Not allied");

        infoText.text = text + "\n\n" + goal;
    }
}
