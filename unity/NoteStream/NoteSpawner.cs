using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Events;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using Random = UnityEngine.Random;

/// <summary>
/// Spawns a continuous stream of clickable notes from an origin point.
/// Clicking a note plays a success sound and animates it out (by default it grows 50% and
/// disappears over 0.3 seconds). Put this on any GameObject in the scene and fill in the
/// three references: Player, Note Prefab and Origin.
/// </summary>
[AddComponentMenu("Notes/Note Spawner")]
public class NoteSpawner : MonoBehaviour
{
    public enum DirectionMode
    {
        [Tooltip("Use the Direction vector below.")]
        CustomDirection,
        [Tooltip("Notes travel along the Origin's blue (forward) axis. Rotate the Origin to aim.")]
        OriginForward,
        [Tooltip("Notes travel from the Origin toward the Player.")]
        TowardPlayer
    }

    public enum Facing
    {
        [Tooltip("Notes keep the rotation of the prefab.")]
        KeepPrefabRotation,
        [Tooltip("Notes point their forward (Z) axis along the direction they travel.")]
        FaceMoveDirection,
        [Tooltip("Notes always face the camera/player (billboard). Best for sprites and quads.")]
        FacePlayer
    }

    public enum NoteOrder
    {
        [Tooltip("The note that was spawned first must be clicked first.")]
        SpawnOrder,
        [Tooltip("The note closest to the player must be clicked first (use if notes overtake each other).")]
        NearestToPlayer
    }

    public enum ColorMode
    {
        PrefabColor,
        CycleThroughPalette,
        RandomFromPalette,
        RandomRainbow
    }

    public enum ClickMode
    {
        [Tooltip("Click where the mouse (or finger) is on screen.")]
        MousePointer,
        [Tooltip("Click straight ahead of the player's camera (crosshair / locked cursor / gaze).")]
        PlayerForward
    }

    // ------------------------------------------------------------------ References
    [Header("Scene References")]
    [Tooltip("The player. Its camera (or a child camera) is used for clicking. Also used by " +
             "'Toward Player' direction, 'Face Player' facing and 'Despawn When Past Player'.")]
    public Transform player;

    [Tooltip("The note to copy. A prefab from the Project window, or an object in the scene " +
             "(a scene object is hidden and used as a template).")]
    public GameObject notePrefab;

    [Tooltip("Where notes are spawned. If empty, this GameObject is used.")]
    public Transform origin;

    [Tooltip("Optional. Camera used for clicking. If empty: the camera on/under the Player, then Camera.main.")]
    public Camera clickCamera;

    [Tooltip("If the scene has a 'Recording Studio' (Tools > Recording Studio), notes always start in its control " +
             "room and fly through the booth window to the camera, whatever Origin and Direction say.")]
    public bool useStudioWindow = true;

    // ------------------------------------------------------------------ Stream
    [Header("Stream: Direction")]
    public DirectionMode directionMode = DirectionMode.CustomDirection;

    [Tooltip("Travel direction when Direction Mode is Custom Direction.")]
    public Vector3 direction = Vector3.forward;

    [Tooltip("If on, Direction is relative to the Origin's rotation. If off, it is in world space.")]
    public bool directionRelativeToOrigin = true;

    [Tooltip("Toward Player only: offset added to the player's position to aim at (e.g. head height).")]
    public Vector3 playerAimOffset = Vector3.zero;

    [Header("Stream: Speed")]
    [Tooltip("Units per second.")]
    [Min(0f)] public float speed = 3f;

    [Tooltip("Each note's speed is randomized by up to +/- this amount.")]
    [Min(0f)] public float speedVariation = 0.5f;

    [Header("Stream: Spread")]
    [Tooltip("Width of the cone of travel directions, in degrees. 0 = every note travels the same way.")]
    [Range(0f, 180f)] public float spreadAngle = 15f;

    [Tooltip("Notes start at a random point in a disc of this radius around the Origin " +
             "(perpendicular to the travel direction). 0 = all from one point.")]
    [Min(0f)] public float spawnRadius = 0.5f;

    [Header("Stream: Frequency")]
    [Tooltip("How many notes are spawned per second.")]
    [Min(0.01f)] public float notesPerSecond = 1.5f;

    [Tooltip("Randomizes the time between notes. 0 = perfectly even, 1 = very irregular.")]
    [Range(0f, 1f)] public float frequencyJitter = 0.2f;

    [Tooltip("Start the stream automatically when the scene starts.")]
    public bool playOnStart = true;

