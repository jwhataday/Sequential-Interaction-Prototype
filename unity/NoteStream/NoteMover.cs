using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Added automatically by <see cref="NoteSpawner"/> to every note it creates (you don't need to
/// add it yourself). Moves the note, reports it as missed when it expires, and plays the
/// click animation: scale up and fade out over the spawner's Effect Duration.
/// </summary>
[DisallowMultipleComponent]
public class NoteMover : MonoBehaviour
{
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"); // URP / HDRP
    static readonly int ColorId = Shader.PropertyToID("_Color");         // Built-in

    struct Tint
    {
        public Renderer renderer;
        public SpriteRenderer sprite;
        public int propertyId;
        public Color baseColor;
    }

    public NoteSpawner Owner { get; private set; }
    public bool IsHit { get; private set; }
    public Vector3 Velocity => velocity;
    public float Age => age;

    Vector3 velocity, startPosition, fullScale, hitStartScale;
    Quaternion baseRotation;
    float age, hitTimer, spinAngle;
    bool checkPastPlayer, cached;
    Collider[] colliders;
    readonly List<Tint> tints = new List<Tint>();
    MaterialPropertyBlock block;

    internal void Launch(NoteSpawner owner, Vector3 position, Vector3 newVelocity, Vector3 scale)
    {
        CacheComponents();
        Owner = owner;
        velocity = newVelocity;
        fullScale = scale;
        startPosition = position;
        age = 0f;
        hitTimer = 0f;
        spinAngle = 0f;
        IsHit = false;

        transform.position = position;
        baseRotation = owner.GetLaunchRotation(position, velocity);
        UpdateRotation();
        transform.localScale = owner.spawnScaleInDuration > 0f ? Vector3.zero : scale;

        Transform target = owner.player;
        checkPastPlayer = target != null && Vector3.Dot(target.position - position, velocity) > 0f;

        SetCollidersEnabled(true);
        SetAlpha(1f);
    }

    /// <summary>Starts the click animation. Returns false if the note was already hit.</summary>
    internal bool BeginHit()
    {
        if (IsHit || Owner == null)
            return false;

        IsHit = true;
        hitTimer = 0f;
        hitStartScale = transform.localScale;
        SetCollidersEnabled(false); // can't be clicked twice, doesn't block other clicks
        return true;
    }

    void Update()
    {
        if (Owner == null) // spawner was destroyed
        {
            Destroy(gameObject);
            return;
        }

        float dt = Time.deltaTime;
        if (IsHit)
        {
            UpdateHit(dt);
            return;
        }

        age += dt;
        transform.position += velocity * dt;
        spinAngle += Owner.spinSpeed * dt;
        UpdateRotation();

        float scaleIn = Owner.spawnScaleInDuration;
        transform.localScale = scaleIn > 0f && age < scaleIn
            ? fullScale * Mathf.SmoothStep(0f, 1f, age / scaleIn)
            : fullScale;

        if (IsMissed())
            Owner.NotifyMissed(this);
    }

    void UpdateHit(float dt)
    {
        hitTimer += dt;
        float duration = Owner.effectDuration;
        float t = duration > 0f ? Mathf.Clamp01(hitTimer / duration) : 1f;
        float amount = Owner.hitScaleCurve != null && Owner.hitScaleCurve.length > 0 ? Owner.hitScaleCurve.Evaluate(t) : t;

        transform.localScale = Vector3.LerpUnclamped(hitStartScale, hitStartScale * Owner.hitScaleMultiplier, amount);
        if (Owner.fadeOut)
            SetAlpha(1f - t);
        if (!Owner.stopMovingOnHit)
            transform.position += velocity * dt;
        UpdateRotation();

        if (t >= 1f)
            Owner.Release(this);
    }

    bool IsMissed()
    {
        if (Owner.noteLifetime > 0f && age >= Owner.noteLifetime)
            return true;

        float maxDist = Owner.maxTravelDistance;
        if (maxDist > 0f && (transform.position - startPosition).sqrMagnitude >= maxDist * maxDist)
            return true;

        if (checkPastPlayer && Owner.despawnWhenPastPlayer && Owner.player != null &&
            Vector3.Dot(Owner.player.position - transform.position, velocity.normalized) < -Owner.pastPlayerDistance)
            return true;

        return false;
    }

    void UpdateRotation()
    {
        Quaternion facing = Owner.facing == NoteSpawner.Facing.FacePlayer
            ? Owner.GetFacePlayerRotation(transform.position, baseRotation)
            : baseRotation;
        Quaternion spin = Owner.spinSpeed != 0f && Owner.spinAxis.sqrMagnitude > 0f
            ? Quaternion.AngleAxis(spinAngle, Owner.spinAxis)
            : Quaternion.identity;
        transform.rotation = facing * Quaternion.Euler(Owner.rotationOffset) * spin;
    }

    void CacheComponents()
    {
        if (cached)
            return;
        cached = true;

        colliders = GetComponentsInChildren<Collider>(true);
        block = new MaterialPropertyBlock();

        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            if (r is SpriteRenderer sprite)
            {
                tints.Add(new Tint { sprite = sprite, baseColor = sprite.color });
                continue;
            }

            Material m = r.sharedMaterial;
            if (m == null)
                continue;

            if (m.HasProperty(BaseColorId))
                tints.Add(new Tint { renderer = r, propertyId = BaseColorId, baseColor = m.GetColor(BaseColorId) });
            else if (m.HasProperty(ColorId))
                tints.Add(new Tint { renderer = r, propertyId = ColorId, baseColor = m.GetColor(ColorId) });
        }
    }

    void SetCollidersEnabled(bool on)
    {
        for (int i = 0; i < colliders.Length; i++)
            if (colliders[i] != null)
                colliders[i].enabled = on;
    }

    void SetAlpha(float alpha)
    {
        for (int i = 0; i < tints.Count; i++)
        {
            Tint tint = tints[i];
            Color c = tint.baseColor;
            c.a *= alpha;

            if (tint.sprite != null)
            {
                tint.sprite.color = c;
            }
            else if (tint.renderer != null)
            {
                if (alpha >= 1f)
                {
                    tint.renderer.SetPropertyBlock(null); // back to the plain material
                }
                else
                {
                    tint.renderer.GetPropertyBlock(block);
                    block.SetColor(tint.propertyId, c);
                    tint.renderer.SetPropertyBlock(block);
                }
            }
        }
    }
}
