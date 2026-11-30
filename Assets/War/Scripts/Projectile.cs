using System.Collections.Generic;
using UnityEngine;

public class Projectile : MonoBehaviour
{
    private BattleManager _manager;
    private Team _shooterTeam;
    private Unit _target;
    private Vector3 _startPos;
    private Vector3 _targetPos;
    private float _damage;
    private float _duration;
    private float _elapsed;
    private float _arcHeight;
    private float _splashRadius;
    private bool _spin;

    public void Launch(
        BattleManager manager,
        Team shooterTeam,
        Unit target,
        float damage,
        float speed,
        float arcHeight,
        float splashRadius,
        bool spin)
    {
        _manager = manager;
        _shooterTeam = shooterTeam;
        _target = target;
        _startPos = transform.position;
        _targetPos = target.transform.position + Vector3.up * 0.4f;
        _damage = damage;
        _arcHeight = arcHeight;
        _splashRadius = splashRadius;
        _spin = spin;

        float dist = Vector3.Distance(_startPos, _targetPos);
        _duration = Mathf.Max(0.12f, dist / Mathf.Max(0.5f, speed));
    }

    private void Update()
    {
        if (_arcHeight <= 0.01f && _target != null && _target.IsAlive)
            _targetPos = _target.transform.position + Vector3.up * 0.4f;

        _elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(_elapsed / _duration);

        Vector3 prevPos = transform.position;
        Vector3 linearPos = Vector3.Lerp(_startPos, _targetPos, t);
        float arcOffset = 4f * _arcHeight * t * (1f - t);
        Vector3 nextPos = linearPos + Vector3.up * arcOffset;

        transform.position = nextPos;

        if (_spin)
        {
            transform.Rotate(0f, 0f, -540f * Time.deltaTime);
        }
        else
        {
            Vector3 move = nextPos - prevPos;
            if (move.sqrMagnitude > 0.00001f)
            {
                float angle = Mathf.Atan2(move.y, move.x) * Mathf.Rad2Deg;
                transform.rotation = Quaternion.Euler(0f, 0f, angle);
            }
        }

        if (t >= 1f)
            Impact();
    }

    private void Impact()
    {
        if (_splashRadius > 0f)
        {
            List<Unit> enemies = _manager.GetEnemies(_shooterTeam);
            Vector2 center = transform.position;
            float sqrRadius = _splashRadius * _splashRadius;

            for (int i = enemies.Count - 1; i >= 0; i--)
            {
                Unit enemy = enemies[i];
                if (!enemy.IsAlive) continue;

                if (((Vector2)enemy.transform.position - center).sqrMagnitude <= sqrRadius)
                    enemy.TakeDamage(_damage, true);
            }
        }
        else if (_target != null && _target.IsAlive)
        {
            _target.TakeDamage(_damage, true);
        }

        Destroy(gameObject);
    }
}