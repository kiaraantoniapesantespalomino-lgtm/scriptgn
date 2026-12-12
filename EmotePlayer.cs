// EmotePlayer.cs -> Assets/Scripts/EmotePlayer.cs
// Reproduce emotes en la capa "Emote" del Animator y actualiza las expresiones configuradas en EmoteData.

using System.Collections.Generic;
using UnityEngine;

public class EmotePlayer : MonoBehaviour
{
    public EmoteLibrary library;
    public Animator animator;

    [Header("Sonido")]
    [Tooltip("Si está vacío, se busca o crea automáticamente")]
    public AudioSource audioSource;
    [Range(0f, 1f)]
    public float soundVolume = 1f;

    [Tooltip("Segundos de mezcla al entrar y al volver al inicio del loop")]
    public float blend = 0.12f;
    [Tooltip("Cancela emotes normales al moverse. Los caminables se cancelan por distancia, movimiento hacia atrás o cambio brusco de dirección.")]
    public bool cancelOnMove = true;

    public bool IsPlaying { get; private set; }
    public bool IsCurrentEmoteWalkable { get { return IsPlaying && current != null && current.walkable; } }

    PlayerController player;
    FaceExpressionController faceExpressions;
    int layer = -1;
    int stateHash;
    EmoteData current;
    Vector3 lastPlayerPosition;
    Vector2 lastWalkInput;
    float lastWalkInputTime = -999f;
    float distanceMovedDuringEmote;
    float originalJogSpeed;
    float originalSprintSpeed;
    float originalCrouchSpeed;
    bool movementSpeedsSaved;
    AnimationClip[] originalSlotClips;
    AnimatorOverrideController slotOverrides;
    static readonly int EmotingId = Animator.StringToHash("Emoting");

    void Awake()
    {
        player = GetComponent<PlayerController>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        faceExpressions = GetComponent<FaceExpressionController>();
        if (faceExpressions == null) faceExpressions = GetComponentInChildren<FaceExpressionController>(true);

        if (audioSource == null) audioSource = GetComponent<AudioSource>();
        if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;

        if (animator != null) layer = animator.GetLayerIndex("Emote");
        if (layer < 0)
            Debug.LogWarning("[EmotePlayer] El Animator no tiene la capa 'Emote'. Usa Tools > FanGame > Emote Builder > Aplicar al Animator.", this);

        CaptureEmoteSlotClips();
    }

    void CaptureEmoteSlotClips()
    {
        if (library == null || library.slots == null)
            return;

        originalSlotClips = new AnimationClip[library.slots.Length];
        for (int i = 0; i < library.slots.Length; i++)
            originalSlotClips[i] = library.slots[i] != null ? library.slots[i].clip : null;
    }

    public EmoteData GetSlot(int slot)
    {
        if (library == null || library.slots == null || slot < 0 || slot >= library.slots.Length)
            return null;

        return library.slots[slot];
    }

    public bool SetSlot(int slot, EmoteData emote)
    {
        if (library == null || library.slots == null || slot < 0 || slot >= library.slots.Length)
        {
            Debug.LogError("[EmotePlayer] No se puede equipar el emote: slot o biblioteca inválidos.", this);
            return false;
        }

        if (emote != null && emote.clip == null)
        {
            Debug.LogError("[EmotePlayer] El emote " + emote.Label + " no tiene AnimationClip.", emote);
            return false;
        }

        if (originalSlotClips == null || slot >= originalSlotClips.Length || originalSlotClips[slot] == null)
        {
            Debug.LogError("[EmotePlayer] El slot " + (slot + 1) + " no tiene un estado Emote generado. Vuelve a aplicar la biblioteca en Emote Builder.", this);
            return false;
        }

        AnimationClip sourceClip = originalSlotClips[slot];
        for (int i = 0; i < originalSlotClips.Length; i++)
        {
            if (i != slot && originalSlotClips[i] == sourceClip)
            {
                Debug.LogError("[EmotePlayer] Los slots " + (i + 1) + " y " + (slot + 1) +
                    " usan el mismo clip base; no se pueden reemplazar de forma independiente.", this);
                return false;
            }
        }

        if (animator == null || animator.runtimeAnimatorController == null || layer < 0)
        {
            Debug.LogError("[EmotePlayer] Falta el Animator Controller o su capa 'Emote' para equipar emotes.", this);
            return false;
        }

        if (slotOverrides == null)
        {
            slotOverrides = animator.runtimeAnimatorController as AnimatorOverrideController;
            if (slotOverrides == null)
            {
                slotOverrides = new AnimatorOverrideController(animator.runtimeAnimatorController);
                animator.runtimeAnimatorController = slotOverrides;
            }
        }

        var overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>(slotOverrides.overridesCount);
        slotOverrides.GetOverrides(overrides);
        bool found = false;
        for (int i = 0; i < overrides.Count; i++)
        {
            if (overrides[i].Key == sourceClip)
            {
                overrides[i] = new KeyValuePair<AnimationClip, AnimationClip>(
                    sourceClip, emote != null ? emote.clip : sourceClip);
                found = true;
                break;
            }
        }

        if (!found)
        {
            Debug.LogError("[EmotePlayer] No se encontró el clip base del slot " + (slot + 1) +
                " en el Animator Controller. Comprueba que Emote Builder use la misma biblioteca.", this);
            return false;
        }

        slotOverrides.ApplyOverrides(overrides);
        library.slots[slot] = emote;
        return true;
    }

