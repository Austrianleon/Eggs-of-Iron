using System.Collections.Generic;
using UnityEngine;

public enum Team { Left, Right }
public enum UnitState { Idle, Walk, Attack, Dead }

public class Unit : MonoBehaviour
{
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private GameObject healthBarRoot;
    [SerializeField] private Transform healthBarFill;

    public UnitData Data { get; private set; }
    public Team Team { get; private set; }
    public bool IsAlive { get; private set; } = true;

    private BattleManager _manager;
    private float _currentHealth;
    private float _attackTimer;
    private float _retargetTimer;
    private Unit _target;

    private UnitState _state;
    private float _animTimer;
    private int _animFrame;
    private bool _hasTriggeredAttackHit;

    private float _hurtTimer;
    private float _hurtCooldown;
    private float _hurtDuration;

    public void Initialize(UnitData data, Team team, BattleManager manager)
    {
        Data = data;
        Team = team;
        _manager = manager;
        _currentHealth = data.maxHealth;

        transform.localScale = Vector3.one * data.scale;
        spriteRenderer.flipX = (team == Team.Right);

        if (healthBarRoot != null)
        {
            if (data.scale > 0f)
                healthBarRoot.transform.localScale /= data.scale;

            healthBarRoot.SetActive(false);
        }

        _retargetTimer = Random.Range(0f, 0.25f);
        SetState(UnitState.Idle, forceRestart: true);

        if (Data.idleAnim.frames != null && Data.idleAnim.frames.Length > 0)
        {
            _animFrame = Random.Range(0, Data.idleAnim.frames.Length);
            spriteRenderer.sprite = Data.idleAnim.frames[_animFrame];
        }

        UpdateSortingOrder();
    }

    public void TickIdle(float dt)
    {
        if (!IsAlive) return;
        SetState(UnitState.Idle);
        AdvanceAnimation(dt);
    }

    public void Tick(float dt)
    {
        if (!IsAlive) return;

        _attackTimer -= dt;
        _retargetTimer -= dt;
        if (_hurtCooldown > 0f) _hurtCooldown -= dt;

        // 1. Laufenden Angriff sauber zu Ende animieren
        if (_state == UnitState.Attack)
        {
            bool finished = AdvanceAnimation(dt);

            int maxFrame = Mathf.Max(0, (Data.attackAnim.frames?.Length ?? 1) - 1);
            int hitFrame = Mathf.Clamp(Data.attackHitFrame, 0, maxFrame);

            if (!_hasTriggeredAttackHit && _animFrame >= hitFrame)
            {
                _hasTriggeredAttackHit = true;
                ExecuteAttackHit();
            }

            if (finished)
                SetState(UnitState.Idle);

            UpdateHurtOverlay(dt);
            return;
        }

        if (_target == null || !_target.IsAlive || _retargetTimer <= 0f)
        {
            _target = FindNearestEnemy();
            _retargetTimer = 0.25f;
        }

        if (_target == null)
        {
            SetState(UnitState.Idle);
            AdvanceAnimation(dt);
            UpdateHurtOverlay(dt);
            return;
        }

        Vector2 pos = transform.position;
        Vector2 toTarget = (Vector2)_target.transform.position - pos;
        float sqrDist = toTarget.sqrMagnitude;
        float range = Data.attackRange;

        spriteRenderer.flipX = toTarget.x < 0f;

        if (sqrDist <= range * range)
        {
            if (_attackTimer <= 0f)
            {
                _attackTimer = Data.attackCooldown;
                _hasTriggeredAttackHit = false;
                SetState(UnitState.Attack, forceRestart: true);
            }
            else
            {
                SetState(UnitState.Idle);
                AdvanceAnimation(dt);
            }
        }
        else
        {
            SetState(UnitState.Walk);
            AdvanceAnimation(dt);

            Vector2 moveDir = toTarget.normalized + ComputeSeparation(pos) * 1.5f;
            transform.position = pos + moveDir.normalized * (Data.moveSpeed * dt);
            UpdateSortingOrder();
        }

        UpdateHurtOverlay(dt);
    }

    public bool TickDeathAnimation(float dt)
    {
        if (Data.deathAnim.frames == null || Data.deathAnim.frames.Length == 0)
        {
            FinishCorpse();
            return true;
        }

        bool finished = AdvanceAnimation(dt);
        if (finished)
            FinishCorpse();

        return finished;
    }

    private void FinishCorpse()
    {
        spriteRenderer.sortingOrder = -10000;
        enabled = false;
    }

    private void ExecuteAttackHit()
    {
        if (_target == null || !_target.IsAlive) return;

        if (Data.projectilePrefab != null)
        {
            float dirX = spriteRenderer.flipX ? -1f : 1f;
            Vector3 offset = new Vector3(
                Data.projectileSpawnOffset.x * dirX,
                Data.projectileSpawnOffset.y,
                0f) * Data.scale;

            Projectile proj = Instantiate(Data.projectilePrefab, transform.position + offset, Quaternion.identity);
            proj.Launch(
                _manager,
                Team,
                _target,
                Data.damage,
                Data.projectileSpeed,
                Data.projectileArcHeight,
                Data.projectileSplashRadius,
                Data.projectileSpin);
            return;
        }

        _target.TakeDamage(Data.damage, false);

        if (Data.cleaveRadius > 0f)
        {
            List<Unit> enemies = _manager.GetEnemies(Team);
            Vector2 center = _target.transform.position;
            float sqrCleave = Data.cleaveRadius * Data.cleaveRadius;
            float cleaveDmg = Data.damage * Data.cleaveMultiplier;

            for (int i = enemies.Count - 1; i >= 0; i--)
            {
                Unit enemy = enemies[i];
                if (enemy == _target || !enemy.IsAlive) continue;

                if (((Vector2)enemy.transform.position - center).sqrMagnitude <= sqrCleave)
                    enemy.TakeDamage(cleaveDmg, false);
            }
        }
    }

