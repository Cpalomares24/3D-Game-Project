using UnityEngine;

// Glowing puddle left behind by a boss projectile (burning ground, acid). Hurts the player a little
// every tick while they stand in it, then shrinks away.
public class AcidPool : MonoBehaviour
{
    private float radius;
    private float damagePerTick;
    private float tickRate;
    private float lifetime;
    private string damageTag;

    private float age;
    private float nextTick;
    private Transform disc;

    public static AcidPool Spawn(Vector3 position, float radius, float damagePerTick, float tickRate,
        float lifetime, string damageTag, Color color)
    {
        var root = new GameObject("AcidPool");
        root.transform.position = position + Vector3.up * 0.03f;

        GameObject shape = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(shape.GetComponent<Collider>());
        shape.transform.SetParent(root.transform, false);
        shape.transform.localScale = new Vector3(radius * 2f, 0.01f, radius * 2f);
        Renderer renderer = shape.GetComponent<Renderer>();
        renderer.material = new Material(Shader.Find("Sprites/Default")) { color = color };
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        var pool = root.AddComponent<AcidPool>();
        pool.radius = radius;
        pool.damagePerTick = damagePerTick;
        pool.tickRate = tickRate;
        pool.lifetime = lifetime;
        pool.damageTag = damageTag;
        pool.disc = shape.transform;
        return pool;
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (age >= lifetime)
        {
            Destroy(gameObject);
            return;
        }

        // shrink during the last second so it doesn't just pop out
        float fade = Mathf.Clamp01(lifetime - age);
        disc.localScale = new Vector3(radius * 2f * fade, 0.01f, radius * 2f * fade);

        if (Time.time < nextTick)
            return;
        nextTick = Time.time + tickRate;

        foreach (Collider hit in Physics.OverlapSphere(transform.position, radius * fade))
        {
            Health victim = hit.GetComponentInParent<Health>();
            if (victim != null && !victim.IsDead && victim.CompareTag(damageTag))
            {
                victim.TakeDamage(damagePerTick);
                return;
            }
        }
    }
}
