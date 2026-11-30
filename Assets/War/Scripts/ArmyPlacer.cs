using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class ArmyPlacer : MonoBehaviour
{
    [Header("Referenzen")]
    [SerializeField] private BattleManager battleManager;
    [SerializeField] private Camera mainCamera;
    [SerializeField] private List<UnitData> availableUnits = new();

    [Header("Pinsel & Spielfeld-Grenzen")]
    [SerializeField] private float brushSpacing = 0.85f;
    [SerializeField] private float eraseRadius = 0.65f;
    [SerializeField] private float centerGap = 0.4f;
    [SerializeField] private Vector2 playAreaMin = new(-11f, -5.5f);
    [SerializeField] private Vector2 playAreaMax = new(11f, 5.5f);

    [Header("UI Elemente")]
    [SerializeField] private GameObject placementPanel;
    [SerializeField] private Transform unitButtonContainer;
    [SerializeField] private Button unitButtonTemplate;
    [SerializeField] private Button startBattleButton;
    [SerializeField] private Button clearBoardButton;
    [SerializeField] private GameObject victoryPanel;
    [SerializeField] private TMP_Text winnerText;
    [SerializeField] private Button resetButton;

    private readonly List<Image> _buttonBackgrounds = new();
    private int _selectedIndex;
    private bool _pointerStartedOnUI;
    private LineRenderer _centerLine;

    private RectTransform _tooltipRect;
    private TMP_Text _tooltipText;
    private TMP_FontAsset _tooltipFont;

    private void Awake()
    {
        if (mainCamera == null)
            mainCamera = Camera.main;

        BuildUnitButtons();
        CreateCenterLine();
        SetupVictoryUI();

        if (startBattleButton != null)
            startBattleButton.onClick.AddListener(() => battleManager.StartBattle());

        if (clearBoardButton != null)
            clearBoardButton.onClick.AddListener(() => battleManager.ClearBattlefield());
    }

    private void OnEnable()
    {
        battleManager.OnStateChanged += HandleStateChanged;
        battleManager.OnBattleEnded += HandleBattleEnded;
    }

    private void OnDisable()
    {
        battleManager.OnStateChanged -= HandleStateChanged;
        battleManager.OnBattleEnded -= HandleBattleEnded;
    }

    private void Start()
    {
        SelectUnit(0);
        HandleStateChanged(battleManager.State);
    }

    private void Update()
    {
        if (battleManager.State != BattleState.Placement) return;

        HandleNumberHotkeys();
        HandleMouseDrawing();
    }

    private void SetupVictoryUI()
    {
        if (victoryPanel == null)
        {
            CreateFallbackVictoryPanel();
            return;
        }

        if (winnerText == null)
            winnerText = victoryPanel.GetComponentInChildren<TMP_Text>(true);

        if (resetButton == null)
            resetButton = victoryPanel.GetComponentInChildren<Button>(true);

        if (resetButton != null)
            resetButton.onClick.AddListener(() => battleManager.ResetToPlacement());
    }

    private void CreateFallbackVictoryPanel()
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas == null)
            canvas = FindAnyObjectByType<Canvas>();

        GameObject panelObj = new("VictoryPanel", typeof(RectTransform), typeof(Image));
        panelObj.transform.SetParent(canvas.transform, false);
        victoryPanel = panelObj;

        RectTransform panelRect = panelObj.GetComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0.5f, 0.5f);
        panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.sizeDelta = new Vector2(480f, 200f);
        panelRect.anchoredPosition = Vector2.zero;

        Image panelBg = panelObj.GetComponent<Image>();
        panelBg.color = new Color(0.1f, 0.1f, 0.1f, 0.9f);

  
        GameObject textObj = new("WinnerText", typeof(RectTransform), typeof(TextMeshProUGUI));
        textObj.transform.SetParent(panelObj.transform, false);

        RectTransform textRect = textObj.GetComponent<RectTransform>();
        textRect.anchorMin = new Vector2(0.05f, 0.45f);
        textRect.anchorMax = new Vector2(0.95f, 0.9f);
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        winnerText = textObj.GetComponent<TextMeshProUGUI>();
        if (_tooltipFont != null)
            winnerText.font = _tooltipFont;
        winnerText.fontSize = 34f;
        winnerText.fontStyle = FontStyles.Bold;
        winnerText.color = new Color(1f, 0.85f, 0.3f, 1f);
        winnerText.alignment = TextAlignmentOptions.Center;

        GameObject btnObj = new("ResetButton", typeof(RectTransform), typeof(Image), typeof(Button));
        btnObj.transform.SetParent(panelObj.transform, false);

        RectTransform btnRect = btnObj.GetComponent<RectTransform>();
        btnRect.anchorMin = new Vector2(0.5f, 0.12f);
        btnRect.anchorMax = new Vector2(0.5f, 0.12f);
        btnRect.pivot = new Vector2(0.5f, 0f);
        btnRect.sizeDelta = new Vector2(210f, 52f);
        btnRect.anchoredPosition = Vector2.zero;

        Image btnBg = btnObj.GetComponent<Image>();
        btnBg.color = new Color(0.25f, 0.65f, 0.3f, 1f);

        resetButton = btnObj.GetComponent<Button>();
        resetButton.onClick.AddListener(() => battleManager.ResetToPlacement());

        GameObject btnLabelObj = new("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        btnLabelObj.transform.SetParent(btnObj.transform, false);

        RectTransform labelRect = btnLabelObj.GetComponent<RectTransform>();
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;

        TMP_Text btnText = btnLabelObj.GetComponent<TextMeshProUGUI>();
        if (_tooltipFont != null)
            btnText.font = _tooltipFont;
        btnText.text = "Neu aufstellen (R)";
        btnText.fontSize = 20f;
        btnText.color = Color.white;
        btnText.alignment = TextAlignmentOptions.Center;

        victoryPanel.SetActive(false);
    }

    private void HandleNumberHotkeys()
    {
        if (Keyboard.current == null) return;

        Key[] numberKeys =
        {
            Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4,
            Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9
        };

        int max = Mathf.Min(availableUnits.Count, numberKeys.Length);
        for (int i = 0; i < max; i++)
        {
            if (Keyboard.current[numberKeys[i]].wasPressedThisFrame)
                SelectUnit(i);
        }
    }

    private void HandleMouseDrawing()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null || availableUnits.Count == 0) return;

        bool leftDown = mouse.leftButton.isPressed;
        bool rightDown = mouse.rightButton.isPressed;

        if (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)
        {
            _pointerStartedOnUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }

        if (!leftDown && !rightDown)
        {
            _pointerStartedOnUI = false;
            return;
        }

        if (_pointerStartedOnUI) return;

        Vector2 screenPos = mouse.position.ReadValue();
        Vector3 world = mainCamera.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, -mainCamera.transform.position.z));
        Vector2 pos = new(world.x, world.y);

        if (pos.x < playAreaMin.x || pos.x > playAreaMax.x || pos.y < playAreaMin.y || pos.y > playAreaMax.y)
            return;

        if (rightDown)
        {
            Unit toErase = FindUnitNear(pos, eraseRadius);
            if (toErase != null)
                battleManager.RemoveUnit(toErase);
            return;
        }

        if (Mathf.Abs(pos.x) < centerGap) return;

        if (FindUnitNear(pos, brushSpacing) == null)
        {
            Team team = pos.x < 0f ? Team.Left : Team.Right;
            battleManager.SpawnSingleUnit(availableUnits[_selectedIndex], team, pos);
        }
    }

    private Unit FindUnitNear(Vector2 pos, float radius)
    {
        float sqrRadius = radius * radius;
        Unit closest = null;
        float minSqr = sqrRadius;

        CheckList(battleManager.LeftUnits, pos, ref closest, ref minSqr);
        CheckList(battleManager.RightUnits, pos, ref closest, ref minSqr);

        return closest;
    }

    private static void CheckList(IReadOnlyList<Unit> list, Vector2 pos, ref Unit closest, ref float minSqr)
    {
        for (int i = 0; i < list.Count; i++)
        {
            Unit u = list[i];
            if (u == null || !u.IsAlive) continue;

            float d = ((Vector2)u.transform.position - pos).sqrMagnitude;
            if (d < minSqr)
            {
                minSqr = d;
                closest = u;
            }
        }
    }

    private void BuildUnitButtons()
    {
        if (unitButtonTemplate == null || unitButtonContainer == null) return;

        TMP_Text templateLabel = unitButtonTemplate.GetComponentInChildren<TMP_Text>(true);
        if (templateLabel != null)
            _tooltipFont = templateLabel.font;

        unitButtonTemplate.gameObject.SetActive(false);

        for (int i = 0; i < availableUnits.Count; i++)
        {
            UnitData data = availableUnits[i];
            if (data == null) continue;

            int index = i;
            Button btn = Instantiate(unitButtonTemplate, unitButtonContainer);
            btn.gameObject.SetActive(true);
            btn.name = $"Btn_{data.name}";
            btn.onClick.AddListener(() => SelectUnit(index));

            if (btn.TryGetComponent(out RectTransform btnRect))
                btnRect.sizeDelta = new Vector2(95f, 95f);

            LayoutElement le = btn.GetComponent<LayoutElement>();
            if (le == null) le = btn.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = 95f;
            le.preferredHeight = 95f;

            Image bg = btn.GetComponent<Image>();
            _buttonBackgrounds.Add(bg);

            TMP_Text label = btn.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
                label.gameObject.SetActive(false);

            Transform iconTransform = btn.transform.Find("Icon");
            if (iconTransform != null && iconTransform.TryGetComponent(out Image iconImg))
            {
                RectTransform iconRect = iconImg.rectTransform;
                iconRect.anchorMin = new Vector2(0.12f, 0.12f);
                iconRect.anchorMax = new Vector2(0.88f, 0.88f);
                iconRect.offsetMin = Vector2.zero;
                iconRect.offsetMax = Vector2.zero;
                iconRect.localScale = Vector3.one;

                if (data.idleAnim.frames != null && data.idleAnim.frames.Length > 0)
                {
                    iconImg.sprite = data.idleAnim.frames[0];
                    iconImg.preserveAspect = true;
                }
            }

            string displayName = string.IsNullOrEmpty(data.unitName) ? data.name : data.unitName;
            UnitButtonHover hover = btn.gameObject.AddComponent<UnitButtonHover>();
            hover.Init(this, displayName, btn.GetComponent<RectTransform>());
        }
    }

    public void ShowUnitTooltip(string unitName, RectTransform buttonRect)
    {
        if (battleManager.State != BattleState.Placement) return;

        if (_tooltipRect == null)
            CreateTooltip();

        _tooltipText.text = unitName;
        _tooltipRect.gameObject.SetActive(true);
        _tooltipRect.SetAsLastSibling();
        LayoutRebuilder.ForceRebuildLayoutImmediate(_tooltipRect);

        Vector3[] corners = new Vector3[4];
        buttonRect.GetWorldCorners(corners);
        _tooltipRect.position = (corners[1] + corners[2]) * 0.5f;
        _tooltipRect.anchoredPosition += new Vector2(0f, 10f);
    }

    public void HideUnitTooltip()
    {
        if (_tooltipRect != null)
            _tooltipRect.gameObject.SetActive(false);
    }

    private void CreateTooltip()
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas == null)
            canvas = FindAnyObjectByType<Canvas>();

        GameObject tooltipObj = new("UnitHoverTooltip", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
        tooltipObj.transform.SetParent(canvas.transform, false);

        _tooltipRect = tooltipObj.GetComponent<RectTransform>();
        _tooltipRect.pivot = new Vector2(0.5f, 0f);

        Image bg = tooltipObj.GetComponent<Image>();
        bg.color = new Color(0.12f, 0.12f, 0.12f, 0.92f);
        bg.raycastTarget = false;

        HorizontalLayoutGroup layout = tooltipObj.GetComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(14, 14, 6, 6);
        layout.childAlignment = TextAnchor.MiddleCenter;

        ContentSizeFitter fitter = tooltipObj.GetComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        GameObject textObj = new("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        textObj.transform.SetParent(tooltipObj.transform, false);

        _tooltipText = textObj.GetComponent<TextMeshProUGUI>();
        if (_tooltipFont != null)
            _tooltipText.font = _tooltipFont;
        _tooltipText.fontSize = 18f;
        _tooltipText.color = Color.white;
        _tooltipText.alignment = TextAlignmentOptions.Center;
        _tooltipText.textWrappingMode = TextWrappingModes.NoWrap;
        _tooltipText.raycastTarget = false;
    }

    private void SelectUnit(int index)
    {
        if (availableUnits.Count == 0) return;
        _selectedIndex = Mathf.Clamp(index, 0, availableUnits.Count - 1);

        for (int i = 0; i < _buttonBackgrounds.Count; i++)
        {
            if (_buttonBackgrounds[i] != null)
                _buttonBackgrounds[i].color = (i == _selectedIndex)
                    ? new Color(1f, 0.85f, 0.3f, 1f)
                    : new Color(0.2f, 0.2f, 0.2f, 0.85f);
        }
    }

    private void HandleStateChanged(BattleState state)
    {
        HideUnitTooltip();

        if (placementPanel != null)
            placementPanel.SetActive(state == BattleState.Placement);

        if (victoryPanel != null)
        {
            victoryPanel.SetActive(state == BattleState.Finished);
            if (state == BattleState.Finished)
                victoryPanel.transform.SetAsLastSibling();
        }

        if (_centerLine != null)
            _centerLine.enabled = (state == BattleState.Placement);
    }

    private void HandleBattleEnded(string message)
    {
        if (winnerText != null)
            winnerText.text = message;
    }

    private void CreateCenterLine()
    {
        GameObject lineObj = new("CenterDividerLine");
        lineObj.transform.SetParent(transform);
        _centerLine = lineObj.AddComponent<LineRenderer>();
        _centerLine.positionCount = 2;
        _centerLine.SetPosition(0, new Vector3(0f, playAreaMin.y, 0f));
        _centerLine.SetPosition(1, new Vector3(0f, playAreaMax.y, 0f));
        _centerLine.startWidth = 0.06f;
        _centerLine.endWidth = 0.06f;
        _centerLine.sortingOrder = -5000;
        _centerLine.material = new Material(Shader.Find("Sprites/Default"));
        _centerLine.startColor = new Color(1f, 1f, 1f, 0.35f);
        _centerLine.endColor = new Color(1f, 1f, 1f, 0.35f);
    }
}

public class UnitButtonHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private ArmyPlacer _placer;
    private string _unitName;
    private RectTransform _rect;

    public void Init(ArmyPlacer placer, string unitName, RectTransform rect)
    {
        _placer = placer;
        _unitName = unitName;
        _rect = rect;
    }

    public void OnPointerEnter(PointerEventData eventData) => _placer?.ShowUnitTooltip(_unitName, _rect);
    public void OnPointerExit(PointerEventData eventData) => _placer?.HideUnitTooltip();
    private void OnDisable() => _placer?.HideUnitTooltip();
}