    [Tooltip("Seconds to wait before the first note.")]
    [Min(0f)] public float startDelay = 0f;

    // ------------------------------------------------------------------ Notes
    [Header("Note Colors")]
    [Tooltip("Prefab Color: keep the note's own color. Cycle: each note takes the next palette color. " +
             "Random From Palette: a random palette color (never the same twice in a row). Random Rainbow: any hue.")]
    public ColorMode colorMode = ColorMode.CycleThroughPalette;

    [Tooltip("Colors used by Cycle and Random From Palette. Works best with a white or light grey note, because the color multiplies the note's own color.")]
    public Color[] notePalette =
    {
        new Color(1f, 0.25f, 0.25f),   // red
        new Color(1f, 0.6f, 0.15f),    // orange
        new Color(1f, 0.9f, 0.2f),     // yellow
        new Color(0.3f, 0.95f, 0.35f), // green
        new Color(0.2f, 0.85f, 1f),    // cyan
        new Color(0.3f, 0.45f, 1f),    // blue
        new Color(0.7f, 0.35f, 1f),    // purple
        new Color(1f, 0.4f, 0.8f),     // pink
    };

    [Tooltip("Random Rainbow only.")]
    [Range(0f, 1f)] public float rainbowSaturation = 0.75f;
    [Tooltip("Random Rainbow only.")]
    [Range(0f, 1f)] public float rainbowBrightness = 1f;

    [Tooltip("The hover glow takes each note's color instead of Glow Color (Glow Color's alpha still sets the strength).")]
    public bool glowMatchesNoteColor = true;

    [Header("Notes")]
    public Facing facing = Facing.FacePlayer;

    [Tooltip("Extra rotation (degrees) applied on top of the facing. Use it to fix a model that faces the wrong way.")]
    public Vector3 rotationOffset = Vector3.zero;

    [Tooltip("Spin speed in degrees per second (0 = no spin).")]
    public float spinSpeed = 0f;

    [Tooltip("Local axis the note spins around.")]
    public Vector3 spinAxis = Vector3.forward;

    [Tooltip("Multiplier on the prefab's scale.")]
    [Min(0.01f)] public float noteScale = 1f;

    [Tooltip("Each note's scale is randomized by up to +/- this amount.")]
    [Min(0f)] public float scaleVariation = 0f;

    [Tooltip("Seconds for a new note to grow from 0 to full size (0 = pop in).")]
    [Min(0f)] public float spawnScaleInDuration = 0.15f;

    [Tooltip("A note that isn't clicked within this many seconds counts as missed (0 = never).")]
    [Min(0f)] public float noteLifetime = 12f;

    [Tooltip("A note that travels farther than this from where it spawned counts as missed (0 = no limit).")]
    [Min(0f)] public float maxTravelDistance = 0f;

    [Tooltip("A note heading toward the player counts as missed once it has passed the player.")]
    public bool despawnWhenPastPlayer = true;

    [Tooltip("How far past the player a note may go before it is removed.")]
    [Min(0f)] public float pastPlayerDistance = 1f;

    [Tooltip("Never have more than this many notes at once (0 = no limit).")]
    [Min(0)] public int maxActiveNotes = 50;

    [Tooltip("Reuse note objects instead of creating and destroying them (recommended).")]
    public bool usePooling = true;

    // ------------------------------------------------------------------ Clicking
    [Header("Clicking")]
    public bool clickingEnabled = true;
    public ClickMode clickMode = ClickMode.MousePointer;

    [Tooltip("Makes clicks more forgiving: a click within this many units of a note still hits it.")]
    [Min(0f)] public float clickRadius = 0.15f;

    [Tooltip("Notes farther than this from the camera can't be clicked.")]
    [Min(0.01f)] public float maxClickDistance = 100f;

    [Tooltip("Layers the click ray can hit. Walls on these layers block clicks.")]
    public LayerMask clickLayers = ~0;

    [Tooltip("Add a trigger SphereCollider to notes that have no collider (clicks need a collider).")]
    public bool autoAddCollider = true;

    [Tooltip("Ignore clicks on UI buttons and panels.")]
    public bool ignoreClicksOverUI = true;

    // ------------------------------------------------------------------ Order
    [Header("Click Order")]
    [Tooltip("Notes only count when clicked in the order they come at you. Clicking a later note is a wrong click.")]
    public bool requireOrder = true;

    public NoteOrder noteOrder = NoteOrder.SpawnOrder;