    public void TakeDamage(float amount, bool isRanged = false)
    {
        if (!IsAlive) return;

        if (isRanged)
            amount *= (1f - Data.rangedDamageReduction);

        _currentHealth -= amount;

        if (healthBarRoot != null && healthBarFill != null)
        {
            healthBarRoot.SetActive(true);
            float ratio = Mathf.Clamp01(_currentHealth / Data.maxHealth);
            healthBarFill.localScale = new Vector3(ratio, 1f, 1f);
        }

        if (_currentHealth <= 0f)
        {
            Die();
            return;
        }

        if (_hurtCooldown <= 0f && Data.hurtAnim.frames != null && Data.hurtAnim.frames.Length > 0)
        {
            _hurtDuration = Data.hurtAnim.frames.Length / Mathf.Max(1f, Data.hurtAnim.fps);
            _hurtTimer = _hurtDuration;
            _hurtCooldown = _hurtDuration + 0.2f;
        }
    }

    private void UpdateHurtOverlay(float dt)
    {
        if (_hurtTimer <= 0f) return;

        _hurtTimer -= dt;
        Sprite[] frames = Data.hurtAnim.frames;
        if (frames == null || frames.Length == 0) return;

        float elapsed = _hurtDuration - Mathf.Max(0f, _hurtTimer);
        int idx = Mathf.Clamp(Mathf.FloorToInt(elapsed * Data.hurtAnim.fps), 0, frames.Length - 1);
        spriteRenderer.sprite = frames[idx];
    }

    private void Die()
    {
        IsAlive = false;
        _hurtTimer = 0f;

        if (healthBarRoot != null)
            healthBarRoot.SetActive(false);

        SetState(UnitState.Dead, forceRestart: true);
        _manager.RegisterDyingUnit(this);
    }

    private void SetState(UnitState newState, bool forceRestart = false)
    {
        if (_state == newState && !forceRestart) return;

        _state = newState;
        _animTimer = 0f;
        _animFrame = 0;

        SpriteAnimation anim = GetCurrentAnimation();
        if (anim.frames != null && anim.frames.Length > 0)
            spriteRenderer.sprite = anim.frames[0];
    }

    private bool AdvanceAnimation(float dt)
    {
        SpriteAnimation anim = GetCurrentAnimation();
        if (anim.frames == null || anim.frames.Length == 0)
            return true;

        float frameDuration = 1f / Mathf.Max(1f, anim.fps);
        _animTimer += dt;

        while (_animTimer >= frameDuration)
        {
            _animTimer -= frameDuration;
            _animFrame++;

            if (_animFrame >= anim.frames.Length)
            {
                if (anim.loop)
                {
                    _animFrame = 0;
                }
                else
                {
                    _animFrame = anim.frames.Length - 1;
                    spriteRenderer.sprite = anim.frames[_animFrame];
                    return true;
                }
            }
        }

        spriteRenderer.sprite = anim.frames[_animFrame];
        return false;
    }

    private SpriteAnimation GetCurrentAnimation()
    {
        return _state switch
        {
            UnitState.Walk => Data.walkAnim,
            UnitState.Attack => Data.attackAnim,
            UnitState.Dead => Data.deathAnim,
            _ => Data.idleAnim
        };
    }

    private Unit FindNearestEnemy()
    {
        List<Unit> enemies = _manager.GetEnemies(Team);
        Unit nearest = null;
        float minSqrDist = float.MaxValue;
        Vector2 pos = transform.position;

        for (int i = 0; i < enemies.Count; i++)
        {
            Unit candidate = enemies[i];
            if (!candidate.IsAlive) continue;

            float d = ((Vector2)candidate.transform.position - pos).sqrMagnitude;
            if (d < minSqrDist)
            {
                minSqrDist = d;
                nearest = candidate;
            }
        }
        return nearest;
    }

    private Vector2 ComputeSeparation(Vector2 pos)
    {
        List<Unit> allies = _manager.GetAllies(Team);
        Vector2 push = Vector2.zero;
        float sqrRadius = Data.separationRadius * Data.separationRadius;

        for (int i = 0; i < allies.Count; i++)
        {
            Unit other = allies[i];
            if (other == this || !other.IsAlive) continue;

            Vector2 diff = pos - (Vector2)other.transform.position;
            float sqrDist = diff.sqrMagnitude;
            if (sqrDist > 0.0001f && sqrDist < sqrRadius)
                push += diff / sqrDist;
        }
        return Vector2.ClampMagnitude(push, 1.5f);
    }

    private void UpdateSortingOrder()
    {
        spriteRenderer.sortingOrder = Mathf.RoundToInt(-transform.position.y * 100f);
    }
}