    public void PlaySlot(int slot)
    {
        if (library == null || library.slots == null || slot < 0 || slot >= library.slots.Length) return;
        Play(library.slots[slot], slot);
    }

    void Play(EmoteData e, int slot)
    {
        if (e == null || e.clip == null || layer < 0) return;

        RestoreMovementSpeeds();
        current = e;
        stateHash = Animator.StringToHash("Emote" + slot);
        IsPlaying = true;
        distanceMovedDuringEmote = 0f;
        lastWalkInput = Vector2.zero;
        lastWalkInputTime = -999f;
        lastPlayerPosition = player != null ? player.transform.position : transform.position;

        if (current.walkable && player != null)
        {
            originalJogSpeed = player.jogSpeed;
            originalSprintSpeed = player.sprintSpeed;
            originalCrouchSpeed = player.crouchSpeed;
            movementSpeedsSaved = true;

            float multiplier = Mathf.Clamp(current.walkSpeedMultiplier, 0.05f, 1f);
            player.jogSpeed = originalJogSpeed * multiplier;
            player.sprintSpeed = originalSprintSpeed * multiplier;
            player.crouchSpeed = originalCrouchSpeed * multiplier;
        }

        if (audioSource != null)
        {
            audioSource.Stop();
            audioSource.clip = e.sound;
            audioSource.loop = e.loop && e.sound != null;
            audioSource.volume = soundVolume;
            if (e.sound != null) audioSource.Play();
        }

        if (faceExpressions != null) faceExpressions.BeginEmote(e);
        if (player != null) player.Emoting = true;
        animator.SetBool(EmotingId, true);
        animator.CrossFadeInFixedTime(stateHash, blend, layer, 0f);
    }

    void RestoreMovementSpeeds()
    {
        if (!movementSpeedsSaved) return;
        if (player != null)
        {
            player.jogSpeed = originalJogSpeed;
            player.sprintSpeed = originalSprintSpeed;
            player.crouchSpeed = originalCrouchSpeed;
        }
        movementSpeedsSaved = false;
    }

    public void Stop()
    {
        if (!IsPlaying) return;
        IsPlaying = false;
        RestoreMovementSpeeds();

        if (audioSource != null)
        {
            audioSource.Stop();
            audioSource.loop = false;
            audioSource.clip = null;
        }
        if (faceExpressions != null) faceExpressions.EndEmote();
        if (player != null) player.Emoting = false;
        if (animator != null) animator.SetBool(EmotingId, false);
        current = null;
    }

    void OnDisable()
    {
        if (IsPlaying) Stop();
        else RestoreMovementSpeeds();
    }

    void Update()
    {
        if (!IsPlaying || animator == null) return;

        if (cancelOnMove)
        {
            if (current.walkable)
            {
                Vector2 input = GameInput.Move;
                float inputMagnitude = input.magnitude;
                float inputThreshold = Mathf.Clamp(current.directionChangeInputThreshold, 0.1f, 1f);

                if (current.cancelOnBackward && inputMagnitude >= inputThreshold && input.y < -0.35f)
                {
                    Stop();
                    return;
                }

                if (inputMagnitude >= inputThreshold)
                {
                    bool recentPreviousInput = Time.time - lastWalkInputTime <= 0.35f;
                    if (current.cancelOnSharpDirectionChange && recentPreviousInput &&
                        Vector2.Angle(lastWalkInput, input) >= current.sharpDirectionChangeAngle)
                    {
                        Stop();
                        return;
                    }

                    lastWalkInput = input;
                    lastWalkInputTime = Time.time;
                }

                Vector3 position = player != null ? player.transform.position : transform.position;
                Vector3 horizontalDelta = position - lastPlayerPosition;
                horizontalDelta.y = 0f;
                distanceMovedDuringEmote += horizontalDelta.magnitude;
                lastPlayerPosition = position;

                float allowedDistance = Mathf.Max(0.1f, current.movementCancelDistance);
                if (distanceMovedDuringEmote >= allowedDistance)
                {
                    Stop();
                    return;
                }
            }
            else if (GameInput.Move.sqrMagnitude > 0.01f)
            {
                Stop();
                return;
            }

            if (GameInput.JumpPressed)
            {
                Stop();
                return;
            }
        }

        AnimatorStateInfo st = animator.IsInTransition(layer)
            ? animator.GetNextAnimatorStateInfo(layer)
            : animator.GetCurrentAnimatorStateInfo(layer);
        if (st.shortNameHash != stateHash) return;

        float len = current.clip.length;
        float t = Mathf.Clamp(st.normalizedTime * len, 0f, len);

        if (current.loop && t >= current.LoopEndTime - blend)
        {
            t = current.loopStart;
            animator.CrossFadeInFixedTime(stateHash, blend, layer, current.loopStart);
        }

        if (faceExpressions != null) faceExpressions.SetEmoteTime(current, t);

        if (!current.loop && t >= len - 0.05f)
            Stop();
    }
}