    [Tooltip("Only the note that is next in order glows when hovered.")]
    public bool hoverOnlyNextNote = true;

    [Tooltip("Optional sound for a click on a note that is out of order.")]
    public AudioClip wrongNoteSound;

    [Range(0f, 1f)] public float wrongNoteVolume = 0.6f;

    [Tooltip("Seconds a wrong note shakes (0 = no shake).")]
    [Min(0f)] public float wrongShakeDuration = 0.25f;

    [Tooltip("How far a wrong note shakes, relative to its size.")]
    [Min(0f)] public float wrongShakeAmount = 0.12f;

    // ------------------------------------------------------------------ Hover
    [Header("Hover Glow")]
    [Tooltip("Show a glow behind the note under the mouse (or under the crosshair in Player Forward mode).")]
    public bool hoverEnabled = true;

    [Tooltip("Color and strength (alpha) of the glow.")]
    public Color glowColor = new Color(1f, 0.95f, 0.6f, 0.85f);

    [Tooltip("Size of the glow relative to the note (1.6 = 60% larger than the note).")]
    [Min(0f)] public float glowSize = 1.6f;

    [Tooltip("Seconds for the glow to fade in or out.")]
    [Min(0f)] public float hoverFadeTime = 0.08f;

    [Tooltip("How much the glow pulses while hovered (0 = steady).")]
    [Range(0f, 1f)] public float glowPulseAmount = 0.15f;

    [Tooltip("Pulses per second.")]
    [Min(0f)] public float glowPulseSpeed = 2f;

    [Tooltip("Scale of a hovered note (1 = no change, 1.1 = 10% bigger).")]
    [Min(0.01f)] public float hoverScaleMultiplier = 1f;

    [Tooltip("How much a hovered note lights up toward white (0 = not at all, 1 = fully white).")]
    [Range(0f, 1f)] public float hoverBrighten = 0.3f;

    [Tooltip("Optional. Your own glow image (e.g. a blurred arrow). Empty = a soft round glow.")]
    public Sprite glowSprite;

    [Tooltip("Optional. Material for the glow, e.g. an additive one. Empty = Sprites/Default.")]
    public Material glowMaterial;

    // ------------------------------------------------------------------ Feedback
    [Header("Click Feedback: Sound")]
    [Tooltip("Sound played when a note is clicked.")]
    public AudioClip successSound;

    [Range(0f, 1f)] public float soundVolume = 1f;

    [Tooltip("Randomizes pitch by up to +/- this amount, so repeated hits don't sound identical.")]
    [Range(0f, 0.5f)] public float pitchVariation = 0.05f;

    [Tooltip("0 = plain 2D sound, 1 = 3D sound coming from the note's position.")]
    [Range(0f, 1f)] public float spatialBlend = 0f;

    [Tooltip("Optional Audio Mixer group for the sound.")]
    public AudioMixerGroup outputMixerGroup;

    [Header("Click Feedback: Animation")]
    [Tooltip("Seconds the note takes to animate out after it is clicked.")]
    [Min(0f)] public float effectDuration = 0.3f;

    [Tooltip("Scale at the end of the animation, relative to the note's size when clicked (1.5 = 50% bigger).")]
    [Min(0f)] public float hitScaleMultiplier = 1.5f;

    [Tooltip("Shape of the growth over the effect (X: time 0-1, Y: amount 0-1).")]
    public AnimationCurve hitScaleCurve = new AnimationCurve(new Keyframe(0f, 0f, 0f, 2f), new Keyframe(1f, 1f, 0f, 0f));

    [Tooltip("Fade the note out during the effect. Sprites fade as-is; 3D materials must use a Transparent surface type.")]
    public bool fadeOut = true;

    [Tooltip("Stop the note where it was clicked. If off, it keeps drifting while it animates out.")]
    public bool stopMovingOnHit = true;

    [Tooltip("Optional prefab (e.g. a particle burst) spawned where the note is clicked.")]
    public GameObject hitEffectPrefab;

    [Tooltip("Seconds before the hit effect prefab is destroyed.")]
    [Min(0f)] public float hitEffectLifetime = 2f;

    // ------------------------------------------------------------------ Events
    [Header("Events")]
    public UnityEvent onNoteSpawned = new UnityEvent();
    public UnityEvent onNoteHit = new UnityEvent();
    public UnityEvent onNoteMissed = new UnityEvent();
    [Tooltip("A click that didn't hit any note.")]
    public UnityEvent onEmptyClick = new UnityEvent();
    public UnityEvent onNoteHoverEnter = new UnityEvent();
    public UnityEvent onNoteHoverExit = new UnityEvent();
    [Tooltip("A click on a note that wasn't next in order.")]
    public UnityEvent onWrongNote = new UnityEvent();
    public event Action<NoteMover> WrongNote;

