using System;
using UnityEngine;

// Orb fired by a boss. Flies straight and breaks on the first thing it hits.
// Only damages objects with the damage tag (the player).
public class BossProjectile : MonoBehaviour
{
    private const float Radius = 0.35f;
    private const float Lifetime = 5f;

    private Vector3 velocity;
    private float damage;
    private string damageTag;
    private Transform owner;
    private Action<RaycastHit> onImpact;

    // Builds the orb in code so we don't need a prefab for it.
    // onImpact is optional, it gets called when the orb hits something (used for acid pools).
    public static BossProjectile Spawn(Vector3 position, Vector3 direction, float speed,
        float damage, string damageTag, Color color, Component owner, Action<RaycastHit> onImpact = null)
    {
        GameObject orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        orb.name = "BossProjectile";
        Destroy(orb.GetComponent<Collider>());
        orb.transform.position = position;
        orb.transform.localScale = Vector3.one * Radius * 2f;

        Renderer renderer = orb.GetComponent<Renderer>();
        renderer.material = new Material(Shader.Find("Sprites/Default"))
        {
            color = new Color(color.r, color.g, color.b, 1f)
        };
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        var glow = new GameObject("Glow").AddComponent<Light>();
        glow.transform.SetParent(orb.transform, false);
        glow.type = LightType.Point;
        glow.color = color;
        glow.range = 3f;
        glow.intensity = 2f;

        var projectile = orb.AddComponent<BossProjectile>();
        projectile.velocity = direction.normalized * speed;
        projectile.damage = damage;
        projectile.damageTag = damageTag;
        projectile.owner = owner != null ? owner.transform : null;
        projectile.onImpact = onImpact;

        Destroy(orb, Lifetime);
        return projectile;
    }

    private void Update()
    {
        Vector3 step = velocity * Time.deltaTime;

        // Cast along this frame's movement so it can't skip through thin walls
        RaycastHit[] hits = Physics.SphereCastAll(transform.position, Radius, step.normalized,
            step.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        foreach (RaycastHit hit in hits)
        {
            // don't hit the boss that fired it
            if (owner != null && hit.collider.transform.IsChildOf(owner))
                continue;

            Health victim = hit.collider.GetComponentInParent<Health>();
            if (victim != null && !victim.IsDead && victim.CompareTag(damageTag))
                victim.TakeDamage(damage);

            onImpact?.Invoke(hit);
            Destroy(gameObject);
            return;
        }

        transform.position += step;
    }
}
