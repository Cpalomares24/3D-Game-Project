using UnityEngine;

// Orb fired by the boss's shoot attack. Flies straight and breaks on the first
// thing it hits. Only damages objects with the damage tag (the player).
public class BossProjectile : MonoBehaviour
{
    private const float Radius = 0.35f;
    private const float Lifetime = 5f;

    private Vector3 velocity;
    private float damage;
    private string damageTag;
    private BossController owner;

    // Builds the orb in code so we don't need a prefab for it
    public static BossProjectile Spawn(Vector3 position, Vector3 direction, float speed,
        float damage, string damageTag, Color color, BossController owner)
    {
        GameObject orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        orb.name = "BossProjectile";
        Destroy(orb.GetComponent<Collider>());
        orb.transform.position = position;
        orb.transform.localScale = Vector3.one * Radius * 2f;

        Renderer renderer = orb.GetComponent<Renderer>();
        renderer.material = new Material(Shader.Find("Sprites/Default"))
        {
            color = new Color(color.r, color.g * 2f, color.b, 1f)
        };
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        var glow = new GameObject("Glow").AddComponent<Light>();
        glow.transform.SetParent(orb.transform, false);
        glow.type = LightType.Point;
        glow.color = new Color(1f, 0.4f, 0.1f);
        glow.range = 3f;
        glow.intensity = 2f;

        var projectile = orb.AddComponent<BossProjectile>();
        projectile.velocity = direction.normalized * speed;
        projectile.damage = damage;
        projectile.damageTag = damageTag;
        projectile.owner = owner;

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
            if (owner != null && hit.collider.GetComponentInParent<BossController>() == owner)
                continue;

            Health victim = hit.collider.GetComponentInParent<Health>();
            if (victim != null && !victim.IsDead && victim.CompareTag(damageTag))
                victim.TakeDamage(damage);

            Destroy(gameObject);
            return;
        }

        transform.position += step;
    }
}