    /// <summary>Script-side events that pass the note involved.</summary>
    public event Action<NoteMover> NoteSpawned, NoteHit, NoteMissed, NoteHoverEnter, NoteHoverExit;

    // ------------------------------------------------------------------ State
    public bool IsStreaming { get; private set; }
    public int HitCount { get; private set; }
    public int MissCount { get; private set; }
    public int ActiveNoteCount => active.Count;
    /// <summary>The note under the pointer right now, or null.</summary>
    public NoteMover HoveredNote => hoveredNote;
    public int WrongClickCount { get; private set; }

    /// <summary>
    /// The note that must be clicked next (oldest, or nearest to the camera), or null.
    /// Only notes you can see on screen count, so a note that slipped past or off-screen never blocks the rest.
    /// </summary>
    public NoteMover NextNote
    {
        get
        {
            Camera cam = GetClickCamera();
            Transform eye = cam != null ? cam.transform : player;
            NoteMover best = null;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < active.Count; i++)
            {
                NoteMover n = active[i];
                if (n == null || n.IsHit)
                    continue;
                Vector3 p = n.transform.position;
                if (cam != null && !IsOnScreen(cam, p))
                    continue;
                if (noteOrder == NoteOrder.SpawnOrder || eye == null)
                    return n; // active is kept in spawn order
                float d = (p - eye.position).sqrMagnitude;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = n;
                }
            }
            return best;
        }
    }

    static bool IsOnScreen(Camera cam, Vector3 worldPoint)
    {
        Vector3 v = cam.WorldToViewportPoint(worldPoint);
        return v.z > cam.nearClipPlane && v.x > -0.05f && v.x < 1.05f && v.y > -0.05f && v.y < 1.05f;
    }

    readonly List<NoteMover> active = new List<NoteMover>();
    readonly Stack<NoteMover> pool = new Stack<NoteMover>();
    Transform container;
    Camera cachedCamera;
    NoteMover hoveredNote;
    Quaternion prefabRotation = Quaternion.identity;
    Vector3 prefabScale = Vector3.one;
    float spawnTimer;
    bool warnedMissingPrefab, loggedFirstSpawn;
    int paletteIndex, lastPaletteIndex = -1;

    Transform Origin => origin != null ? origin : transform;

    // ================================================================== Unity
    void Awake()
    {
        container = new GameObject($"{name} (Notes)").transform;

        if (notePrefab != null)
        {
            prefabRotation = notePrefab.transform.rotation;
            prefabScale = notePrefab.transform.localScale;

            // A note placed in the scene is used as a hidden template.
            if (notePrefab.scene.IsValid() && notePrefab != gameObject)
                notePrefab.SetActive(false);
        }
    }

    void Start()
    {
        Debug.Log("NoteSpawner (Dec 16 update) is running.", this);
        UseStudioWindow();

        if (playOnStart)
            StartStream(startDelay);
        else
            Debug.Log($"{name}: Play On Start is off, so no notes will appear until StartStream() is called.", this);

        if (directionMode == DirectionMode.TowardPlayer)
            WarnIfPathBlocked();
    }

    /// <summary>
    /// If the scene has a "Recording Studio" (Tools > Recording Studio), start the notes in its control room
    /// and fly them through the booth window to the camera, and take down the old text signs.
    /// Runs every time you press Play, so it doesn't depend on how the spawner was set up.
    /// </summary>
    void UseStudioWindow()
    {
        if (!useStudioWindow)
            return;
        GameObject studio = GameObject.Find("Recording Studio");
        if (studio == null)
            return;

        foreach (string sign in new[] { "Recording Sign", "Recording Sign Letters", "Recording Sign Glow", "Neon Sign" })
        {
            Transform t = FindChildNamed(studio.transform, sign);
            if (t != null)
                Destroy(t.gameObject);
        }

        Transform viewer = GetViewer();
        if (viewer == null)
        {
            Debug.LogWarning($"{name}: no camera found. Tag your player's camera as MainCamera.", this);
            return;
        }
        if (player == null)
            player = viewer;

        // The origin must be a free-standing point, never the camera, the player or something they carry.
        bool originIsSafe = origin != null && origin != transform &&
                            !viewer.IsChildOf(origin) && !player.IsChildOf(origin) &&
                            !origin.IsChildOf(viewer) && !origin.IsChildOf(player);
        if (!originIsSafe)
            origin = new GameObject("Note Origin (Studio)").transform;

        Transform s = studio.transform;
        origin.SetPositionAndRotation(s.TransformPoint(new Vector3(0f, 1.8f, 4.3f)), s.rotation * Quaternion.Euler(0f, 180f, 0f));
        directionMode = DirectionMode.TowardPlayer;
        playerAimOffset = viewer.position - player.position; // aim at the camera (the singer's eyes)
        spreadAngle = Mathf.Min(spreadAngle, 10f);           // stay inside the window
        spawnRadius = Mathf.Min(spawnRadius, 0.35f);
        noteOrder = NoteOrder.NearestToPlayer; // "the order they come at you": the closest note is next, even if it overtook another
        maxTravelDistance = 0f;
        if (noteLifetime > 0f && noteLifetime < 8f)
            noteLifetime = 8f;
        Debug.Log($"{name}: notes start in the studio control room and fly through the window to '{viewer.name}'.", this);
    }

    static Transform FindChildNamed(Transform root, string childName)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == childName)
                return t;
        return null;
    }

    /// <summary>Tells you in the Console if a wall or object sits between the origin and the player.</summary>
    void WarnIfPathBlocked()
    {
        Transform target = player != null ? player : GetViewer();
        if (target == null)
            return;

        Vector3 from = Origin.position;
        Vector3 to = target.position + playerAimOffset;
        foreach (RaycastHit hit in Physics.RaycastAll(from, to - from, Vector3.Distance(from, to), ~0, QueryTriggerInteraction.Ignore))
        {
            Transform t = hit.transform;
            bool partOfPlayer = (player != null && t.IsChildOf(player)) || hit.distance > Vector3.Distance(from, to) - 0.5f;
            if (!partOfPlayer && t.GetComponentInParent<NoteMover>() == null)
            {
                Debug.LogWarning($"{name}: '{t.name}' is between the note origin and the player, so the notes will be hidden behind it. " +
                                 "Move the Note Origin (or that object) so the notes have a clear path.", t);
                return;
            }
        }
    }

    void OnDestroy()
    {
        if (container != null)
            Destroy(container.gameObject);
    }

    void Update()
    {
        UpdateHover();
        HandleInput();

        if (!IsStreaming)
            return;

        spawnTimer -= Time.deltaTime;
        int safety = 10; // don't spawn a flood after a frame hitch
        while (spawnTimer <= 0f && safety-- > 0)
        {
            SpawnNote();
            spawnTimer += NextInterval();
        }
        if (spawnTimer <= 0f)
            spawnTimer = NextInterval();
    }

    // ================================================================== Public API
    /// <summary>Start (or restart) the stream. The first note appears after <paramref name="delay"/> seconds.</summary>
    public void StartStream(float delay = 0f)
    {
        IsStreaming = true;
        spawnTimer = delay;
    }

    /// <summary>Stop spawning. Notes already flying keep going.</summary>
    public void StopStream() => IsStreaming = false;

    public void ToggleStream()
    {
        if (IsStreaming) StopStream();
        else StartStream();
    }

    /// <summary>Remove every note that is currently on screen.</summary>
    public void ClearAllNotes()
    {
        for (int i = active.Count - 1; i >= 0; i--)
            Release(active[i]);
    }

    public void ResetScore()
    {
        HitCount = 0;
        MissCount = 0;
    }

    /// <summary>Spawn one note right now. Returns null if no prefab is set or the note limit is reached.</summary>
    public NoteMover SpawnNote()
    {
        if (notePrefab == null)
        {
            if (!warnedMissingPrefab)
                Debug.LogWarning($"{name}: NoteSpawner has no Note Prefab assigned.", this);
            warnedMissingPrefab = true;
            return null;
        }
        if (maxActiveNotes > 0 && active.Count >= maxActiveNotes)
            return null;

        Vector3 originPos = Origin.position;
        Vector3 axis = GetBaseDirection(originPos);

        Vector2 disc = Random.insideUnitCircle * spawnRadius;
        Vector3 position = originPos + Quaternion.LookRotation(axis) * new Vector3(disc.x, disc.y, 0f);

        Vector3 dir = RandomDirectionInCone(axis, spreadAngle * 0.5f);
        float noteSpeed = Mathf.Max(0f, speed + Random.Range(-speedVariation, speedVariation));
        float scale = Mathf.Max(0.01f, noteScale + Random.Range(-scaleVariation, scaleVariation));

        NoteMover note = GetNoteInstance();
        bool tinted = TryGetNextNoteColor(out Color color);
        note.Launch(this, position, dir * noteSpeed, prefabScale * scale, tinted, color);
        active.Add(note);

        if (!loggedFirstSpawn)
        {
            loggedFirstSpawn = true;
            Debug.Log($"{name}: first note spawned at {position}, flying at {noteSpeed:0.#} units/s toward {(position + dir).ToString()}.", note);
        }

        onNoteSpawned.Invoke();
        NoteSpawned?.Invoke(note);
        return note;
    }

    /// <summary>Hit whatever note is under a screen position (pixels).</summary>
    public bool TryHitAtScreenPoint(Vector2 screenPosition)
    {
        Camera cam = GetClickCamera();
        return cam != null && TryHitWithRay(cam.ScreenPointToRay(screenPosition));
    }

    /// <summary>Hit the first note along a ray. Use this for VR controllers or custom input.</summary>
    public bool TryHitWithRay(Ray ray) => HitNote(FindNoteAlongRay(ray));

    /// <summary>The first clickable note of this spawner along a ray, or null.</summary>
    public NoteMover FindNoteAlongRay(Ray ray)
    {
        const QueryTriggerInteraction triggers = QueryTriggerInteraction.Collide;

        if (Physics.Raycast(ray, out RaycastHit hit, maxClickDistance, clickLayers, triggers))
        {
            NoteMover note = AsClickableNote(hit.collider);
            if (note != null)
                return note;
        }

        if (clickRadius > 0f && Physics.SphereCast(ray, clickRadius, out hit, maxClickDistance, clickLayers, triggers))
            return AsClickableNote(hit.collider);

        return null;
    }

    /// <summary>Show the hover glow on a note (null clears it). Use this for VR controllers or custom input.</summary>
    public void SetHoveredNote(NoteMover note)
    {
        if (note == hoveredNote)
            return;

        NoteMover previous = hoveredNote;
        hoveredNote = note;

        if (previous != null)
        {
            previous.SetHovered(false);
            onNoteHoverExit.Invoke();
            NoteHoverExit?.Invoke(previous);
        }
        if (note != null)
        {
            note.SetHovered(true);
            onNoteHoverEnter.Invoke();
            NoteHoverEnter?.Invoke(note);
        }
    }

    /// <summary>Click a specific note. Returns false if it isn't clickable or (with Require Order) isn't next.</summary>
    public bool HitNote(NoteMover note)
    {
        if (note == null || note.Owner != this || note.IsHit)
            return false;

        if (requireOrder && note != NextNote)
        {
            WrongClickCount++;
            PlayClip(wrongNoteSound, note.transform.position, wrongNoteVolume, 0f);
            note.Shake(wrongShakeDuration, wrongShakeAmount);
            onWrongNote.Invoke();
            WrongNote?.Invoke(note);
            return false;
        }

        if (!note.BeginHit())
            return false;

        HitCount++;
        Vector3 at = note.transform.position;
        PlayClip(successSound, at, soundVolume, pitchVariation);

        if (hitEffectPrefab != null)
        {
            GameObject fx = Instantiate(hitEffectPrefab, at, note.transform.rotation);
            if (hitEffectLifetime > 0f)
                Destroy(fx, hitEffectLifetime);
        }

        onNoteHit.Invoke();
        NoteHit?.Invoke(note);
        return true;
    }

    // ================================================================== Used by NoteMover
    internal void NotifyMissed(NoteMover note)
    {
        MissCount++;
        onNoteMissed.Invoke();
        NoteMissed?.Invoke(note);
        Release(note);
    }

    internal void Release(NoteMover note)
    {
        if (note == hoveredNote)
            SetHoveredNote(null);
        active.Remove(note);
        if (note == null)
            return;

        if (usePooling)
        {
            note.gameObject.SetActive(false);
            pool.Push(note);
        }
        else
        {
            Destroy(note.gameObject);
        }
    }

    internal Quaternion GetLaunchRotation(Vector3 position, Vector3 velocity)
    {
        switch (facing)
        {
            case Facing.FaceMoveDirection:
                return velocity.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(velocity) : prefabRotation;
            case Facing.FacePlayer:
                return GetFacePlayerRotation(position, prefabRotation);
            default:
                return prefabRotation;
        }
    }

    /// <summary>The camera if there is one, otherwise the player.</summary>
    internal Transform GetViewer()
    {
        Camera cam = GetClickCamera();
        return cam != null ? cam.transform : player;
    }

    internal Quaternion GetFacePlayerRotation(Vector3 position, Quaternion fallback)
    {
        Transform viewer = GetViewer();
        if (viewer == null)
            return fallback;

        // Same orientation as the camera, so sprites and quads face it head-on.
        Vector3 away = position - viewer.position;
        return away.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(away, Vector3.up) : fallback;
    }

    // ================================================================== Internals
    Vector3 GetBaseDirection(Vector3 from)
    {
        Vector3 d;
        switch (directionMode)
        {
            case DirectionMode.OriginForward:
                d = Origin.forward;
                break;
            case DirectionMode.TowardPlayer:
                Transform target = player != null ? player : GetViewer(); // no Player set: aim at the camera
                d = target != null ? (target.position + playerAimOffset) - from : Origin.forward;
                break;
            default:
                d = directionRelativeToOrigin ? Origin.TransformDirection(direction) : direction;
                break;
        }
        return d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.forward;
    }

    static Vector3 RandomDirectionInCone(Vector3 axis, float halfAngleDegrees)
    {
        if (halfAngleDegrees <= 0f)
            return axis;

        // Uniformly distributed over the cone's cap.
        float cosMax = Mathf.Cos(halfAngleDegrees * Mathf.Deg2Rad);
        float z = Random.Range(cosMax, 1f);
        float phi = Random.Range(0f, 2f * Mathf.PI);
        float r = Mathf.Sqrt(1f - z * z);
        Vector3 local = new Vector3(r * Mathf.Cos(phi), r * Mathf.Sin(phi), z);
        return Quaternion.LookRotation(axis) * local;
    }

    bool TryGetNextNoteColor(out Color color)
    {
        color = Color.white;
        int count = notePalette != null ? notePalette.Length : 0;
        switch (colorMode)
        {
            case ColorMode.CycleThroughPalette:
                if (count == 0)
                    return false;
                paletteIndex %= count;
                color = notePalette[paletteIndex++];
                return true;

            case ColorMode.RandomFromPalette:
                if (count == 0)
                    return false;
                int i = Random.Range(0, count);
                if (count > 1 && i == lastPaletteIndex)
                    i = (i + Random.Range(1, count)) % count; // never the same color twice in a row
                lastPaletteIndex = i;
                color = notePalette[i];
                return true;

            case ColorMode.RandomRainbow:
                color = Color.HSVToRGB(Random.value, rainbowSaturation, rainbowBrightness);
                return true;

            default:
                return false;
        }
    }

    float NextInterval()
    {
        float interval = 1f / Mathf.Max(0.01f, notesPerSecond);
        return Mathf.Max(0.01f, interval * (1f + Random.Range(-frequencyJitter, frequencyJitter)));
    }

    NoteMover GetNoteInstance()
    {
        while (pool.Count > 0)
        {
            NoteMover pooled = pool.Pop();
            if (pooled != null)
            {
                pooled.gameObject.SetActive(true);
                return pooled;
            }
        }

        GameObject go = Instantiate(notePrefab, container);
        go.name = notePrefab.name;
        go.SetActive(true);

        if (!go.TryGetComponent(out NoteMover note))
            note = go.AddComponent<NoteMover>();

        if (autoAddCollider && go.GetComponentInChildren<Collider>(true) == null)
            AddClickCollider(go);

        return note;
    }

    static void AddClickCollider(GameObject go)
    {
        SphereCollider col = go.AddComponent<SphereCollider>();
        col.isTrigger = true;

        Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
            return;

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);

        Vector3 s = go.transform.lossyScale;
        float maxScale = Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z), 0.0001f);
        col.center = go.transform.InverseTransformPoint(bounds.center);
        col.radius = Mathf.Max(bounds.extents.x, bounds.extents.y, bounds.extents.z) / maxScale;
    }

    Camera GetClickCamera()
    {
        if (clickCamera != null)
            return clickCamera;
        if (cachedCamera == null || !cachedCamera.isActiveAndEnabled)
        {
            cachedCamera = player != null ? player.GetComponentInChildren<Camera>() : null;
            if (cachedCamera == null)
                cachedCamera = Camera.main;
        }
        return cachedCamera;
    }

    NoteMover AsClickableNote(Collider col)
    {
        NoteMover note = col.GetComponentInParent<NoteMover>();
        return note != null && note.Owner == this && !note.IsHit ? note : null;
    }

    static bool IsPointerOverUI() => EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

    /// <summary>The click/hover ray: through the screen point, or straight ahead in Player Forward mode.</summary>
    bool TryBuildRay(Vector2 screenPos, out Ray ray)
    {
        Camera cam = GetClickCamera();
        if (clickMode == ClickMode.PlayerForward)
        {
            Transform source = cam != null ? cam.transform : player;
            ray = source != null ? new Ray(source.position, source.forward) : default;
            return source != null;
        }
        ray = cam != null ? cam.ScreenPointToRay(screenPos) : default;
        return cam != null;
    }

    void UpdateHover()
    {
        NoteMover found = null;
        if (hoverEnabled && clickingEnabled)
        {
            // In Player Forward mode the ray ignores the pointer, so no mouse is needed.
            bool hasPointer = TryGetPointerPosition(out Vector2 screenPos) || clickMode == ClickMode.PlayerForward;
            if (hasPointer && !(ignoreClicksOverUI && IsPointerOverUI()) && TryBuildRay(screenPos, out Ray ray))
                found = FindNoteAlongRay(ray);
            if (found != null && requireOrder && hoverOnlyNextNote && found != NextNote)
                found = null;
        }
        SetHoveredNote(found);
    }

    void HandleInput()
    {
        if (!clickingEnabled || !PointerPressedThisFrame(out Vector2 screenPos))
            return;
        if (ignoreClicksOverUI && IsPointerOverUI())
            return;
        if (!TryBuildRay(screenPos, out Ray ray))
            return;

        NoteMover note = FindNoteAlongRay(ray);
        if (note == null)
            onEmptyClick.Invoke();
        else
            HitNote(note); // plays the success or the wrong-note feedback
    }

    /// <summary>Where the mouse is now. Touch screens have no hover, so this is mouse only.</summary>
    static bool TryGetPointerPosition(out Vector2 position)
    {
#if ENABLE_INPUT_SYSTEM
        Mouse mouse = Mouse.current;
        if (mouse != null)
        {
            position = mouse.position.ReadValue();
            return true;
        }
#else
        if (Input.mousePresent)
        {
            position = Input.mousePosition;
            return true;
        }
#endif
        position = default;
        return false;
    }

    static bool PointerPressedThisFrame(out Vector2 position)
    {
#if ENABLE_INPUT_SYSTEM
        Touchscreen touch = Touchscreen.current;
        if (touch != null && touch.primaryTouch.press.wasPressedThisFrame)
        {
            position = touch.primaryTouch.position.ReadValue();
            return true;
        }
        Mouse mouse = Mouse.current;
        if (mouse != null && mouse.leftButton.wasPressedThisFrame)
        {
            position = mouse.position.ReadValue();
            return true;
        }
#else
        // Touches are reported as mouse clicks by default in the old Input Manager.
        if (Input.GetMouseButtonDown(0))
        {
            position = Input.mousePosition;
            return true;
        }
#endif
        position = default;
        return false;
    }

    void PlayClip(AudioClip clip, Vector3 at, float volume, float randomPitch)
    {
        if (clip == null)
            return;

        GameObject go = new GameObject("Note Sound");
        go.transform.position = at;
        AudioSource source = go.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.clip = clip;
        source.volume = volume;
        source.pitch = 1f + Random.Range(-randomPitch, randomPitch);
        source.spatialBlend = spatialBlend;
        source.outputAudioMixerGroup = outputMixerGroup;
        source.Play();
        Destroy(go, clip.length / Mathf.Max(0.01f, source.pitch) + 0.1f);
    }

    void OnDrawGizmosSelected()
    {
        Vector3 o = Origin.position;
        Vector3 axis = GetBaseDirection(o);
        float length = Mathf.Max(1f, speed * 2f);
        Quaternion basis = Quaternion.LookRotation(axis);

        Gizmos.color = new Color(0.2f, 0.9f, 1f);
        Gizmos.DrawWireSphere(o, Mathf.Max(spawnRadius, 0.05f));
        Gizmos.DrawLine(o, o + axis * length);

        Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.8f);
        float half = spreadAngle * 0.5f;
        for (int i = 0; i < 8; i++)
        {
            Quaternion edge = basis * Quaternion.AngleAxis(i * 45f, Vector3.forward) * Quaternion.AngleAxis(half, Vector3.right);
            Gizmos.DrawLine(o, o + edge * Vector3.forward * length);
        }
    }
}
