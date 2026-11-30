using System.Linq;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

[System.Serializable]
public struct SpriteAnimation
{
    public Sprite[] frames;
    public float fps;
    public bool loop;
}

[CreateAssetMenu(fileName = "NewUnit", menuName = "AutoBattler/UnitData")]
public class UnitData : ScriptableObject
{
    [Header("Allgemein")]
    public string unitName;
    public float scale = 1f;

    [Header("Auto-Importer (geslicte Textur hier reinziehen)")]
    public Texture2D sourceSheet;

    [Header("Animationen")]
    public SpriteAnimation idleAnim = new() { fps = 6f, loop = true };
    public SpriteAnimation walkAnim = new() { fps = 10f, loop = true };
    public SpriteAnimation attackAnim = new() { fps = 12f, loop = false };
    public SpriteAnimation hurtAnim = new() { fps = 12f, loop = false };
    public SpriteAnimation deathAnim = new() { fps = 10f, loop = false };
    public SpriteAnimation victoryAnim = new() { fps = 10f, loop = true };

    [Tooltip("Frame-Index (0-basiert) für Nahkampf-Treffer oder Projektil-Release")]
    public int attackHitFrame = 3;

    [Header("Kampfwerte")]
    public float maxHealth = 50f;
    public float damage = 10f;
    public float attackRange = 0.9f;
    public float attackCooldown = 1.1f;
    public float moveSpeed = 2.0f;
    public float separationRadius = 0.5f;
    [Range(0f, 0.95f)] public float rangedDamageReduction = 0f;

    [Header("Nahkampf-Spezial")]
    public float cleaveRadius = 0f;
    public float cleaveMultiplier = 0.35f;

    [Header("Fernkampf (leer lassen für Nahkampf)")]
    public Projectile projectilePrefab;
    public Vector2 projectileSpawnOffset = new(0.35f, 0.55f);
    public float projectileSpeed = 7f;
    [Tooltip("0 = gerade (Magier), > 0 = Bogenwurf (Bombe/Stein)")]
    public float projectileArcHeight = 0f;
    [Tooltip("> 0 = Flächenschaden beim Aufprall (z. B. Bombe)")]
    public float projectileSplashRadius = 0f;
    public bool projectileSpin = false;

#if UNITY_EDITOR
    [ContextMenu("Auto-Fill Animations From Sheet")]
    private void AutoFillFromSheet()
    {
        if (sourceSheet == null)
        {
            Debug.LogWarning("Bitte zuerst eine geslicte Textur in 'Source Sheet' ziehen.");
            return;
        }

        string path = AssetDatabase.GetAssetPath(sourceSheet);
        Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(path)
            .OfType<Sprite>()
            .OrderByDescending(s => Mathf.RoundToInt(s.rect.y))
            .ThenBy(s => s.rect.x)
            .ToArray();

        if (sprites.Length < 24)
        {
            Debug.LogWarning($"Erwartet mindestens 24 Sprites (gefunden: {sprites.Length}). Wurde als 6x5 bzw. 6x6 geslict?");
            return;
        }

        idleAnim.frames = sprites[0..4];
        walkAnim.frames = sprites[4..10];
        attackAnim.frames = sprites[10..16];
        hurtAnim.frames = sprites[16..18];
        deathAnim.frames = sprites[18..24];

        if (sprites.Length >= 30)
            victoryAnim.frames = sprites[24..30];

        EditorUtility.SetDirty(this);
        Debug.Log($"{name}: {sprites.Length} Frames erfolgreich zugeordnet.");
    }
#endif
}