// EmotePlayer.cs -> Assets/Scripts/EmotePlayer.cs
// Reproduce emotes en la capa "Emote" del Animator y actualiza las expresiones configuradas en EmoteData.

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
