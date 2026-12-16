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
    public bool IsHovered { get; private set; }
    public Vector3 Velocity => velocity;
    public float Age => age;

    Vector3 velocity, startPosition, fullScale, hitStartScale;
    Quaternion baseRotation;
    float age, hitTimer, spinAngle;
    bool checkPastPlayer, startedInFrontOfCamera, cached;
    Collider[] colliders;
    readonly List<Tint> tints = new List<Tint>();
    MaterialPropertyBlock block;

    // Hover glow: a soft sprite behind the note, created once per note object.
    Transform glowTransform;
    SpriteRenderer glowRenderer;
    Vector3 glowLocalCenter;
    float glowLocalRadius = 0.5f;
    bool glowBehindVolume; // 3D models need the glow pushed back behind them
    float hoverAmount;     // 0 = not hovered, 1 = fully hovered (fades between)
    float appliedHover;    // hoverAmount the note's color was last updated for

    // Per-note color from the spawner's Note Colors settings.
    bool hasNoteColor;
    Color noteColor = Color.white;

    // Wrong-click shake: a side-to-side offset added on top of the note's movement.
    Vector3 shakeOffset;
    float shakeTimer, shakeDuration, shakeAmount;

    static Sprite defaultGlowSprite;
    static Material defaultGlowMaterial;
    static bool triedDefaultGlowMaterial;

    internal void Launch(NoteSpawner owner, Vector3 position, Vector3 newVelocity, Vector3 scale, bool tinted, Color tint)
    {
        Owner = owner;
        hasNoteColor = tinted;
        noteColor = tint;
        CacheComponents();
        IsHovered = false;
        hoverAmount = 0f;
        shakeOffset = Vector3.zero;
        shakeTimer = 0f;
        glowRenderer.sprite = owner.glowSprite != null ? owner.glowSprite : DefaultGlowSprite;
        Material glowMat = owner.glowMaterial != null ? owner.glowMaterial : DefaultGlowMaterial;
        if (glowMat != null)
            glowRenderer.sharedMaterial = glowMat;
        glowRenderer.enabled = false;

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
        Transform eye = owner.GetViewer();
        startedInFrontOfCamera = eye != null && Vector3.Dot(position - eye.position, eye.forward) > 0f;

        SetCollidersEnabled(true);
        SetAlpha(1f);
    }

    /// <summary>Turns the hover glow on or off (it fades over the spawner's Hover Fade Time).</summary>
    internal void SetHovered(bool hovered) => IsHovered = hovered;

    /// <summary>Shakes the note side to side (used for an out-of-order click).</summary>
    internal void Shake(float duration, float amount)
    {
        if (duration <= 0f || amount <= 0f || IsHit)
            return;
        shakeDuration = duration;
        shakeAmount = amount;
        shakeTimer = duration;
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

        // Take off last frame's shake so it never adds up.
        transform.position -= shakeOffset;
        shakeOffset = Vector3.zero;

        if (IsHit)
        {
            UpdateHit(dt);
            return;
        }

        age += dt;
        transform.position += velocity * dt;
        spinAngle += Owner.spinSpeed * dt;
        UpdateRotation();

        UpdateHoverAmount(dt);
        float scaleIn = Owner.spawnScaleInDuration;
        float hoverScale = Mathf.Lerp(1f, Owner.hoverScaleMultiplier, hoverAmount);
        transform.localScale = (scaleIn > 0f && age < scaleIn
            ? fullScale * Mathf.SmoothStep(0f, 1f, age / scaleIn)
            : fullScale) * hoverScale;
        UpdateGlow(1f);
        if (!Mathf.Approximately(hoverAmount, appliedHover))
            SetAlpha(1f); // brighten the note itself while hovered
        ApplyShake(dt);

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

        UpdateHoverAmount(dt);
        UpdateGlow(Owner.fadeOut ? 1f - t : 1f);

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

        // A note that started in front of the camera and is now behind it has gone past the singer.
        if (startedInFrontOfCamera && Owner.despawnWhenPastPlayer)
        {
            Transform viewer = Owner.GetViewer();
            if (viewer != null && Vector3.Dot(transform.position - viewer.position, viewer.forward) < -0.2f)
                return true;
        }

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

        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        CreateGlow(renderers); // before the loop below, which must not include the glow

        foreach (Renderer r in renderers)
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

    void CreateGlow(Renderer[] renderers)
    {
        // Measure the note (at the prefab's scale) in its own local space.
        SpriteRenderer firstSprite = null;
        bool hasBounds = false;
        Bounds bounds = default;
        foreach (Renderer r in renderers)
        {
            if (r is SpriteRenderer sprite)
            {
                if (firstSprite == null)
                    firstSprite = sprite;
            }
            else if (r is MeshRenderer || r is SkinnedMeshRenderer)
            {
                glowBehindVolume = true;
            }

            if (!hasBounds) { bounds = r.bounds; hasBounds = true; }
            else bounds.Encapsulate(r.bounds);
        }

        if (hasBounds)
        {
            glowLocalCenter = transform.InverseTransformPoint(bounds.center);
            Vector3 e = bounds.extents;
            glowLocalRadius = Mathf.Max(Mathf.Max(e.x, e.y, e.z) / MaxAbsScale(transform.lossyScale), 0.0001f);
        }

        GameObject go = new GameObject("Hover Glow");
        go.layer = gameObject.layer;
        glowTransform = go.transform;
        glowTransform.SetParent(transform, false);

        glowRenderer = go.AddComponent<SpriteRenderer>();
        glowRenderer.enabled = false;
        if (firstSprite != null)
        {
            // Draw just behind the note's sprite.
            glowRenderer.sortingLayerID = firstSprite.sortingLayerID;
            glowRenderer.sortingOrder = firstSprite.sortingOrder - 1;
        }
    }

    void UpdateHoverAmount(float dt)
    {
        float target = IsHovered && Owner.hoverEnabled ? 1f : 0f;
        float fade = Owner.hoverFadeTime;
        hoverAmount = fade > 0f ? Mathf.MoveTowards(hoverAmount, target, dt / fade) : target;
    }

    void UpdateGlow(float extraAlpha)
    {
        if (glowRenderer == null)
            return;

        float alpha = hoverAmount * extraAlpha;
        if (alpha <= 0.001f)
        {
            glowRenderer.enabled = false;
            return;
        }
        glowRenderer.enabled = true;

        float pulse = 1f - Owner.glowPulseAmount * 0.5f * (1f - Mathf.Cos(Time.time * Owner.glowPulseSpeed * 2f * Mathf.PI));
        Color c = Owner.glowColor;
        if (Owner.glowMatchesNoteColor && hasNoteColor)
        {
            Color bright = Color.Lerp(noteColor, Color.white, 0.45f);
            c = new Color(bright.r, bright.g, bright.b, Owner.glowColor.a);
        }
        c.a *= alpha * pulse;
        glowRenderer.color = c;

        // Size: Glow Size times the note's size, in the note's local units so it follows the note's scale.
        Sprite s = glowRenderer.sprite;
        float spriteSize = s != null ? Mathf.Max(s.bounds.size.x, s.bounds.size.y) : 1f;
        float diameter = 2f * glowLocalRadius * Owner.glowSize;
        glowTransform.localScale = Vector3.one * (diameter / Mathf.Max(spriteSize, 0.0001f));

        // Face the camera and sit just behind the note.
        Vector3 center = transform.TransformPoint(glowLocalCenter);
        Transform viewer = Owner.GetViewer();
        Vector3 away = viewer != null ? center - viewer.position : Vector3.zero;
        if (away.sqrMagnitude > 1e-6f)
        {
            away.Normalize();
            float depth = glowBehindVolume ? glowLocalRadius * MaxAbsScale(transform.lossyScale) : 0.001f;
            glowTransform.SetPositionAndRotation(center + away * depth, Quaternion.LookRotation(away, Vector3.up));
        }
        else
        {
            glowTransform.position = center;
        }
    }

    void ApplyShake(float dt)
    {
        if (shakeTimer <= 0f)
            return;
        shakeTimer -= dt;

        float decay = Mathf.Clamp01(shakeTimer / shakeDuration);
        float noteSize = 2f * glowLocalRadius * MaxAbsScale(transform.lossyScale);
        Transform viewer = Owner.GetViewer();
        Vector3 side = viewer != null ? viewer.right : transform.right;
        shakeOffset = side * (Mathf.Sin(shakeTimer * 60f) * shakeAmount * noteSize * decay);
        transform.position += shakeOffset;
    }

    static float MaxAbsScale(Vector3 s) => Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z), 0.0001f);

    /// <summary>A soft white circle, made once and shared by every note.</summary>
    static Sprite DefaultGlowSprite
    {
        get
        {
            if (defaultGlowSprite != null)
                return defaultGlowSprite;

            const int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Note Hover Glow",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            Color32[] pixels = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float r = new Vector2(x - half, y - half).magnitude / half;  // 0 center, 1 edge
                    float fall = Mathf.InverseLerp(0.58f, 1f, r);      // note edge is at about 0.6
                    float a = (1f - fall) * (1f - fall);               // bright rim, soft outer edge
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            defaultGlowSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            return defaultGlowSprite;
        }
    }

    /// <summary>Unlit sprite material, so the glow isn't darkened by scene lighting.</summary>
    static Material DefaultGlowMaterial
    {
        get
        {
            if (defaultGlowMaterial == null && !triedDefaultGlowMaterial)
            {
                triedDefaultGlowMaterial = true;
                Shader shader = Shader.Find("Sprites/Default");
                if (shader != null)
                    defaultGlowMaterial = new Material(shader) { name = "Note Hover Glow" };
            }
            return defaultGlowMaterial;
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
        appliedHover = hoverAmount;
        for (int i = 0; i < tints.Count; i++)
        {
            Tint tint = tints[i];
            Color c = hasNoteColor
                ? new Color(noteColor.r, noteColor.g, noteColor.b, tint.baseColor.a * noteColor.a)
                : tint.baseColor;
            float lift = hoverAmount * Owner.hoverBrighten;
            c = new Color(Mathf.Lerp(c.r, 1f, lift), Mathf.Lerp(c.g, 1f, lift), Mathf.Lerp(c.b, 1f, lift), c.a * alpha);

            if (tint.sprite != null)
            {
                tint.sprite.color = c;
            }
            else if (tint.renderer != null)
            {
                if (alpha >= 1f && !hasNoteColor && hoverAmount <= 0f)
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
